using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public sealed record SectionCustom(int PrintDays,CharacterSkill Hosts,string En,string Ru);

/// <summary>Regional sporting societies are opt-in. The same venue, draw and
/// public gate can serve two football clubs. Each buyer keeps a separate ledger.</summary>
internal static class RegionalSections
{
    private sealed record FileData(int Schema,Row[] Societies);
    private sealed record Row(string Circuit,string Code,string Name,Guid City,Guid[] Clubs,SocietySection[] Sections);
    private sealed record Listing(string Circuit,CityId City,SportingSociety Society);
    private static readonly Lazy<FrozenDictionary<ClubId,Listing>> Index=new(Read);

    public static SportingSociety? Resolve(WorldState world,ClubId club)
    {
        if (world.RegisterFor(club) is not {} region || !Index.Value.TryGetValue(club,out var entry) ||
            entry.Circuit!=region.Key || !world.Clubs.TryGetValue(club,out var owner) ||
            owner.HomeVenueId is not {} home || !world.Venues.TryGetValue(home,out var hall) ||
            hall.CityId!=entry.City) return null;
        return entry.Society;
    }

    private static FrozenDictionary<ClubId,Listing> Read()
    {
        using var stream=typeof(RegionalSections).Assembly.GetManifestResourceStream(
            "Terrace.Core.Content.section-packs-v1.json") ?? throw new InvalidDataException("Missing section register.");
        using var doc=JsonDocument.Parse(stream);
        CircuitRegister.CheckKeys(doc.RootElement);
        var data=doc.RootElement.Deserialize<FileData>(new JsonSerializerOptions
        {
            PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
            Converters={new JsonStringEnumConverter(allowIntegerValues:false)}
        });
        static bool Text(string? value,int max=64) => !string.IsNullOrWhiteSpace(value) &&
            value.Length<=max && value.Trim()==value && !value.Any(char.IsControl);
        var labels=new HashSet<string>(StringComparer.Ordinal){SportingSociety.North.Code};
        var output=new Dictionary<ClubId,Listing>();
        if (data is not {Schema:1,Societies.Length:>0}) throw new InvalidDataException("Invalid section register.");
        foreach (var row in data.Societies)
        {
            if (row==null || !Text(row.Name) || !Text(row.Code) || !Text(row.Circuit) || !labels.Add(row.Code) ||
                row.Sections is not {Length:>0} || row.Clubs is not {Length:>0})
                throw new InvalidDataException("Missing or repeated local society.");
            var area=CircuitRegister.For(row.Circuit);
            var city=new CityId(row.City);
            var region=area.RegionOf(city) ?? throw new InvalidDataException("Unknown section town.");
            var games=new HashSet<SectionGame>();
            var dates=new HashSet<(int,DayOfWeek)>();
            var codes=new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in row.Sections)
            {
                if (s==null || !Enum.IsDefined(s.Game) || !games.Add(s.Game) || !Enum.IsDefined(s.Tradition) ||
                    !Text(s.Code) || !codes.Add(s.Code) || !Text(s.Hall) || !Text(s.Opponent) ||
                    s.Week is <1 or >5 || !Enum.IsDefined(s.Weekday) || !dates.Add((s.Week,s.Weekday)) ||
                    s.Capacity is <2 or >100000 || s.Regulars<1 || s.Regulars>s.Capacity ||
                    s.Hours is <1 or >8 || s.Price<=0 || decimal.Round(s.Price,2)!=s.Price ||
                    s.Local is not {PrintDays:>=2 and <=SportingSociety.Window} custom ||
                    !Text(custom.En,160) || !Text(custom.Ru,160) || !Enum.IsDefined(custom.Hosts))
                    throw new InvalidDataException("Invalid local section rules.");
            }
            foreach (var id in row.Clubs)
            {
                var club=new ClubId(id);
                var society=new SportingSociety(row.Code,club,Array.AsReadOnly(row.Sections)) { SharedName=row.Name };
                if (club==SportingSociety.North.Club || !region.Memberships.Any(m=>m.Club==id && m.Covers(area.Epoch)) ||
                    !output.TryAdd(club,new(row.Circuit,city,society)))
                    throw new InvalidDataException("Section club is repeated or outside the register.");
            }
        }
        return output.ToFrozenDictionary();
    }
}
