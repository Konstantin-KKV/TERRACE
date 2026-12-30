using Terrace.Core;

namespace Terrace.Application;

/// <summary>Editorial forms for the original fictional pilot. An ID alone is insufficient:
/// a custom name or a renamed venue must never be replaced with a former label.</summary>
public readonly record struct DisplaySpelling(string Original, string? Russian)
{
    public string In(bool russian) => russian && Russian is not null ? Russian : Original;
    public bool Matches(string query) => Original.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        Russian?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
}

public static class PilotNames
{
    private static readonly Dictionary<Guid, DisplaySpelling> Titles = new()
    {
        [new("10000000-0000-0000-0000-000000000001")] = new("Red Stars", "Красные звёзды"),
        [new("10000000-0000-0000-0000-000000000002")] = new("White Borough", "Белая слобода"),
        [new("10000000-0000-0000-0000-000000000003")] = new("Volga Rovers", "Волжские странники"),
        [new("10000000-0000-0000-0000-000000000004")] = new("Ural Foundry", "Уральский литейщик"),
        [new("20000000-0000-0000-0000-000000000001")] = new("North Stand Collective", "Северная трибуна"),
        [new("20000000-0000-0000-0000-000000000002")] = new("Railway Terrace Group", "Железнодорожная трибуна"),
        [new("30000000-0000-0000-0000-000000000001")] = new("Mikhail Orlov", "Михаил Орлов"),
        [new("30000000-0000-0000-0000-000000000002")] = new("Aida Karimova", "Аида Каримова"),
        [new("30000000-0000-0000-0000-000000000003")] = new("Pavel Morozov", "Павел Морозов"),
        [new("30000000-0000-0000-0000-000000000004")] = new("Elena Sokolova", "Елена Соколова"),
        [new("30000000-0000-0000-0000-000000000005")] = new("Nikita Lebedev", "Никита Лебедев"),
        [new("30000000-0000-0000-0000-000000000006")] = new("Sofia Volkov", "София Волков"),
        [new("30000000-0000-0000-0000-000000000007")] = new("Dmitri Fedorov", "Дмитрий Фёдоров"),
        [new("30000000-0000-0000-0000-000000000008")] = new("Irina Belova", "Ирина Белова"),
        [CampaignFactory.PilotVeraId.Value] = new("Vera Antonova", "Вера Антонова"),
        [CampaignFactory.PilotYuriId.Value] = new("Yuri Gromov", "Юрий Громов"),
        [CampaignFactory.PilotTimurId.Value] = new("Timur Rakhimov", "Тимур Рахимов"),
        [new("73000000-0000-0000-0000-000000000001")] = new("North Bank Ground", "Северный берег"),
        [new("73000000-0000-0000-0000-000000000002")] = new("White Borough Oval", "Овал Белой слободы"),
        [new("73000000-0000-0000-0000-000000000003")] = new("River Meadow Ground", "Речной луг"),
        [new("73000000-0000-0000-0000-000000000004")] = new("Foundry Park", "Литейный парк")
    };

    private static DisplaySpelling Read(Guid id, string original) =>
        Titles.TryGetValue(id, out var item) && original == item.Original ? item : new(original, null);

    public static DisplaySpelling Of(Character person) => Read(person.Id.Value, person.Name);
    public static DisplaySpelling Of(FootballClub club) => Read(club.Id.Value, club.Name);
    public static DisplaySpelling Of(Organization group) => Read(group.Id.Value, group.Name);
    public static DisplaySpelling Ground(VenueId? id, string original) =>
        id is { } venue ? Read(venue.Value, original) : new(original, null);
}
