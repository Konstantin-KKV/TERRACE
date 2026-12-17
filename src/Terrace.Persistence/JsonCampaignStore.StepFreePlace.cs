using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Use event positions, including a return on the same calendar day.
    // The guest order and its payment have already passed the queue replay.
    private static void ValidateLevelAccess(WorldState w,GuestSector pool,Fixture game,
        Dictionary<Guid,int> paid,Dictionary<Guid,int> returns,Dictionary<EventId,int> passes)
    {
        int Position(HistoricalEvent expected)
        {
            if(!passes.Remove(expected.Id,out int i)) throw new InvalidDataException("Missing level-access receipt.");
            var note=w.History[i];
            if(note.Type!=expected.Type || note.Date!=expected.Date || note.Provenance!=DataProvenance.Simulated ||
               note.RestrictedTo==null || !note.RestrictedTo.SequenceEqual(expected.RestrictedTo!) ||
               !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
               note.Date> w.CurrentDate || note.Date>=game.Date)
                throw new InvalidDataException("Invalid level-access receipt or visibility.");
            return i;
        }
        var moves=new List<(int Start,int End,int Number)>();
        foreach(var order in pool.Orders)
        {
            if(order.Platform is not { } place) continue;
            var start=Position(place.Evidence(pool,order,false));
            int end=returns.GetValueOrDefault(order.Payment,int.MaxValue);
            if(place.On<order.PaidOn || start<=paid[order.Payment] || start>=end ||
               place.Number<1 || place.Number>pool.PlatformCapacity() || place.On>order.ReturnedOn)
                throw new InvalidDataException("Invalid ticket for a level-access exchange.");
            if(place.Released is { } day)
            {
                var release=Position(place.Evidence(pool,order,true));
                if(day<place.On || day>order.ReturnedOn || release<=start || release>=end)
                    throw new InvalidDataException("Invalid surrender of a level-access place.");
                end=release;
            }
            moves.Add((start,end,place.Number));
        }
        int[] heldUntil=new int[pool.PlatformCapacity()];
        foreach(var move in moves.OrderBy(m=>m.Start))
        {
            var next=Array.FindIndex(heldUntil,t=>t<move.Start);
            if(next<0 || next+1!=move.Number || heldUntil[next]>0 && w.History[heldUntil[next]].Date>w.History[move.Start].Date)
                throw new InvalidDataException("The level-access platform was occupied or out of sequence.");
            heldUntil[next]=move.End;
        }
    }
}
