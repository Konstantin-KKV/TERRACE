namespace Terrace.Core;

// Keep the month's paying headcount. Later admissions, exits and exemptions must
// never change a receipt or reveal a particular person's means to the treasurer.
public sealed record MemberContribution(DateOnly Day, OrganizationId Group, int Payers, decimal Paid)
{
    public const string Category = "Member contribution";
    public const string Ledger = "Personal: " + Category;

    public Guid DebitId(PersonalCareer career)
    {
        var key = FormattableString.Invariant($"terrace/contribution/v1/{career.StartedId.Value:N}/{Group.Value:N}/{Day.DayNumber}");
        return new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0, 16));
    }
}

public sealed partial record PersonalCareer
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<MemberContribution>? Contributions { get; set; }

    // Keep an entire week's essentials, even if the player might later economize.
    public decimal ProtectedSavings(DateOnly day)
    {
        var monday = NextPayDay(day);
        return WeeklyEssentials + Math.Max(0m, RentDelta(monday)) + (Opening == CareerOpening.Carer ? CareCost : 0m)
            + (monday.Day <= 7 && monday.DayNumber - StartedOn.DayNumber >= IntroDays ? CoverCost : 0m);
    }
}
