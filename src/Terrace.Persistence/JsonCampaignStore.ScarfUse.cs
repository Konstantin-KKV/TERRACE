using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateScarfUse(WorldState w, int version)
    {
        var trips = w.Career?.Trips.Where(t => t.Scarf != null).ToArray() ?? [];
        int expected = trips.Length + trips.Count(t => t.Scarf!.End != null);
        if (expected == 0 && version == ScarfVersion || expected > 0 && version < ScarfVersion ||
            w.History.Count(e => e.Type is ScarfTrip.Signup or ScarfTrip.Settlement) != expected)
            throw new InvalidDataException("Incomplete scarf history.");
        if (expected == 0) return;
        var index = IndexFor(w);
        var owner = w.Career!.CharacterId;
        var (At, Check) = MatchRecordOrder(w,trips);
        var goods = w.GoodsRuns.ToLookup(g => g.Id);
        var stamps = w.PassportStamps.Where(s => s.CharacterId == owner).ToLookup(s => s.FixtureId);
        var uses = trips.Select(t => (Ticket:t,Scarf:t.Scarf!,Start:Check(t.Scarf!.Evidence(owner,t,false))));
        foreach (var serial in uses.GroupBy(use => use.Scarf.Item))
        {
            int after = ScarfTrip.NewCondition;
            int last = -1;
            var dates = new HashSet<DateOnly>();
            foreach (var (ticket,cloth,start) in serial.OrderBy(u=>u.Start))
            {
                if (goods[cloth.Run].ToArray() is not [var job] || !cloth.Matches(job,owner) ||
                    index.Fixtures[ticket.FixtureId] is not [{ Kind:FootballFixtureKind.Club } game] ||
                    game.Date != cloth.MatchDay || !dates.Add(game.Date) || cloth.Packed >= game.Date ||
                    cloth.Packed > w.CurrentDate || cloth.Packed < ticket.BookedOn ||
                    At(cloth.Receipt) >= At(cloth.Delivery) || At(cloth.Delivery) >= At(cloth.Sale) ||
                    At(ticket.BookedId) >= start || At(cloth.Sale) >= start || last >= start ||
                    last >= 0 && w.History[last].Date > cloth.Packed || after <= 0 || cloth.Before != after)
                    throw new InvalidDataException("Invalid scarf ownership, condition or reservation order.");
                if (cloth.End is not { } end)
                {
                    if (ticket.Result != null || ticket.Pledge?.Alone == false || game.Result != null || game.Date <= w.CurrentDate)
                        throw new InvalidDataException("Scarf still packed on a settled ticket.");
                    last = int.MaxValue;
                    continue;
                }
                last = Check(cloth.Evidence(owner,ticket,true));
                int cause = At(end.Source);
                if (cause <= start || cause >= last || end.Day != w.History[cause].Date ||
                    end.Day < cloth.Packed || end.Day > w.CurrentDate || end.Day > game.Date)
                    throw new InvalidDataException("Invalid scarf settlement order.");
                if (ticket.Pledge is { Alone:false } stay)
                {
                    if (end != new ScarfEnd(stay.On,ScarfResult.StayedAway,stay.Evidence(owner,ticket).Id,null,after))
                        throw new InvalidDataException("Scarf travelled during a boycott.");
                }
                else if (ticket.Result is PersonalTripResult.Cancelled or PersonalTripResult.MissedDeparture)
                {
                    if (end.Result != ScarfResult.Returned || end.Source != ticket.OutcomeId || end.Stamp != null || end.After != after)
                        throw new InvalidDataException("Returned ticket caused scarf wear.");
                }
                else if (game.Result == null || ticket.OutcomeId == null || end.Day != game.Date ||
                    end != cloth.Resolve(ticket,stamps[game.Id].FirstOrDefault(),MatchWeather.For(w,game).Rain) ||
                    (ticket.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup) !=
                        (end.Result == ScarfResult.Worn))
                    throw new InvalidDataException("Scarf wear disagrees with attendance or match weather.");
                after = end.After;
            }
        }
    }
}
