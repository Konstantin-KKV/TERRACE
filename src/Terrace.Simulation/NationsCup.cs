using Terrace.Core;

namespace Terrace.Simulation;

public sealed record NationsOffer(OrganizationId Owner,FixtureId Opening,EventId Agreement,DateOnly Today,
    DateOnly Northport,DateOnly Breakwater,decimal Cash);

public sealed partial class CampaignSimulator
{
    // A three-team tournament needs the third ground in this campaign. The
    // restricted Two Coasts worlds keep their own dated exchange calendar.
    public NationsOffer? NationsOfferFor(OrganizationId id,FixtureId opening)
    {
        if(_world.NorthernFile is {} office && !office.MayEnter(_world,_world.CurrentDate)) return null;
        if((_world.Career?.National!=null && _world.NorthernFile==null) || _world.Nations!=null || !IsPlayerControlled(id) ||
            !InternationalExchangeCatalogue.IsExpanded(_world) || _world.Interruption!=null ||
            _world.CoastAgreements.Count!=0 || _world.NorthportLease!=null ||
            _world.Clubs.ContainsKey(NationsCup.Veyland) ||
            _world.Seasons.Any(s=>s.Id==NationsCup.Edition || s.CompetitionId==NationsCup.Competition ||
                s.FixtureIds.Contains(opening)) ||
            _world.Fixtures.Exists(f=>f.Id==NationsCup.Second || f.Id==NationsCup.Third) ||
            _world.InternationalPrograms.Find(p=>p.Kind==InternationalProgramKind.NationalMatch &&
                p.FixtureId==opening && p.OrganizerId==id && p.Outcome==null) is not {} program)
            return null;
        var first=GetFixture(opening);
        if(first.HomeClubId!=NationsCup.Domestic || first.AwayClubId!=NationsCup.Norhaven ||
            first.Date.DayNumber-_world.CurrentDate.DayNumber<4 ||
            first.Date.DayNumber>DateOnly.MaxValue.DayNumber-28) return null;
        // Leave at least a week per leg. Only a clear day can be added.
        DateOnly? Window(DateOnly from)
        {
            for(int i=7;i<=14;i++)
            {
                var day=from.AddDays(i);
                if(!_world.Fixtures.Exists(f=>f.Date==day) &&
                    !_world.CommunityEvents.Exists(e=>e.OrganizationId==id && e.EventDate==day)) return day;
            }
            return null;
        }
        if(Window(first.Date) is not {} second || Window(second) is not {} third) return null;
        return new(id,opening,program.AgreementHistoryId,_world.CurrentDate,second,third,GetOrganization(id).Cash);
    }

    public NationsCup OpenNationsCup(NationsOffer offer)
    {
        if(offer==null || NationsOfferFor(offer.Owner,offer.Opening)!=offer || offer.Cash<NationsCup.Cost)
            throw new InvalidOperationException("Recheck the three grounds, dates and entry money.");
        var host=GetOrganization(offer.Owner);
        var side=NationsCup.Visitors(_world);
        var cup=new NationsCup(host.Id,offer.Opening,offer.Agreement,offer.Today,offer.Northport,offer.Breakwater,
            _world.NextDeterministicGuid(),new(_world.NextDeterministicGuid()));
        _world.Clubs.Add(side.Id,side);
        _world.Fixtures.AddRange(cup.Games());
        _world.AddSeason(cup.Season());
        _world.Organizations[host.Id]=host with {Cash=host.Cash-NationsCup.Cost};
        _world.Transactions.Add(cup.Charge());
        _world.History.Add(cup.Draw());
        return _world.Nations=cup;
    }
}
