using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateTravelShifts(WorldState world, int version)
    {
        var notices = world.History.Where(h => h.Type == SeasonOffice.OnShift).ToArray();
        if (version < TravelShiftVersion && notices.Length != 0 || version == TravelShiftVersion && notices.Length == 0)
            throw new InvalidDataException("Travel shift minutes do not match this save version.");
        // ValidateSeasonOffice has already checked the private audience, named lead, order, paid visit and uniqueness.
        foreach (var note in notices)
        {
            var lead = new CharacterId(note.RelatedEntityIds.ElementAt(1));
            var hours = SeasonOffice.OtherWork(world,lead,note.Date);
            int calls = SeasonOffice.PendingContacts(world.History,new OrganizationId(note.RelatedEntityIds.First()),note.Date)
                .GetValueOrDefault(lead.Value);
            // At two hours of other work either skill level could still check a pair, unless callbacks took both.
            if (hours < 2 || hours == 2 && calls < 2)
                throw new InvalidDataException("Travel assignment has no conflicting work.");
        }
    }

    // Private minutes refer to the paid visit or prior season on which a decision
    // was based. Current membership is not a substitute for dated evidence.
    private static void ValidateSeasonOffice(WorldState world)
    {
        var entries = world.History.Where(h => h.Type.StartsWith("Rota",StringComparison.Ordinal)
            && (SeasonOffice.IsOrder(h.Type) || SeasonOffice.IsOutcome(h.Type) || SeasonOffice.IsReview(h.Type))).ToList();
        if (entries.Count == 0) return;
        var visits = world.MatchdayPlans.Where(p => p.Outcome != null).ToLookup(p => p.Outcome!.HistoryId.Value);
        var orders = new Dictionary<OrganizationId,HistoricalEvent>();
        var earlier = new Dictionary<Guid,HistoricalEvent>();
        var actions = new HashSet<(Guid Owner,Guid Ref,Guid Person)>();
        foreach (var note in entries)
        {
            var ids = note.RelatedEntityIds.ToArray();
            var owner = new OrganizationId(ids.FirstOrDefault());
            void Require(bool ok)
            {
                if (!ok) throw new InvalidDataException($"Invalid travel or member history {note.Id.Value}.");
            }
            Require(ids.Length >= 3 && world.Organizations.ContainsKey(owner) && note.Date <= world.CurrentDate &&
                note.RestrictedTo is { Count:1 } visibility && visibility.Contains(owner));
            MatchdayOutcome Visit(Guid proof)
            {
                var set = visits[proof];
                Require(set.Count() == 1 && set.First().OrganizationId == owner && set.First().Cost > 0
                    && set.First().Cancellation == null && set.First().Outcome!.ResolvedOn <= note.Date);
                return set.First().Outcome!;
            }
            if (note.Type == SeasonOffice.Short)
            {
                var visit = Visit(ids[1]);
                Require(visits[ids[1]].First().Venue == MatchdayVenue.Away && visit.ResolvedOn == note.Date && ids.Skip(2).Distinct().Count() == ids.Length-2
                    && ids.Skip(2).All(id => visit.LeftBehind.Contains(new CharacterId(id)))
                    && actions.Add((ids[0],ids[1],Guid.Empty)));
            }
            else
            {
                var id = new CharacterId(ids[1]);
                Require(world.Characters.ContainsKey(id));
                orders.TryGetValue(owner,out var active);
                if (SeasonOffice.IsOrder(note.Type))
                {
                    Require(ids.Length == 3 && Visit(ids[2]).Attendees.Contains(id));
                    if (note.Type == SeasonOffice.Withdrawn)
                    {
                        Require(active?.RelatedEntityIds.ElementAt(1) == ids[1]);
                        orders.Remove(owner);
                    }
                    else
                    {
                        Require(active?.RelatedEntityIds.ElementAt(1) != ids[1]);
                        orders[owner] = note;
                    }
                }
                else if (SeasonOffice.IsOutcome(note.Type))
                {
                    Require(ids.Length == 4 && active?.Id.Value == ids[3] && active.RelatedEntityIds.ElementAt(1) == ids[1]
                        && Visit(ids[2]).ResolvedOn == note.Date && visits[ids[2]].First().Venue == MatchdayVenue.Away
                        && (note.Type != SeasonOffice.Delivered || active.Date < note.Date && Visit(ids[2]).Attendees.Contains(id))
                        && actions.Add((ids[0], ids[2], ids[1])));
                    if (note.Type == SeasonOffice.OnShift) Require(active!.Date < note.Date);
                    // Training may have changed since that trip. Every officer
                    // needs at least two prior contacts to leave a list behind.
                    if (note.Type == SeasonOffice.FollowUp)
                        Require(active!.Date < note.Date &&
                            SeasonOffice.PendingContacts(earlier.Values, owner, note.Date).GetValueOrDefault(id.Value) >= 2);
                }
                else
                {
                    Require(ids.Length == 4 && actions.Add((ids[0],ids[2],ids[1])) &&
                        world.Seasons.Any(s => s.Id.Value == ids[2] && s.CompletedOn == note.Date
                            && s.Participants.Contains(world.Organizations[owner].ClubId)));
                    if (note.Type is SeasonOffice.Dispute or SeasonOffice.Leave or SeasonOffice.Returned or SeasonOffice.Resigned)
                    {
                        var cause = note.Type switch
                        {
                            SeasonOffice.Dispute => SeasonOffice.Short,
                            SeasonOffice.Leave => SeasonOffice.Dispute,
                            _ => SeasonOffice.Leave
                        };
                        Require(earlier.TryGetValue(ids[3],out var first) && first.Type == cause && first.Date <= note.Date
                            && first.RelatedEntityIds.First() == ids[0] && (note.Type switch
                            {
                                SeasonOffice.Dispute => first.Date.Year == note.Date.Year && world.Seasons.Any(s =>
                                    s.Id.Value == ids[2] && s.FixtureIds.Contains(visits[first.RelatedEntityIds.ElementAt(1)].First().FixtureId)),
                                SeasonOffice.Leave => first.Date.Year == note.Date.Year - 1,
                                SeasonOffice.Resigned => first.Date.Year <= note.Date.Year - 2,
                                _ => first.Date.Year < note.Date.Year
                            }) && (cause == SeasonOffice.Short
                                ? first.RelatedEntityIds.Skip(2).Contains(ids[1])
                                : first.RelatedEntityIds.ElementAt(1) == ids[1] && first.Date.Year < note.Date.Year));
                    }
                    else Require(Visit(ids[3]).Attendees.Contains(id) &&
                        world.Seasons.Any(s => s.Id.Value == ids[2] && s.FixtureIds.Contains(visits[ids[3]].First().FixtureId)));
                }
            }
            Require(earlier.TryAdd(note.Id.Value,note));
        }
    }
}
