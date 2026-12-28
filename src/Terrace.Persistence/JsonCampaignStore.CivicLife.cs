using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Validate the calendar and all published values before a hearing may use
    // them. Replay its underlying social and economic evidence once loaded.
    private static void LoadCivicLife(CampaignSnapshot snapshot,WorldState world)
    {
        var papers = world.History.Where(h => h.Type == NationalInstitutionalProfile.Source).ToArray();
        if (snapshot.CivicLife is not { } series)
        {
            if (papers.Length != 0 || snapshot.FormatVersion is CivicLifeVersion or CivicRatesVersion or RegionalCivicVersion)
                throw new InvalidDataException("The national review register is missing.");
            return;
        }
        var opening = new DateOnly(2026,7,1);
        var countries = world.Countries.Keys.OrderBy(id => id.Value).ToArray();
        var regional = snapshot.CircuitOrigin != null;
        if (snapshot.FormatVersion < CivicLifeVersion || series.Count == 0 || papers.Length != series.Count ||
            series[0]?.Charter is not { } charter || !Enum.IsDefined(charter.Pace) ||
            (regional ? countries.Length < 3 || snapshot.FormatVersion < RegionalCivicVersion || charter.Custom()
                : countries.Length != 2 || snapshot.FormatVersion == RegionalCivicVersion) ||
            !Enum.IsDefined(charter.Reviews) || !Enum.IsDefined(charter.Swings) ||
            (charter.Custom() ? snapshot.FormatVersion<CivicRatesVersion : snapshot.FormatVersion==CivicRatesVersion) ||
            !world.History.Any(h => h.Type == "CampaignStarted" && h.Date == opening))
            throw new InvalidDataException("These national profiles do not belong to this scenario.");

        int offset = 0;
        var index = IndexFor(world);
        void ReadDay(DateOnly on)
        {
            foreach (var country in countries)
            {
                if (offset >= series.Count || series[offset] is not { Signals: not null } row ||
                    row.Country != country || row.On != on || index.History[row.Record].Count != 1 ||
                    row.Signals is { DisruptedDays: < 0 or > 366 } or { Meetings: < 0 } or { Understaffed: < 0 } or
                        { Culture: < 0 } or { Admissions: < 0 } or { Unserved: < 0 })
                    throw new InvalidDataException("A national review is incomplete, repeated or out of sequence.");
                var previous = world.CivicOn(country,on);
                var expected = previous == null ? NationalInstitutionalProfile.Opening(country,on,world.RandomSeed,charter.Pace,charter.Reviews,charter.Swings)
                    : previous.Review(world.RandomSeed,on,row.Signals);
                var paper = papers[offset++];
                var note = expected.Announcement();
                if (expected != row || paper.Id != note.Id || paper.Date != on || paper.RestrictedTo != null ||
                    paper.Provenance != note.Provenance || paper.Description != note.Description ||
                    !paper.RelatedEntityIds.SequenceEqual(note.RelatedEntityIds))
                    throw new InvalidDataException("The dated government record and published history disagree.");
                world.CivicLife.Add(row);
            }
        }
        ReadDay(opening);
        for (int year = opening.Year; year <= world.CurrentDate.Year; year++)
        {
            var day = new DateOnly(year,10,1);
            if (day <= world.CurrentDate) ReadDay(day);
        }
        if (offset != series.Count) throw new InvalidDataException("A government review is from the future.");
    }

    private static void ValidateCivicSignals(WorldState world)
    {
        if (world.CivicLife.Count == 0) return;
        var last = new Dictionary<CountryId,DateOnly>();
        foreach (var round in world.CivicLife)
        {
            if (last.TryGetValue(round.Country,out var from) &&
                round.Signals != world.PublicEvidence(round.Country,from,round.On))
                throw new InvalidDataException("The national review has no matching economic and civic evidence.");
            last[round.Country] = round.On;
        }
    }
}
