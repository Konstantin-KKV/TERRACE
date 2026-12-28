using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Generational intake policy (pilot, reversible; spec sections 26 and 81). Each generated season of a supported competition
/// opening in <see cref="FirstIntakeYear"/> or later brings one newly adult, simulated supporter per participant club. That
/// supporter is 18 on the season's first-round date and supports that club. They have no membership, relationship edges, beliefs,
/// recruitment background, hidden motive or skills. They are an ordinary unaffiliated supporter, and existing rules decide what
/// becomes of them.
///
/// Identifiers are fixed by opening year and participant slot. The domestic divisions use slots 1–8, Veyland uses 9–12 and
/// Norhaven uses 13–16. Pinned country editions use 100000 + country code × 1000 + founding
/// club ordinal. Moving between divisions does not change that club's cohort slot.
/// Characters use 31000000-0000-0000-YYYY-SSSSSSSSSSSS and their arrival records use
/// 31100000-0000-0000-YYYY-SSSSSSSSSSSS. Neither namespace overlaps the pilot fixtures (40000000-…), seasons (51000000-…) or
/// hand-authored characters (30000000-…).
///
/// Naming (assumption, fictional): given names and surname stems come from small, original pools of everyday names that fit the
/// pilot setting. Feminine given names take the feminine surname form (stem + "a"). Surnames already used by pilot characters are
/// left out. A seeded starting point is chosen from the year and slot, and the walk then moves forward until it reaches a full
/// name that no character in the world already has (ordinal, case-insensitive). Only after all
/// <see cref="NameCombinations"/> names are taken may a name repeat. The identifier always tells such supporters apart.
/// </summary>
public static class SupporterIntake
{
    public const int FirstIntakeYear = 2027;
    public const int AgeAtOpening = 18;
    public const string HistoryType = PersonalCareer.PublicArrival;

    private static readonly (string Name, bool Feminine)[] GivenNames =
    {
        ("Alina", true), ("Artyom", false), ("Darya", true), ("Gleb", false), ("Polina", true), ("Kirill", false),
        ("Kseniya", true), ("Matvei", false), ("Margarita", true), ("Roman", false), ("Yana", true), ("Stepan", false),
        ("Veronika", true), ("Lev", false), ("Lidiya", true), ("Zakhar", false), ("Taisiya", true), ("Timofei", false),
        ("Ulyana", true), ("Yaroslav", false)
    };

    /// <summary>Masculine surname forms. Each ends in -ov, -ev or -in, so the feminine form is the stem plus "a".</summary>
    private static readonly string[] SurnameStems =
    {
        "Zaitsev", "Sorokin", "Tikhonov", "Gusev", "Krylov", "Nazarov", "Frolov", "Yegorov", "Belyaev", "Gerasimov", "Lapin", "Davydov"
    };

    private static readonly string[] VeylandGivenNames =
        ["Anwen", "Bren", "Carys", "Dale", "Edie", "Finn", "Gwen", "Ivo", "Joan", "Kit", "Lena", "Noel", "Robin", "Seren", "Tara", "Wynn"];

    private static readonly string[] VeylandSurnames =
        ["Arden", "Beck", "Cain", "Dacre", "Ellis", "Field", "Gale", "Hale", "Ives", "Keel", "Lowe", "North", "Prior", "Reed", "Shaw", "Ward"];

    // Fictional, original pools for the Norhaven League (assumption): short coastal-northern given names and place-like surnames.
    private static readonly string[] NorhavenGivenNames =
        ["Aske", "Brita", "Eira", "Halvar", "Ingrid", "Jorun", "Kael", "Liv", "Maren", "Oskar", "Runa", "Sindre", "Tove", "Ulf", "Vida", "Yrsa"];

    private static readonly string[] NorhavenSurnames =
        ["Bakke", "Dahl", "Fjeld", "Holm", "Lund", "Moen", "Nygard", "Rud", "Skog", "Strand", "Tangen", "Vik", "Aasen", "Berg", "Haug", "Sand"];

    public static int NameCombinations => GivenNames.Length * SurnameStems.Length;

    public static CharacterId CharacterIdFor(int year, int slot) => new(Reserved("31000000", year, slot));

