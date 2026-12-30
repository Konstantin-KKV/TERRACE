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

    // A receipt may predate a rename. Read its own spelling, never a later roster.
    public static DisplaySpelling Recorded(Guid id, string original) => Read(id, original);

    public static DisplaySpelling Competition(LeagueSeason season) =>
        new(season.CompetitionName,
            season.CompetitionId == CampaignFactory.PilotLeagueId && season.CompetitionName == "Pilot League"
                ? "Пилотная лига" : null);

    // Only the simulated domestic intake owns these spellings. A name match alone never
    // determines where someone comes from. No transliteration of custom or international names.
    private static readonly Dictionary<string, string> Domestic = DomesticSpellings();

    private static Dictionary<string, string> DomesticSpellings()
    {
        (string original, string russian, bool feminine)[] given =
        [
            ("Alina", "Алина", true), ("Artyom", "Артём", false), ("Darya", "Дарья", true),
            ("Gleb", "Глеб", false), ("Polina", "Полина", true), ("Kirill", "Кирилл", false),
            ("Kseniya", "Ксения", true), ("Matvei", "Матвей", false), ("Margarita", "Маргарита", true),
            ("Roman", "Роман", false), ("Yana", "Яна", true), ("Stepan", "Степан", false),
            ("Veronika", "Вероника", true), ("Lev", "Лев", false), ("Lidiya", "Лидия", true),
            ("Zakhar", "Захар", false), ("Taisiya", "Таисия", true), ("Timofei", "Тимофей", false),
            ("Ulyana", "Ульяна", true), ("Yaroslav", "Ярослав", false)
        ];
        (string original, string russian)[] surnames =
        [
            ("Zaitsev", "Зайцев"), ("Sorokin", "Сорокин"), ("Tikhonov", "Тихонов"), ("Gusev", "Гусев"),
            ("Krylov", "Крылов"), ("Nazarov", "Назаров"), ("Frolov", "Фролов"), ("Yegorov", "Егоров"),
            ("Belyaev", "Беляев"), ("Gerasimov", "Герасимов"), ("Lapin", "Лапин"), ("Davydov", "Давыдов")
        ];
        var forms = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var first in given)
            foreach (var last in surnames)
                forms.Add(first.original + " " + last.original + (first.feminine ? "a" : ""),
                    first.russian + " " + last.russian + (first.feminine ? "а" : ""));
        return forms;
    }

    public static DisplaySpelling Of(Character person)
    {
        if (person.Provenance != DataProvenance.Simulated || !Domestic.TryGetValue(person.Name, out var russian))
            return Read(person.Id.Value, person.Name);
        var id = person.Id.Value.ToString("N");
        return id.StartsWith("3100000000000000", StringComparison.Ordinal)
            && id.AsSpan(20, 11).SequenceEqual("00000000000") && id[31] is >= '1' and <= '8'
            && int.TryParse(id.AsSpan(16, 4), out var year) && year >= Terrace.Simulation.SupporterIntake.FirstIntakeYear
                ? new(person.Name, russian) : new(person.Name, null);
    }
    public static DisplaySpelling Of(FootballClub club) => Read(club.Id.Value, club.Name);
    public static DisplaySpelling Of(Organization group) => Read(group.Id.Value, group.Name);
    public static DisplaySpelling Ground(VenueId? id, string original) =>
        id is { } venue ? Read(venue.Value, original) : new(original, null);
}
