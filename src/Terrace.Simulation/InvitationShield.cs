using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ShieldOffer(OrganizationId Owner,FixtureId Match,EventId Agreement,SeasonId Source,
    EventId Table,DateOnly Today,DateOnly Deadline,decimal Cash)
{
    public decimal Left => Cash-InvitationShield.Cost;
}

public sealed partial class CampaignSimulator
{
    public ShieldOffer? ShieldFor(OrganizationId id,FixtureId match)
    {
        if(!IsPlayerControlled(id) || _world.Career?.IsPersonalMode==true) return null;
        var program=_world.InternationalPrograms.Find(p=>p.FixtureId==match && p.OrganizerId==id);
        if(program is not {Shield:null,Outcome:null} || program.Kind==InternationalProgramKind.NationalMatch) return null;
        var game=GetFixture(match);
        var now=_world.CurrentDate;
        if(game.Result!=null || InvitationShield.Place(_world,program,game,now) is not {} source ||
            _world.InternationalPrograms.Exists(p=>p.Shield?.Qualifier==source.Id) ||
            _world.Seasons.Any(s=>s.FixtureIds.Contains(game.Id))) return null;
        var deadline=game.Date.AddDays(-InvitationShield.Notice);
        var lapse=source.CompletedOn!.Value.DayNumber+InvitationShield.Window;
        return new(id,match,program.AgreementHistoryId,source.Id,source.CompletionHistoryId!.Value,
            now,deadline.DayNumber<=lapse ? deadline : DateOnly.FromDayNumber(lapse),GetOrganization(id).Cash);
    }

    public InvitationShield EnterShield(ShieldOffer offer)
    {
        if(offer==null || ShieldFor(offer.Owner,offer.Match)!=offer || offer.Left<0)
            throw new InvalidOperationException("Recheck the championship, invitation and funds.");
        var game=GetFixture(offer.Match);
        var source=_world.Seasons.Single(s=>s.Id==offer.Source);
        var slot=_world.InternationalPrograms.FindIndex(p=>p.FixtureId==game.Id);
        var program=_world.InternationalPrograms[slot];
        var owner=GetOrganization(offer.Owner);
        var entry=new InvitationShield(source.Id,offer.Table,new SeasonId(_world.NextDeterministicGuid()),
            offer.Today,_world.NextDeterministicGuid(),new EventId(_world.NextDeterministicGuid()));
        _world.AddSeason(entry.Season(game,source));
        _world.Organizations[owner.Id]=owner with {Cash=offer.Left};
        _world.InternationalPrograms[slot]=program with {Shield=entry};
        _world.Transactions.Add(entry.Charge(program));
        _world.History.Add(entry.Announcement(program,game));
        return entry;
    }
}
