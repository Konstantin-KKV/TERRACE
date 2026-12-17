namespace Terrace.Core;

/// <summary>Public statements by the fictional opening crews. Absence of a statement
/// is not a refusal to help and does not authorize an endorsement.</summary>
public sealed record PressStatement(bool SharedHall, bool Advertising, bool TicketAppeal)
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
    private static readonly ClubId Club = new(Guid.Parse("10000000-0000-0008-0002-00000000001b"));
    public static OrganizationId Group(int slot) => new(Guid.Parse($"20000000-0000-0005-0000-{slot:x12}"));
    private static CharacterId Author(int slot, int n) => new(Guid.Parse($"30000000-0000-0005-0000-{slot*100+n:x12}"));

    private static readonly Dictionary<OrganizationId,Dictionary<CharacterId,PressStatement>> Meetings = new()
    {
        [Group(227)] = new()
        {
            [Author(227,0)] = new(true,false,true),   // Malte
            [Author(227,1)] = new(true,false,true),   // Hazal
            [Author(227,2)] = new(false,true,false),  // Jochen
            [Author(227,3)] = new(true,true,false),   // Sofia
            [Author(227,4)] = new(true,false,true)    // Martin
        },
        [Group(247)] = new()
        {
            [Author(247,0)] = new(false,false,true),  // Esra
            [Author(247,1)] = new(true,false,false),  // Greta
            [Author(247,2)] = new(true,false,true),   // Torben
            [Author(247,3)] = new(false,true,true),   // Isa
            [Author(247,4)] = new(false,true,false)   // Christof
        },
        [Group(248)] = new()
        {
            [Author(248,0)] = new(false,true,false),  // Mats
            [Author(248,1)] = new(false,true,true),   // Lasse
            [Author(248,2)] = new(true,false,true)    // Karla
        }
    };

    public static bool Participates(WorldState world, OrganizationId owner) =>
        Meetings.ContainsKey(owner) && world.Organizations.TryGetValue(owner,out var org) &&
        org.ClubId == Club && world.RegisterFor(Club)?.Key == "terrace-rhine";

    public static PressStatement? Statement(OrganizationId owner, CharacterId id) =>
        Meetings.GetValueOrDefault(owner)?.GetValueOrDefault(id);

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
