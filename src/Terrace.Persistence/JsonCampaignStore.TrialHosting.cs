using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static bool IsHostedTrial(HistoricalEvent h) =>
        h.Type == "CandidateAdmitted" && h.RelatedEntityIds.Count > 4;

    private static void ValidateTrialHosting(WorldState world, int version)
    {
        var entries = world.History.Where(IsHostedTrial).ToList();
        if (entries.Count > 0 && version < TrialHostingVersion || entries.Count == 0 && version == TrialHostingVersion)
            throw new InvalidDataException("A hosted admission needs the corresponding save format.");
        if (entries.Count == 0) return;
        var index = IndexFor(world);
        var bids = world.MembershipCandidacies.ToLookup(b => b.ResolutionHistoryId);
        var used = world.History.Where(h => h.Type == "CandidateAdmitted" && h.RelatedEntityIds.Count >= 4)
            .ToLookup(h => (h.RelatedEntityIds.ElementAt(1), h.RelatedEntityIds.ElementAt(3)));
        foreach (var h in entries)
        {
            var ids = h.RelatedEntityIds.ToArray();
            if (ids.Length < 6 || (ids.Length - 6) % 4 != 0 ||
                bids[h.Id].ToArray() is not [{ AdmittedBy: AdmissionRoute.TrialMatchday, NominatedByNpc: false } bid] ||
                bid.ResolvedOn != h.Date || ids[0] != bid.Id.Value || ids[1] != bid.OrganizationId.Value ||
                ids[2] != bid.CharacterId.Value || h.RestrictedTo is not { Count: 1 } ||
                !h.RestrictedTo.Contains(bid.OrganizationId) || index.History[h.Id] is not [_] ||
                used[(ids[1],ids[3])].Count() != 1 ||
                index.Visit(ids[4]) is not { Venue: MatchdayVenue.Home, Outcome: { Attendance: > 0 } visit } home ||
                home.FixtureId.Value != ids[3] || !PaidVisit(index, home, bid.OrganizationId, ids[4]) ||
                visit.ResolvedOn <= bid.NominatedOn || visit.ResolvedOn > h.Date ||
                world.Seasons.FirstOrDefault(s => s.Id.Value == ids[5]) is not { CompletedOn: { } end } season ||
                end > bid.NominatedOn || !season.Participants.Contains(world.Organizations[bid.OrganizationId].ClubId))
                throw new InvalidDataException("A hosted application needs its own paid home attendance.");

            bool Miss(Guid member, Guid note) =>
                index.History[new EventId(note)] is [{ Type: SeasonOffice.Short } shortfall] &&
                shortfall.RelatedEntityIds.First() == ids[1] && shortfall.RelatedEntityIds.Skip(2).Contains(member) &&
                index.Visit(shortfall.RelatedEntityIds.ElementAt(1)) is { } trip &&
                season.FixtureIds.Contains(trip.FixtureId) && PaidVisit(index, trip, bid.OrganizationId, shortfall.RelatedEntityIds.ElementAt(1));
            var names = new HashSet<Guid>();
            for (int i = 6; i < ids.Length; i += 4)
                if (!names.Add(ids[i]) || ids[i+1] == ids[i+2] || !Miss(ids[i], ids[i+1]) || !Miss(ids[i], ids[i+2]) ||
                    index.Visit(ids[i+3]) is not { Venue: MatchdayVenue.Away, Outcome: { } returned } away ||
                    !PaidVisit(index, away, bid.OrganizationId, ids[i+3]) || returned.ResolvedOn <= end ||
                    returned.ResolvedOn > h.Date || !returned.Attendees.Contains(new CharacterId(ids[i])))
                    throw new InvalidDataException("The repeat travel claim has no matching return journey.");
        }
    }
}
