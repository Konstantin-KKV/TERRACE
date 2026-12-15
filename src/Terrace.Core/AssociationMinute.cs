namespace Terrace.Core;

// Persisted types for private assembly minutes and collection boundaries.
public static class AssociationMinute
{
    public const string RoomWarning = "AssociationRoomWarning";
    public const string RoomWalkout = "AssociationCommitteeSplit";
    public const string RoomVacancy = "AssociationFailedHandover";
    public const string RoomRecovery = "AssociationResumedWork";
    public const string DuesBreak = "MembershipDuesPaused";
    public const string DuesReturn = "MembershipDuesResumed";
}
