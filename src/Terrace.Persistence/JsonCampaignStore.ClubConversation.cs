using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateClubConversations(WorldState world,int version)
    {
        var proof = world.History.Where(h => h.Type == ClubConversation.Evidence).ToArray();
        if (world.Career is not { Conversations: { } items } career)
        {
            if (version == ConversationVersion || proof.Length > 0)
                throw new InvalidDataException("A club discussion is missing.");
            return;
        }
        if (version < ConversationVersion || items.Count == 0 || items.Count != proof.Length || career.OtherClubs == null)
            throw new InvalidDataException("A conversation needs an earlier club declaration.");
        var order = world.History.Select((h,i) => (h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id) => order[id].Count()==1 ? order[id].First() : -1;
        var spoken = new HashSet<EventId>();
        var pairs = new HashSet<(ClubId,CharacterId)>();
        var invitations = new Dictionary<EventId,ClubConversation>();
        for (int i=0;i<items.Count;i++)
        {
            var c = items[i];
            var note = proof[i];
            if (c == null || c.Record.Value == Guid.Empty || c.Record != note.Id || At(note.Id) < 0 ||
                note.Date != c.Day || c.Day > world.CurrentDate || i>0 && c.Day < items[i-1].Day ||
                note.RestrictedTo is not { Count:0 } || note.Provenance != DataProvenance.Simulated ||
                !note.RelatedEntityIds.SequenceEqual(c.References(career.CharacterId)) || note.Description != c.Caption())
                throw new InvalidDataException("Invalid private trip conversation.");
            if (c.Invitation is { } source)
            {
                if (!invitations.Remove(source,out var invite) || !invite.CanMeet(c.Day) ||
                    invite.Meeting(c.Day) != c with { Record=default } ||
                    !world.Relationships.Any(r => r.From == c.Friend && r.To == career.CharacterId) ||
                    !world.Relationships.Any(r => r.To == c.Friend && r.From == career.CharacterId))
                    throw new InvalidDataException("Missing, expired or reused ticket invitation.");
                continue;
            }
            if (!spoken.Add(c.Admission) || !pairs.Add((c.Team,c.Friend)) ||
                career.Trips.Find(t => t.OutcomeId == c.Admission) is not { } ticket ||
                ClubConversation.Ask(world,career,ticket,c.Friend,c.Day,id => At(id)>=0 && At(id)<At(note.Id))
                    != c with { Record=default })
                throw new InvalidDataException("Missing acquaintance, ticket or opposing fixture.");
            if (c.Reply == ClubReply.Invite) invitations.Add(c.Record,c);
        }
    }
}
