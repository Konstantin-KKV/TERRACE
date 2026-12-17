using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>One accounting period of the identification trial. These are the
/// known booked admissions only. Never extrapolate the turnover of a stadium.</summary>
public sealed record GateReceipts(int Tickets,int Independent,int Shared,int Unused,int Returned,
    decimal Charged,decimal Credits,Guid Seal)
{
    public decimal Retained()=>Charged-Credits;
    public int Pressure()=>Charged<=0 ? 0 : (int)Math.Min(4m,decimal.Ceiling(4m*Credits/Charged));

    public static GateReceipts? Read(WorldState w,ClubTransition policy,DateOnly end,IReadOnlySet<FixtureId> games)
    {
        if(w.Career is not { } career || !career.Trips.Exists(t=>t.Travel==PersonalTravel.HomeTicket)) return null;
        var tickets=career.Trips.Where(t=>games.Contains(t.FixtureId) && t.Travel==PersonalTravel.HomeTicket &&
            t.Result!=null).ToDictionary(t=>t.FixtureId);
        if(tickets.Count==0) return null;
        var selected=w.Fixtures.Where(f=>f.HomeClubId==policy.ClubId && f.Kind==FootballFixtureKind.Club &&
            tickets.ContainsKey(f.Id) && f.Date>=policy.TransferOn && f.Date<end && w.StadiumIdentificationOn(f)==policy)
            .OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).ToArray();
        if(selected.Length==0) return null;
        var marks=w.PassportStamps.Where(s=>s.CharacterId==career.CharacterId &&
            tickets.ContainsKey(s.FixtureId)).ToDictionary(s=>s.FixtureId);
        var links=new List<Guid> { policy.Id.Value };
        decimal charged=0,credits=0;
        int independent=0,shared=0,returned=0;
        foreach(var f in selected)
        {
            var ticket=tickets[f.Id];
            if(ticket.OutcomeId is not { } resolution) throw new InvalidDataException("Unresolved admission in gate review.");
            decimal cost=ticket.Cost;
            if(cost==0)
            {
                var pass=career.HomeBooks?.Find(b=>b?.Pass?.Payment==ticket.TransactionId)?.Pass;
                if(pass?.Places is not {Length:>0} || !pass.Places.Any(p=>p?.Game==f.Id))
                    throw new InvalidDataException("No prepaid value for this gate review.");
                cost=pass.Cost/pass.Places.Length;
            }
            charged+=cost;
            links.AddRange([f.Id.Value,ticket.BookedId.Value,ticket.TransactionId,resolution.Value]);
            if(ticket.Result!=PersonalTripResult.Cancelled && marks.TryGetValue(f.Id,out var stamp))
            {
                if(stamp.PersonalTripId==ticket.Id && ticket.Result==PersonalTripResult.Attended) ++independent;
                else if(stamp.PlanId!=null && ticket.Result==PersonalTripResult.AttendedWithGroup) ++shared;
                else throw new InvalidDataException("Attendance and paid gate review disagree.");
                links.Add(stamp.HistoryId.Value);
            }
            else if(ticket.Result==PersonalTripResult.Cancelled)
            {
                var note=w.History.Find(e=>e.Id==resolution && e.Type==PersonalRefund.Evidence);
                var creditId=note?.RelatedEntityIds.LastOrDefault();
                var credit=w.Transactions.Find(t=>t.Id==creditId && t.Category==PersonalRefund.Category);
                if(credit==null || credit.Amount!=cost) throw new InvalidDataException("Missing credit for returned home ticket.");
                ++returned;
                credits+=credit.Amount;
                links.Add(credit.Id);
            }
            else if(ticket.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup)
                throw new InvalidDataException("Missing stamp for paid gate review.");
        }
        // Public review cites only this digest. Individual ticket and wallet
        // identifiers, mandates and medical reasons stay in the private file.
        string Amount(decimal x)=>x.ToString("G29",System.Globalization.CultureInfo.InvariantCulture);
        var body=JsonSerializer.SerializeToUtf8Bytes(new {end,links,sales=Amount(charged),returns=Amount(credits),independent,shared,returned});
        return new(selected.Length,independent,shared,selected.Length-independent-shared-returned,returned,
            charged,credits,new Guid(SHA256.HashData(body).AsSpan(0,16)));
    }
}
