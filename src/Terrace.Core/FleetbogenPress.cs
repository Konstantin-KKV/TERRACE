namespace Terrace.Core;

/// <summary>Public statements by the fictional opening crews. Absence of a statement
/// is not a refusal to help and does not authorize an endorsement.</summary>
public sealed record PressStatement(
    [property:System.Text.Json.Serialization.JsonRequired] bool SharedHall,
    [property:System.Text.Json.Serialization.JsonRequired] bool Advertising,
    [property:System.Text.Json.Serialization.JsonRequired] bool TicketAppeal)
{
    public bool Endorses(IndexStyle style) => style switch
    {
        IndexStyle.Hall => SharedHall,
        IndexStyle.BackPage => Advertising,
        IndexStyle.Appeal => TicketAppeal,
        _ => false
    };
}

public static class FleetbogenPress
{
    public static OrganizationId Group(int slot) => EditorialRegister.Group(slot);

    public static bool Participates(WorldState world, OrganizationId owner) =>
        EditorialRegister.Context(world,owner)?.SharesCosts==true;

    public static PressStatement? Statement(OrganizationId owner, CharacterId id) =>
        EditorialRegister.Print(owner,id);

    // Bookings made before or on decision day retain their original terms. A
    // December reservation for January cannot carry a benefit into the next year.
    public static IndexStyle? Terms(WorldState world, OrganizationId owner, CommunityEventKind kind,
        CommunityEventScale scale, DateOnly booked, DateOnly meeting)
    {
        if (kind!=CommunityEventKind.Culture || scale!=CommunityEventScale.Local ||
            meeting.Year!=booked.Year || !Participates(world,owner)) return null;
        var edition = world.GroupEdition(owner,booked.Year);
        return edition!=null && edition.Day<booked ? edition.Style : null;
    }

    public const decimal HallDiscount = 12m;
    public const decimal StoryCost = 35m;
    public static decimal MeetingPrice(IndexStyle? terms) => terms==IndexStyle.Hall ? StoryCost-HallDiscount : StoryCost;
    // A player's previous NPC script must never be treated as their own public position.
    public static PressStatement? Declared(WorldState world,OrganizationId owner,CharacterId person) =>
        world.Career?.CharacterId==person ? null : Statement(owner,person);

    public static bool Volunteers(WorldState world, OrganizationId owner, CharacterId person, IndexStyle? terms, DateOnly on) =>
        terms!=IndexStyle.BackPage || world.Career?.CharacterId==person && world.Career.StartedOn<=on ||
        Statement(owner,person)?.Advertising!=false;

    public static int Interviews(WorldState world, OrganizationId owner, IReadOnlyList<CharacterId> attending, IndexStyle? terms) =>
        terms==IndexStyle.Appeal && attending.Count(id=>Declared(world,owner,id)?.TicketAppeal==true)>=2 ? 2 : 0;
}
