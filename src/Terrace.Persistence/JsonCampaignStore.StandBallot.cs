using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateStandBallots(CampaignSnapshot snapshot, WorldState world)
    {
        var papers = world.History.Where(h => h.Type == StandBallot.Record).ToList();
        if (world.Career?.StandBallots is not { } replies)
        {
            if (snapshot.FormatVersion == StandBallotVersion || papers.Count != 0)
                throw new InvalidDataException("A signed response is missing.");
            return;
        }
        if (snapshot.FormatVersion < StandBallotVersion || snapshot.StandMinutes is not { } minutes ||
            replies.Count != papers.Count || replies.Count == 0 || minutes.Any(m => m == null))
            throw new InvalidDataException("Missing response or council record.");
        var person = world.Career;
        var seen = new HashSet<CommunityEventId>();
        var last = person.StartedOn;
        var meetings = world.CommunityEvents.ToDictionary(e => e.Id);
        for (var i = 0; i < replies.Count; i++)
        {
            var reply = replies[i];
            if (reply == null || !seen.Add(reply.Meeting) || reply.Signed < last || reply.Signed > world.CurrentDate ||
                !Enum.IsDefined(reply.Answer) || reply.Member != person.CharacterId ||
                !meetings.TryGetValue(reply.Meeting, out var evening) || evening.OrganizationId != reply.Group ||
                evening.Kind != CommunityEventKind.Culture || evening.Outcome?.Result != CommunityEventResult.Completed ||
                !evening.Outcome.Participants.Contains(reply.Member) || evening.EventDate < person.StartedOn ||
                reply.Signed.DayNumber - evening.EventDate.DayNumber is < 0 or > 13 ||
                minutes.LastOrDefault(m => m.Group == reply.Group && m.On <= reply.Signed) is not { } prior ||
                prior.Permits() || prior.On >= evening.EventDate)
                throw new InvalidDataException("This signature has no eligible meeting.");
            var proof = reply.Evidence();
            var paper = papers[i];
            if (paper.Id != proof.Id || paper.Date != proof.Date || paper.Description != proof.Description ||
                paper.Provenance != DataProvenance.Simulated || paper.RestrictedTo?.SequenceEqual([reply.Group]) != true ||
                !paper.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Altered group response.");
            last = reply.Signed;
        }
    }
}
