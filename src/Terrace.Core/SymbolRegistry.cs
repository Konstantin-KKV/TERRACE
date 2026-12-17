namespace Terrace.Core;

public enum SymbolKind { Country, Regional, Historical, Cultural, Association, Club, Organization, Personal }
[Flags] public enum SymbolUse { Geography = 1, Union = 2, Workshop = 4, Personal = 8, Archive = 16 }
public enum SymbolReview { Hold, OriginalInternal }

/// <summary>One immutable plate. Edition dates are half-open. A retired plate may have a separate life in artwork.</summary>
public sealed record SymbolRecord(string Id, SymbolKind Kind, Guid Subject, CountryId Country, string En, string Ru,
    string Meaning, string MeaningRu, DateOnly Since, DateOnly? Until, SymbolUse Uses, DateOnly? CreativeFrom,
    DesignColour Ink, DesignColour Paper, string Cut, string Attribution, SymbolReview Review, string RuleSet)
{
    public const int Width = 6, Height = 3;
    public string Name(bool russian) => russian ? Ru : En;
    public string Context(bool russian) => russian ? MeaningRu : Meaning;
    public bool Current(DateOnly day) => Since <= day && (Until is null || day < Until);
    public bool Available(SymbolUse use,DateOnly day) => Review == SymbolReview.OriginalInternal && (Uses & use) == use &&
        use switch
        {
            SymbolUse.Geography or SymbolUse.Union => Current(day),
            SymbolUse.Workshop or SymbolUse.Personal => CreativeFrom <= day,
            SymbolUse.Archive => day >= Since,
            _ => false
        };

    public bool InkAt(int y,int x,int width,int height) => Cut[(y*Height/height)*Width+x*Width/width] == '#';
    public DesignElement Layer(Guid id) => new(DesignElementKind.Cards,0,0,Height,Width,Ink,DesignMaterial.Card)
        { LayerId = id, SecondaryColour = Paper, StencilId = Id };
}

/// <summary>Original marks for the fictional circuits. Never edit a plate in place. Add a new ID at a cutover.</summary>
public static partial class SymbolRegistry
{
    private static readonly CountryId Serrandia = new(Guid.Parse("71000000-0000-0003-0000-000000000001"));
    private static readonly CountryId Lorvenne = new(Guid.Parse("71000000-0000-0003-0000-000000000002"));
    private static readonly DateOnly Opening = new(2026,7,1), Change = new(2028,1,1);
    private const SymbolUse Creative = SymbolUse.Workshop | SymbolUse.Personal;
    public const string Prefix = "symbol/";
    public const string Pilot = "terrace-circuits";
    public const string StateFlag=Prefix+"by-state-2026";
    public const string HeritageFlag=Prefix+"by-heritage-01";
    public static readonly CountryId Belarus=new(Guid.Parse("71000000-0000-0008-0003-000000000001"));

    private static SymbolRecord Plate(string key, SymbolKind kind, CountryId country, string subject, string en,string ru,
        string meaning,string meaningRu,DesignColour ink,DesignColour paper,string cut,SymbolUse uses = Creative,
        DateOnly? since = null,DateOnly? until = null,DateOnly? artFrom = null) =>
        new(Prefix+key,kind,subject == "" ? country.Value : Guid.Parse(subject),country,en,ru,meaning,meaningRu,
            since ?? Opening,until,uses | SymbolUse.Archive,(uses & Creative) == 0 ? null : artFrom ?? Opening,
            ink,paper,cut.Replace("/",""),"TERRACE · "+Pilot+" · "+key,SymbolReview.OriginalInternal,"stand-design-v1");

