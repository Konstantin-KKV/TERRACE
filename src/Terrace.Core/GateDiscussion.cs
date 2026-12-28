namespace Terrace.Core;

/// <summary>A group reading of an already published ruling. Its receipt is
/// restricted to the organizers. Individual positions never enter the paper.</summary>
public static class GateDiscussion
{
    public const string Type="ReadStadiumDecision";
    public const string Caption="The group set a story evening to read the published change of stadium access.";

    public static bool Opening(AccessDecision decision)=>decision.After is AccessScope.Repealed or AccessScope.Suspended
        && decision.Before is not (AccessScope.Repealed or AccessScope.Suspended);

    public static Guid[] Sources(CommunityEvent meeting,AccessDecision decision) =>
        [meeting.OrganizationId.Value,decision.Record.Value,meeting.Id.Value,meeting.SchedulingHistoryId.Value,
            meeting.TransactionId,decision.Predecessor.Value];

    public static bool Fits(CommunityEvent meeting,AccessDecision decision)=>
        Opening(decision) && meeting.Kind==CommunityEventKind.Culture && meeting.Scale==CommunityEventScale.Local &&
        meeting.Cost>0 && meeting.ScheduledOn>=decision.AdoptedOn && meeting.ScheduledOn<meeting.EventDate &&
        meeting.EventDate<decision.EffectiveOn;
}