    public static EventId HistoryIdFor(int year, int slot) => new(Reserved("31100000", year, slot));

    private static Guid Reserved(string prefix, int year, int slot)
    {
        if (year is < 1 or > 9999) throw new ArgumentOutOfRangeException(nameof(year));
        if (slot < 1) throw new ArgumentOutOfRangeException(nameof(slot));
        return Guid.Parse($"{prefix}-0000-0000-{year:D4}-{slot:x12}");
    }

    /// <summary>A birth date on which the supporter is exactly <see cref="AgeAtOpening"/> on <paramref name="opening"/>.</summary>
    public static DateOnly BirthDateFor(DateOnly opening, uint draw)
    {
        var latest = opening.AddYears(-AgeAtOpening);
        var earliest = opening.AddYears(-(AgeAtOpening + 1)).AddDays(1);
        var span = latest.DayNumber - earliest.DayNumber + 1;
        var birth = latest.AddDays(-(int)(draw % (uint)span));
        return Age(birth, opening) == AgeAtOpening ? birth : latest;
    }

    /// <summary>
    /// The first full name not in <paramref name="taken"/>, walking the name space from a seeded start. If every name is
    /// taken, returns the name at the start.
    /// </summary>
    public static string NameFor(uint draw, ISet<string> taken)
    {
        var count = NameCombinations;
        var start = (int)(draw % (uint)count);
        for (var step = 0; step < count; step++)
        {
            var candidate = Compose((start + step) % count);
            if (!taken.Contains(candidate)) return candidate;
        }

        return Compose(start);
    }

    private static string Compose(int index)
    {
        // Every index maps to a distinct (given, surname) pair: for a fixed given name, q + r runs through every surname once.
        var (q, r) = Math.DivRem(index, GivenNames.Length);
        var (given, feminine) = GivenNames[r];
        var stem = SurnameStems[(q + r) % SurnameStems.Length];
        return $"{given} {(feminine ? stem + "a" : stem)}";
    }

    internal static string VeylandNameFor(uint draw, ISet<string> taken) => PooledNameFor(draw, taken, VeylandGivenNames, VeylandSurnames);

    internal static string NorhavenNameFor(uint draw, ISet<string> taken) => PooledNameFor(draw, taken, NorhavenGivenNames, NorhavenSurnames);

    internal static string PooledNameFor(uint draw, ISet<string> taken, string[] givenNames, string[] surnames)
    {
        var combinations = givenNames.Length * surnames.Length;
        var start = (int)(draw % (uint)combinations);
        for (var step = 0; step < combinations; step++)
        {
            var candidate = Compose((start + step) % combinations);
            if (!taken.Contains(candidate)) return candidate;
        }
        return Compose(start);

        string Compose(int index)
        {
            var (surname, given) = Math.DivRem(index, givenNames.Length);
            return $"{givenNames[given]} {surnames[surname]}";
        }
    }

    internal static (uint Name, uint Birth) Draws(int randomSeed, int year, int slot)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Create(CultureInfo.InvariantCulture, $"{randomSeed}:supporter-intake:{year}:{slot}")));
        // Explicit little-endian so the draws do not depend on the platform's byte order.
        return (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0, 4)), BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4)));
    }

    private static int Age(DateOnly birth, DateOnly on) =>
        on.Year - birth.Year - (on.Month < birth.Month || (on.Month == birth.Month && on.Day < birth.Day) ? 1 : 0);
}

public sealed partial class CampaignSimulator
{
    /// <summary>Why the latest supporter intake added nothing; null when the latest attempt succeeded or none was needed.</summary>
    public string? SupporterIntakeProblem { get; private set; }

