using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateContinuity(WorldState world,int version)
    {
        var notes=world.History.Where(h=>h.Type==ClubContinuity.Evidence).ToArray();
        if (world.Career is not {Continuity:{ } item} career)
        {
            if (version==ContinuityVersion || notes.Length!=0)
                throw new InvalidDataException("A club continuity decision is missing.");
            return;
        }
        int Position(EventId id)=>world.History.FindIndex(h=>h.Id==id);
        bool Earlier(EventId id)=>Position(id)>=0 && Position(id)<Position(item.Record);
        var trips=career.Trips.Where(t=>t.FixtureId==item.Next).ToArray();
        if (version<ContinuityVersion || item.On>world.CurrentDate || notes is not [var note] ||
            item.Record.Value==Guid.Empty || note.Id!=item.Record || note.Date!=item.On ||
            note.RestrictedTo is not {Count:0} || note.Provenance!=DataProvenance.Simulated ||
            note.Description!=item.Caption() || !note.RelatedEntityIds.SequenceEqual(item.References(career.CharacterId)) ||
            !Earlier(item.Transfer) || !Earlier(item.Home) ||
            ClubContinuity.FirstHome(world,career,item.On)!=item with {Record=default,Ticket=null} ||
            (item.Ticket is { } ticket
                ? trips is not [{Travel:PersonalTravel.HomeTicket} paid] || paid.BookedId!=ticket ||
                    paid.BookedOn!=item.On || paid.OtherSide!=null || !Earlier(ticket)
                : trips.Length!=0 || world.PassportStamps.Any(s=>s.CharacterId==career.CharacterId && s.FixtureId==item.Next)))
            throw new InvalidDataException("Invalid home match, club transfer, ticket or dated decision.");
    }
}
