using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string LeasePending="Northport Athletic cannot agree another match until the lease hearing.";
    public const string LeaseLost="Northport Athletic has dissolved. Its supporters retain the exchange archive.";

    public HarbourLease? NorthportReview(OrganizationId visitor)
    {
        if (_world.NorthportLease!=null || !IsPlayerControlled(visitor)) return null;
        var club=PilotWorldGeography.NorthportClub;
        if (!_world.Clubs.TryGetValue(club,out var home) || home.HomeVenueId is not { } ground ||
            _world.Seasons.Any(s=>s.Participants.Contains(club))) return null;
        var program=_world.InternationalPrograms.FirstOrDefault(p=>p.OrganizerId==visitor &&
            p.Kind==InternationalProgramKind.VisitAbroad && p.PartnerId==PilotWorldGeography.NorthportAssembly &&
            p.Cost>=HarbourLease.Reserve && p.Outcome==null);
        if (program==null) return null;
        var game=GetFixture(program.FixtureId);
        if (game.HomeClubId!=club || game.Date<=_world.CurrentDate || game.Result!=null ||
            game.Date.DayNumber>DateOnly.MaxValue.DayNumber-HarbourLease.Days ||
            _world.Fixtures.Any(f=>f.Id!=game.Id && f.Result==null && (f.HomeClubId==club || f.AwayClubId==club))) return null;
        return new(club,PilotWorldGeography.NorthportAssembly,visitor,program.Id,game.Id,ground,
            _world.CurrentDate,game.Date,default);
    }

    private HarbourLease RecordLease(HarbourLease current)
    {
        var program=_world.InternationalPrograms.Single(p=>p.Id==current.Visit);
        var report=current.Evidence(program).Last();
        _world.History.Add(report);
        _world.NorthportLease=current;
        return current;
    }

    public HarbourLease FollowNorthport(HarbourLease offer)
    {
        if (offer==null || NorthportReview(offer.Visitor)!=offer)
            throw new InvalidOperationException("Recheck the visit and the host's programme.");
        return RecordLease(offer with {Opening=new(_world.NextDeterministicGuid())});
    }

    public bool CanFundLease(HarbourLease shown)=>shown is {Assessment:not null,Grant:null,Ruling:null} &&
        shown==_world.NorthportLease && _world.CurrentDate<shown.Hearing() && IsPlayerControlled(shown.Visitor) &&
        shown.Gap()>0m && GetOrganization(shown.Visitor).Cash>=shown.Gap();

    public HarbourLease CoverNorthport(HarbourLease shown)
    {
        if (!CanFundLease(shown))
            throw new InvalidOperationException("Recheck the lease balance and the visitor's account.");
        var visitor=GetOrganization(shown.Visitor);
        var grant=new LeasePayment(_world.CurrentDate,_world.NextDeterministicGuid(),new(_world.NextDeterministicGuid()));
        _world.Transactions.Add(new(grant.Payment,grant.PaidOn,-shown.Gap(),visitor.Id.Value.ToString(),
            shown.Club.Value.ToString(),HarbourLease.Purpose));
        _world.Organizations[visitor.Id]=visitor with {Cash=visitor.Cash-shown.Gap()};
        return RecordLease(shown with {Grant=grant});
    }

    private void SettleNorthport(DateOnly day)
    {
        if (_world.NorthportLease is not {Ruling:null} file) return;
        if (day==file.Match)
        {
            var turnout=_world.InternationalPrograms.Single(p=>p.Id==file.Visit).Outcome!;
            RecordLease(file with {Assessment=new(turnout.Participants.Count,new(_world.NextDeterministicGuid()))});
        }
        else if (day==file.Hearing())
        {
            var paid=file.Gap()==0 || file.Grant!=null;
            RecordLease(file with {Ruling=new(paid,new(_world.NextDeterministicGuid()))});
        }
    }
}