    /// <summary>
    /// Runs once per simulated day, before that day's fixtures are settled. With the generateSupporterIntake option on, a supported
    /// season (see <see cref="SupporterIntake"/>) whose first round is today receives its newcomers today. Scheduling a season adds
    /// nobody. On the first day advanced, a world (for example a save loaded from before the option was used) gets intake only for
    /// the latest supported season whose first round is today or earlier, when that intake is missing. Birth dates still follow the
    /// opening date, and the arrival record carries today's date. Earlier seasons are never backfilled. Intake that already exists
    /// is never added again, so reloading or advancing in chunks cannot duplicate it. Any collision or partial presence leaves the
    /// world unchanged and sets <see cref="SupporterIntakeProblem"/>. No world identifier is drawn.
    /// </summary>
    private void AdmitSupporterIntake(DateOnly date, bool firstDayAdvanced)
    {
        if (!_generateSupporterIntake) return;
        // Pinned country divisions may open in different months. Keep the existing catch-up rule.
        if (!firstDayAdvanced && !InOpeningWindow(date) && !CountryOpening(date)) return;
        if (!firstDayAdvanced && (_advancing!=null ? _advancing.On(date).Count==0 :
            !_world.Fixtures.Any(fixture => fixture.Date == date))) return;
        var supported = SupportedIntakeSeasons();
        var due = firstDayAdvanced
            ? supported.Where(entry => entry.Opening <= date).GroupBy(entry => entry.Season.CompetitionId)
                .Select(group => group.MaxBy(entry => entry.Opening))
            : supported.Where(entry => entry.Opening == date);
        // One scan for all divisions. Keep the index in step with every accepted cohort.
        HashSet<EventId>? recorded = null;
        foreach (var (season, opening) in due.ToList())
            AdmitSeasonIntake(season, opening, date, recorded ??= _advancing?.HistoryKeys() ?? _world.History.Select(item => item.Id).ToHashSet());
    }

    /// <summary>A public arrival is evidence of a new supporter, never of membership or private contacts.</summary>
    public (Character Person, DateOnly Since)? RecentPublicArrival(ClubId club)
    {
        foreach (var item in _world.History.Where(h => h.Type == SupporterIntake.HistoryType
            && h.RestrictedTo is null && h.Provenance == DataProvenance.Simulated && h.Date <= _world.CurrentDate
            && _world.CurrentDate.DayNumber - h.Date.DayNumber < 365 && h.RelatedEntityIds.Contains(club.Value))
            .OrderByDescending(h => h.Date))
        {
            if (TryReadArrival(item, out var person) && _world.Characters.TryGetValue(person, out var newcomer)
                && newcomer.ClubAffinity == club && newcomer.Provenance == DataProvenance.Simulated
                && newcomer.Age(item.Date) >= 18)
                return (newcomer, item.Date);
        }
        return null;
    }

    private static bool InOpeningWindow(DateOnly date) =>
        date.Month == PilotLeagueCalendar.WindowMonth
        && date.Day >= PilotLeagueCalendar.WindowDay
        && date.Day <= PilotLeagueCalendar.WindowDay + PilotLeagueCalendar.MaxShiftDays;

    private bool CountryOpening(DateOnly date)
    {
        if (date.Year < SupporterIntake.FirstIntakeYear) return false;
        foreach (var calendar in _world.Calendars)
            if (calendar.FirstRound(date.Year,true)==date || calendar.FirstRound(date.Year,false)==date) return true;
        return false;
    }

    private SandboxCountry? EditedLeague(CompetitionId id) =>
        _world.Sandbox?.Countries.FirstOrDefault(c=>c.Key("competition")==id.Value);

    private bool IsLiveCompetition(CompetitionId id) => id == PilotLeagueCalendar.CompetitionId
        || _world.Calendars.Any(c => c.Includes(id)) || EditedLeague(id)!=null
        || id == PilotPyramid.SecondCompetitionId && PilotPyramid.IsEnrolled(_world)
        || id == VeylandLeague.Competition && VeylandLeague.IsEnrolled(_world)
        || id == NorhavenLeague.Competition && NorhavenLeague.IsEnrolled(_world)
        || !FourClubLeague.IsBuiltIn(id) && RegionalLeagueCatalog.Find(id)?.League.IsEnrolled(_world) == true;

    /// <summary>Generated supported seasons from <see cref="SupporterIntake.FirstIntakeYear"/> on, with their first-round dates.</summary>
    private List<(LeagueSeason Season, DateOnly Opening)> SupportedIntakeSeasons() =>
        _advancing==null ? ReadIntakeSeasons() : _advancing.Openings(ReadIntakeSeasons);

