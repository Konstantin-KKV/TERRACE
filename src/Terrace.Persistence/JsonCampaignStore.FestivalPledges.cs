using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateFestivalPledges(WorldState world,int version)
    {
        var entries=world.InternationalPrograms.Where(p=>p.Festival?.Pledge!=null).ToArray();
        var receipts=world.History.Where(h=>h.Type is FestivalPledge.Filed or FestivalPledge.Released)
            .Select(h=>h.Id).ToHashSet();
        var invitations=world.InternationalPrograms.Where(p=>p.Festival!=null).Select(p=>p.Festival!.Invitation.Value).ToHashSet();
        var work=(world.Career?.Activities??[]).Where(a=>a.Kind==PersonalActionKind.Volunteer).ToLookup(a=>a.RecordId);
        var shifts=world.History.Where(h=>h.Type=="PersonalActivity" && h.RelatedEntityIds.Count==2 &&
                work.Contains(h.Id) && invitations.Contains(h.RelatedEntityIds.Last()))
            .Select(h=>h.Id).ToHashSet();
        if (entries.Length==0 && version!=FestivalPledgeVersion && receipts.Count==0 && shifts.Count==0) return;
        if (world.Career is not { } career || entries.Length==0 || version<FestivalPledgeVersion)
            throw new InvalidDataException("A personal festival response needs its author.");
        var index=IndexFor(world);
        void Check(EventId id,DateOnly day,string type,string summary,Guid[] refs)
        {
            if (!receipts.Remove(id) || index.History[id] is not [{ RestrictedTo.Count:0 } h] ||
                h.Type!=type || h.Date!=day || h.Provenance!=DataProvenance.Simulated ||
                h.Description!=summary || !h.RelatedEntityIds.SequenceEqual(refs))
                throw new InvalidDataException("Missing private festival response.");
        }
        foreach (var trip in entries)
        {
            var meeting=trip.Festival!;
            var p=meeting.Pledge!;
            var day=index.Fixtures[trip.FixtureId].Single().Date;
            if (trip.PartnerId==null || p.Actor!=career.CharacterId ||
                p.Side!=trip.OrganizerId && p.Side!=trip.PartnerId || p.On<meeting.Booked ||
                p.On<career.StartedOn || p.On>=day || p.On>world.CurrentDate || world.Characters[p.Actor].Age(p.On)<18 ||
                (p.Plan==null)!=(p.Shift==null) || p.Withdrawal!=null && p.Shift==null ||
                meeting.Reply is { Accepted:false } refused && refused.On<p.On)
                throw new InvalidDataException("Invalid festival applicant, team or date.");
            Check(p.Note,p.On,FestivalPledge.Filed,p.Summary(),p.References(meeting,trip));
            if (p.Shift is { } shift)
            {
                if (!shifts.Remove(shift) || work[shift].ToArray() is not [{ Hours:3, TransactionId:null, ReportNumber:null } action] ||
                    action.On!=p.On || !PrivateActivity(world,action,p.Actor,meeting.Invitation.Value) ||
                    !world.MatchdayPlans.Any(plan=>plan.FixtureId==trip.FixtureId && plan.OrganizationId==p.Side &&
                        plan.ConfirmationHistoryId==p.Plan && plan.ConfirmedOn<=p.On &&
                        (plan.Cancellation==null || plan.Cancellation.CancelledOn>=p.On)) ||
                    career.SectionFriends?.Any(s=>s.Action==shift)==true || world.StandBreaks.Any(b=>b.Cover?.Activity==shift) ||
                    world.History.Any(h=>h.Type==CityVisit.FollowUp && h.RelatedEntityIds.LastOrDefault()==shift.Value))
                    throw new InvalidDataException("Missing booked trip or personal preparation.");
            }
            if (p.Withdrawal is { } withdrawal)
            {
                if (withdrawal.On<p.On || withdrawal.On>=day || withdrawal.On>world.CurrentDate)
                    throw new InvalidDataException("Invalid personal withdrawal date.");
                Check(withdrawal.Note,withdrawal.On,FestivalPledge.Released,FestivalWithdrawal.Summary,
                    FestivalWithdrawal.References(p));
            }
        }
        if (receipts.Count!=0 || shifts.Count!=0)
            throw new InvalidDataException("Unattached festival pledge.");
    }
}
