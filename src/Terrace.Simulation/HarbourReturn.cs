using Terrace.Core;

namespace Terrace.Simulation;

public enum ReturnBarrier { Waiting, NoTurnout, UnderReview, Renting, Funds, Council, Ready }

public sealed partial class CampaignSimulator
{
    public ReturnBarrier HarbourBarrier()
    {
        if (_world.Interruption is not {Reissued:not null} pause || _world.Homecoming!=null ||
            _world.CurrentDate<HarbourReturn.Earliest(pause) ||
            _world.CurrentDate.DayNumber>DateOnly.MaxValue.DayNumber-28) return ReturnBarrier.Waiting;
        if (HarbourReturn.EvidenceOfTurnout(_world,_world.CurrentDate)==null) return ReturnBarrier.NoTurnout;
        if (_world.CivicOn(HarbourLease.Norhaven,_world.CurrentDate) is not { } civic ||
            !HarbourReturn.Cleared(civic)) return ReturnBarrier.UnderReview;
        if (CurrentTenancy(HarbourLease.Assembly)!=null) return ReturnBarrier.Renting;
        if (GetOrganization(HarbourLease.Assembly).Cash<HarbourReturn.Cost) return ReturnBarrier.Funds;
        return IsPlayerControlled(HarbourLease.Assembly) ? ReturnBarrier.Ready : ReturnBarrier.Council;
    }

    public HarbourReturn? HarbourOffer()
    {
        if (HarbourBarrier()!=ReturnBarrier.Ready) return null;
        return ReturnTerms(false);
    }

    private HarbourReturn ReturnTerms(bool automatic)
    {
        var day=_world.CurrentDate;
        var mandate=_world.CivicOn(HarbourLease.Norhaven,day)!;
        var receipt=HarbourReturn.EvidenceOfTurnout(_world,day)!.Outcome!.HistoryId;
        return new(day,mandate.Record,receipt,default,default,automatic);
    }

    public HarbourReturn ReopenHarbour(HarbourReturn shown)
    {
        if (shown==null || shown!=HarbourOffer()) throw new InvalidOperationException("Recheck the home date and current mandate.");
        return FileReturn(shown);
    }

    // An unselected council uses the same approval, attendance and cost checks.
    // It only commits if two people attended together and it can retain one month's dues.
    private void ReviewHarbourReturn(DateOnly day)
    {
        if (_world.Interruption==null || _world.Homecoming!=null || day.Month!=10 || day.Day!=15 ||
            _world.SelectedOrganizationId==HarbourLease.Assembly || HarbourBarrier()!=ReturnBarrier.Council ||
            HarbourReturn.EvidenceOfTurnout(_world,day)!.Outcome!.Attendees.Count<2) return;
        var house=GetOrganization(HarbourLease.Assembly);
        if (house.Cash>=HarbourReturn.Cost+_world.MonthlyDues(house,day)) FileReturn(ReturnTerms(true));
    }

    private HarbourReturn FileReturn(HarbourReturn offer)
    {
        var house=GetOrganization(HarbourLease.Assembly);
        var signed=offer with {Transfer=_world.NextDeterministicGuid(),Record=new(_world.NextDeterministicGuid())};
        _world.Fixtures.AddRange(signed.Programme());
        _world.AddSeason(signed.Season());
        _world.Transactions.Add(signed.Charge());
        _world.Organizations[house.Id]=house with { Cash=house.Cash-HarbourReturn.Cost,Locality=null,Seat=HarbourReturn.Room };
        _world.History.Add(signed.Announcement(_world.Interruption!));
        return _world.Homecoming=signed;
    }
}