    private List<(LeagueSeason Season, DateOnly Opening)> ReadIntakeSeasons()
    {
        var result = new List<(LeagueSeason, DateOnly)>();
        var fixtureDates = new Dictionary<FixtureId, DateOnly>();
        foreach (var fixture in _world.Fixtures)
            fixtureDates.TryAdd(fixture.Id, fixture.Date);
        foreach (var season in _world.Seasons)
        {
            var regional = FourClubLeague.IsBuiltIn(season.CompetitionId) ? null : RegionalLeagueCatalog.Find(season.CompetitionId);
            var veyland = season.CompetitionId == VeylandLeague.Competition;
            var norhaven = season.CompetitionId == NorhavenLeague.Competition;
            if (!IsLiveCompetition(season.CompetitionId) || season.Id == PilotLeagueCalendar.FoundingSeasonId
                || season.Id == PilotPyramid.SecondFoundingSeasonId || season.Id == VeylandLeague.FoundingSeason
                || season.Id == NorhavenLeague.FoundingSeason || season.Id == regional?.FoundingSeason) continue;
            var dates = season.FixtureIds.Select(id => fixtureDates.TryGetValue(id, out var day) ? day : (DateOnly?)null).ToList();
            if (dates.Count == 0 || dates.Any(item => item is null)) continue;
            var opening = dates.Min()!.Value;
            if (opening.Year < SupporterIntake.FirstIntakeYear) continue;
            if (_world.Calendars.FirstOrDefault(c => c.Includes(season.CompetitionId)) is { } calendar)
            {
                if (calendar.IsScheduledSeason(season, opening))
                    result.Add((season,opening));
                continue;
            }
            var generatedId = EditedLeague(season.CompetitionId) is { } edited ? LocalLeague(edited).SeasonIdFor(opening.Year)
                : regional is not null ? regional.League.SeasonIdFor(opening.Year)
                : veyland ? VeylandLeague.SeasonIdFor(opening.Year)
                : norhaven ? NorhavenLeague.SeasonIdFor(opening.Year)
                : season.CompetitionId == PilotLeagueCalendar.CompetitionId
                    ? PilotLeagueCalendar.SeasonIdFor(opening.Year) : PilotPyramid.SecondSeasonIdFor(opening.Year);
            if (season.Id != generatedId) continue;
            result.Add((season, opening));
        }

        return result;
    }

