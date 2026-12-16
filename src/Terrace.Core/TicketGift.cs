using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>The museum gets a public fixture and physical attributes. The private ticket order,
/// donor, trip, passport and user-authored material stay with the supporter.</summary>
public sealed record MuseumTicket(Guid Id, OrganizationId Owner, FixtureId Fixture, DateOnly Used, bool Away,
    int Wear, DateOnly Acquired, EventId Accession)
{
    public const string Received = "MuseumTicketReceived";
    public int Condition(DateOnly on) => TicketStub.PaperCondition(Wear,Used,on);
    public string Label() => FormattableString.Invariant($"used ticket from {Used:yyyy-MM-dd}");
    public string Receipt() => FormattableString.Invariant(
        $"The museum received a {Label()} as a gift. Paper condition {Condition(Acquired)}/100. No payment.");
    public Guid[] References() => [Owner.Value, Id, Fixture.Value];
}

/// <summary>One irrevocable accession. Later changes of residence, group membership and
/// leadership neither revoke the transfer nor grant the museum access to personal evidence.</summary>
public sealed record TicketGift(TicketStub Stub, OrganizationId Group, MembershipStatus Standing,
    DateOnly On, EventId Accession, EventId Receipt)
{
    public const string Given = "PersonalTicketDonated";
    public static bool Joined(MembershipStatus position) =>
        position is MembershipStatus.NewMember or MembershipStatus.RegularMember or MembershipStatus.ActiveMember
            or MembershipStatus.Organizer or MembershipStatus.Veteran;

    public MuseumTicket Exhibit() => new(Stub.Id,Group,Stub.Fixture,Stub.Acquired,Stub.Away,Stub.Wear,On,Accession);
    public string PrivateText() => FormattableString.Invariant($"Ticket gift · {Standing} · {Stub.Condition(On)} · 1 h");
    public Guid[] PrivateLinks() => [Stub.FirstOwner.Value,Stub.Id,Group.Value,Stub.Admission.Value,
        Stub.Purchase,Stub.Stamp.Value,Accession.Value];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<TicketGift>? TicketGifts { get; set; }
}