    public static IReadOnlyList<SymbolRecord> Plates { get; } = Array.AsReadOnly<SymbolRecord>([
        Plate("serrandia-01",SymbolKind.Country,Serrandia,"","Serrandia · two capes","Серрандия · два мыса",
            "The two capes at the entrance to the bay.","Два мыса у входа в залив.",
            DesignColour.Blue,DesignColour.Yellow,"##..##/#....#/######",SymbolUse.Geography|Creative,until:Change,artFrom:Change),
        Plate("serrandia-02",SymbolKind.Country,Serrandia,"","Serrandia · open bay","Серрандия · открытая бухта",
            "The bay after the eastern mole opened.","Бухта после открытия восточного мола.",
            DesignColour.Blue,DesignColour.Yellow,"##..##/#...../####..",SymbolUse.Geography,since:Change),
        Plate("lorvenne-01",SymbolKind.Country,Lorvenne,"","Lorvenne · valley","Лорвенн · долина",
            "The valley between two ridges.","Долина между двух хребтов.",
            DesignColour.Green,DesignColour.White,"#....#/##..##/.####.",SymbolUse.Geography),
        Plate("union-ports-01",SymbolKind.Association,Serrandia,"81000000-0000-0000-0000-000000000001",
            "Serrandia Football Union","Футбольный союз Серрандии","Union ledger seal.","Печать реестра союза.",
            DesignColour.Black,DesignColour.Yellow,".####./.#..#./##..##",SymbolUse.Union),
        Plate("union-valley-01",SymbolKind.Association,Lorvenne,"81000000-0000-0000-0000-000000000002",
            "Lorvenne Association","Ассоциация Лорвенна","Association ledger seal.","Печать реестра ассоциации.",
            DesignColour.Green,DesignColour.Yellow,"##..##/..##../.####.",SymbolUse.Union),
        Plate("coast-01",SymbolKind.Regional,Serrandia,"82000000-0000-0000-0000-000000000001",
            "Calandra tide","Прилив Каландры","Coastal pennant with two waves.","Вымпел побережья с двумя волнами.",
            DesignColour.Blue,DesignColour.White,"#..#../.##.##/#..#.."),
        Plate("inland-01",SymbolKind.Regional,Serrandia,"82000000-0000-0000-0000-000000000003",
            "Inland pass","Перевал","The inland route over the hills.","Дорога через холмы в глубине Серрандии.",
            DesignColour.Green,DesignColour.Orange,"..#.../.#.##./#....#"),
        Plate("valley-01",SymbolKind.Regional,Lorvenne,"82000000-0000-0000-0000-000000000002",
            "Valley crossing","Переправа","A hand ferry across the valley.","Паром через долину Лорвенна.",
            DesignColour.Green,DesignColour.Blue,"##..##/..##../##..##"),
        Plate("quay-01",SymbolKind.Historical,Serrandia,"","Old quay","Старая пристань",
            "Retired quay pennant. The missing plank marks the landing.","Старый вымпел пристани. Просвет отмечает спуск к лодкам.",
            DesignColour.Red,DesignColour.White,"####.#/.#..#./.#..#.",since:new(1983,4,1),until:new(2005,6,1)),
        Plate("weavers-01",SymbolKind.Cultural,Lorvenne,"","Shuttle","Челнок",
            "Alternating threads in valley scarves.","Чередование нитей на шарфах долины.",
            DesignColour.Purple,DesignColour.White,"#..#../.##.##/..#..#"),
        Plate("arches-01",SymbolKind.Club,Serrandia,"10000000-0000-0003-0000-000000000001",
            "Athletic arches","Арки «Атлетика»","Twin entrances at Puerto Calandra Athletic.","Две арки у входа на стадион «Пуэрто-Каландра Атлетик».",
            DesignColour.Black,DesignColour.Orange,".#..#./#.##.#/#.##.#"),
        Plate("ledger-01",SymbolKind.Organization,Serrandia,"20000000-0000-0005-0000-000000000001",
            "Customs ledger","Таможенная книга","The open book of the Customs House Stand.","Раскрытая книга трибуны у таможни.",
            DesignColour.Red,DesignColour.Yellow,"##..##/#.##.#/.####."),
        // Dates describe these records in the game. The archive text gives the separate historical period.
        Plate("by-state-2026",SymbolKind.Country,Belarus,"","Belarus · state flag","Беларусь · государственный флаг",
            "Red over green with an ornament at the hoist. Country identifier in the July 2026 register.",
            "Красная и зелёная полосы, у древка орнамент. Обозначение страны в реестре на июль 2026 года.",
            DesignColour.Red,DesignColour.Green,"######/######/......",SymbolUse.Geography | SymbolUse.Personal)
            with { Attribution="TERRACE · BY · Vitebsk / 2026" },
        Plate("by-heritage-01",SymbolKind.Historical,Belarus,"","White-red-white","Бело-красно-белый флаг",
            "State flag in 1991–1995. A historical and alternative cultural symbol, also used in the 2020 protests.",
            "Государственный флаг в 1991–1995 годах. Исторический и альтернативный культурный символ, использовался и на протестах 2020 года.",
            DesignColour.Red,DesignColour.White,"....../######/......",since:new(1991,9,19))
            with { Attribution="TERRACE · BY · PEN Belarus / Origins" }
    ]);

    private static readonly Dictionary<string,SymbolRecord> Index = Plates.ToDictionary(p => p.Id,StringComparer.Ordinal);
    public static SymbolRecord? Resolve(string? id) => id != null && id.StartsWith(Prefix,StringComparison.Ordinal)
        ? Index.GetValueOrDefault(id) : null;

    public static SymbolRecord? Official(CountryId country,DateOnly date) => Plates.SingleOrDefault(p =>
        p.Kind == SymbolKind.Country && p.Country == country && p.Available(SymbolUse.Geography,date));
    public static SymbolRecord? Union(Guid association,DateOnly date) => Plates.SingleOrDefault(p =>
        p.Kind == SymbolKind.Association && p.Subject == association && p.Available(SymbolUse.Union,date));

    // An edition in the library is not a declaration of allegiance. All pilot motifs are open to individual choice.
    public static IEnumerable<SymbolRecord> Notebook(WorldState world,DateOnly day) =>
        world.CircuitOrigin?.Key switch
        {
            Pilot=>Plates.Where(p=>p.Country!=Belarus && p.Available(SymbolUse.Personal,day)),
            StandCompact.Circuit=>Plates.Where(p=>p.Country==Belarus && p.Available(SymbolUse.Personal,day)),
            _=>[]
        };

    public static bool CanPrint(WorldState world,OrganizationId owner,SymbolRecord plate,DateOnly day)
    {
        if (world.CircuitOrigin?.Key != (plate.Country==Belarus ? StandCompact.Circuit : Pilot) ||
            !plate.Available(SymbolUse.Workshop,day) ||
            !world.Organizations.TryGetValue(owner,out var group) || world.CountryOf(group.ClubId)?.Id != plate.Country) return false;
        return plate.Kind switch
        {
            SymbolKind.Organization => owner.Value == plate.Subject,
            SymbolKind.Club => group.ClubId.Value == plate.Subject,
            SymbolKind.Regional => world.Clubs[group.ClubId].HomeVenueId is { } ground &&
                world.RegionFor(world.Venues[ground].CityId)?.Id == plate.Subject,
            _ => true
        };
    }
}