    private void AdmitSeasonIntake(LeagueSeason season, DateOnly opening, DateOnly arrival, HashSet<EventId> historyIds)
    {
        var year = opening.Year;
        var veyland = season.CompetitionId == VeylandLeague.Competition;
        var norhaven = season.CompetitionId == NorhavenLeague.Competition;
        var regional = FourClubLeague.IsBuiltIn(season.CompetitionId) ? null : RegionalLeagueCatalog.Find(season.CompetitionId);
        var offset = regional is not null ? regional.League.IdNamespace * PilotLeagueCalendar.ParticipantCount
            : norhaven ? 3 * PilotLeagueCalendar.ParticipantCount
            : veyland ? 2 * PilotLeagueCalendar.ParticipantCount
            : season.CompetitionId == PilotPyramid.SecondCompetitionId ? PilotLeagueCalendar.ParticipantCount : 0;
        var country = _world.Circuits.FirstOrDefault(c=>c.Schedule?.Includes(season.CompetitionId)==true);
        var countrySlots = country?.Regions.Single().Memberships
            .Select((m,i)=>(Club:new ClubId(m.Club),Slot:100000 + country.Schedule!.Code*1000 + i + 1))
            .ToDictionary(item=>item.Club,item=>item.Slot);
        if (EditedLeague(season.CompetitionId) is { } local)
            countrySlots = local.Ends.ToDictionary(t=>new ClubId(local.Key("club",t.Number)),
                t=>local.Number*PilotLeagueCalendar.ParticipantCount+t.Number);
        var slots = season.Participants
            .Select((club, index) => (Club: club, Slot: countrySlots?[club] ?? offset + index + 1))
            .Select(entry => (entry.Club, CharacterId: SupporterIntake.CharacterIdFor(year, entry.Slot),
                HistoryId: SupporterIntake.HistoryIdFor(year, entry.Slot), entry.Slot))
            .ToList();

        if (slots.All(slot => _world.Characters.ContainsKey(slot.CharacterId) && historyIds.Contains(slot.HistoryId)))
            return; // already admitted (same run, reload, or an earlier chunk)

        if (slots.Any(slot => _world.Characters.ContainsKey(slot.CharacterId) || historyIds.Contains(slot.HistoryId)))
        {
            SupporterIntakeProblem = $"The {season.DisplayName} intake is partly present or its identifiers are already in use; nothing was added.";
            return;
        }

        if (slots.Any(slot => !_world.Clubs.ContainsKey(slot.Club)))
        {
            SupporterIntakeProblem = $"A participant of the {season.DisplayName} no longer exists; no intake was added.";
            return;
        }

        var reserved = slots.SelectMany(slot => new[] { slot.CharacterId.Value, slot.HistoryId.Value }).ToList();
        var otherIds = _world.Fixtures.Select(item => item.Id.Value)
            .Concat(_world.Seasons.Select(item => item.Id.Value))
            .Concat(_world.Clubs.Keys.Select(item => item.Value))
            .Concat(_world.Organizations.Keys.Select(item => item.Value))
            .Append(PilotLeagueCalendar.CompetitionId.Value)
            .ToHashSet();
        if (reserved.Distinct().Count() != reserved.Count || reserved.Any(otherIds.Contains))
        {
            SupporterIntakeProblem = $"A generated {season.DisplayName} intake identifier is already in use; nothing was added.";
            return;
        }

        var taken = new HashSet<string>(_world.Characters.Values.Select(character => character.Name), StringComparer.OrdinalIgnoreCase);
        // Re-use the fictional founding cohort's name pool for the regional league. Imported real people never supply names.
        var regionalNames = regional is null && countrySlots == null ? [] : _world.Characters.Values
            .Where(item => item.Provenance == DataProvenance.Fictional &&
                (countrySlots?.ContainsKey(item.ClubAffinity) ?? regional!.Clubs.Contains(item.ClubAffinity)))
            .Select(item => item.Name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length == 2).ToArray();
        var givenNames = regionalNames.Select(parts => parts[0]).Distinct().Order(StringComparer.Ordinal).ToArray();
        var surnames = regionalNames.Select(parts => parts[1]).Distinct().Order(StringComparer.Ordinal).ToArray();
        var newcomers = new List<(Character Character, HistoricalEvent History)>();
        foreach (var slot in slots)
        {
            var (nameDraw, birthDraw) = SupporterIntake.Draws(_world.RandomSeed, year, slot.Slot);
            var name = givenNames.Length > 0 ? SupporterIntake.PooledNameFor(nameDraw, taken, givenNames, surnames)
                : norhaven ? SupporterIntake.NorhavenNameFor(nameDraw, taken)
                : veyland ? SupporterIntake.VeylandNameFor(nameDraw, taken) : SupporterIntake.NameFor(nameDraw, taken);
            taken.Add(name);
            var character = new Character(slot.CharacterId, name, SupporterIntake.BirthDateFor(opening, birthDraw), slot.Club)
            {
                Provenance = DataProvenance.Simulated
            };
            var description = arrival == opening
                ? $"{name}, a newly adult {ClubName(slot.Club)} supporter, came of age in time for the opening of the {season.DisplayName}."
                : $"{name}, a newly adult {ClubName(slot.Club)} supporter, joined the stands during the {season.DisplayName}; they turned 18 by its opening on {opening:yyyy-MM-dd}.";
            var history = new HistoricalEvent(slot.HistoryId, arrival, SupporterIntake.HistoryType, description,
                new[] { slot.CharacterId.Value, slot.Club.Value, season.Id.Value })
            {
                Provenance = DataProvenance.Simulated
            };
            newcomers.Add((character, history));
        }

        foreach (var (character, history) in newcomers)
        {
            _world.Characters[character.Id] = character;
            _world.History.Add(history);
            historyIds.Add(history.Id);
        }

        SupporterIntakeProblem = null;
    }
}
