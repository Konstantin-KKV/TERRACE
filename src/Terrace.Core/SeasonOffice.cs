namespace Terrace.Core;

/// <summary>Private history identifies the group first. A work order names a person, never a new account.</summary>
public static class SeasonOffice
{
    public const string Appointed = "RotaAppointed", Withdrawn = "RotaWithdrawn";
    public const string Short = "RotaUncovered", Delivered = "RotaDelivered", Delayed = "RotaWaiting",
        Failed = "RotaUnfilled", Refused = "RotaDeclined";
    public const string Joined = "RotaVolunteer", Veteran = "RotaElder", Retired = "RotaRetired",
        Leave = "RotaLeave", Returned = "RotaReturn", Resigned = "RotaResigned";
    public const string Dispute = "RotaGrievance", Repaired = "RotaRepaired";
    public static bool IsOrder(string type) => type is Appointed or Withdrawn;
    public static bool IsOutcome(string type) => type is Delivered or Delayed or Failed or Refused or Short;
    public static bool IsReview(string type) => type is Joined or Veteran or Retired or Leave or Returned
        or Resigned or Dispute or Repaired;
}
