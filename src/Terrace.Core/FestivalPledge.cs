namespace Terrace.Core;

public enum FestivalChoice { Apply, Decline, Withdraw }
public enum FestivalRole { Invited, Applied, Declined, Withdrawn, Served, MatchOnly, DidNotTravel, CalledOff }
public enum FestivalBlock { NoPlan, NotExpected, Calendar, Shift, Health, NoMember, Cancelled }

/// <summary>Personal preparation is private. The request reserves a role only
/// among actual entrants. A group payment is never a guarantee of transport.</summary>
public sealed record FestivalPledge(CharacterId Actor,OrganizationId Side,DateOnly On,
    EventId? Plan,EventId? Shift,EventId Note,FestivalWithdrawal? Withdrawal=null)
{
    public const string Filed="PrivateFestivalReply", Released="PrivateFestivalWithdrawal";
    public bool Active()=>Shift!=null && Withdrawal==null;
    public string Summary()=>Shift==null ? "Declined the festival role." : "Prepared for the festival.";
    public Guid[] References(SupporterFestival meeting,InternationalProgram trip) =>
        [Actor.Value,Side.Value,trip.FixtureId.Value,meeting.Invitation.Value,
            ..Plan is { } paid ? new[]{paid.Value} : Array.Empty<Guid>(),
            ..Shift is { } shift ? new[]{shift.Value} : Array.Empty<Guid>()];
    public FestivalRole State(WorldState world,InternationalProgram trip)
    {
        if (Shift==null) return FestivalRole.Declined;
        if (Withdrawal!=null) return FestivalRole.Withdrawn;
        if (trip.Festival is not { Result:{ } result })
            return trip.Festival?.Reply is { Accepted:false } || world.MatchdayPlans.Any(p=>
                p.FixtureId==trip.FixtureId && p.Cancellation!=null) ? FestivalRole.CalledOff : FestivalRole.Applied;
        if (result.State==FestivalState.Held && (Side==trip.OrganizerId ? result.Hosts : result.Guests).Contains(Actor))
            return FestivalRole.Served;
        if (world.MatchdayPlans.Any(p=>p.FixtureId==trip.FixtureId && p.OrganizationId==Side &&
            p.Outcome?.Attendees.Contains(Actor)==true)) return FestivalRole.MatchOnly;
        return result.State is FestivalState.Declined or FestivalState.Withdrawn
            ? FestivalRole.CalledOff : FestivalRole.DidNotTravel;
    }
}

public sealed record FestivalWithdrawal(DateOnly On,EventId Note)
{
    public const string Summary="Withdrew from the festival. The match booking is unchanged.";
    public static Guid[] References(FestivalPledge pledge)=>[pledge.Actor.Value,pledge.Side.Value,pledge.Note.Value];
}
