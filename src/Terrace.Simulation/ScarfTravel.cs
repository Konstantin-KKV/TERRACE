using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ScarfOffer(PersonalTripId Ticket, FixtureId Game, ScarfTrip Scarf)
{
    public Guid Item => Scarf.Item;
    public Guid Run => Scarf.Run;
    public int Condition => Scarf.Before;
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<ScarfOffer> ScarfOffers(FixtureId id)
    {
        if (_world.Career is not { IsPersonalMode:true } career ||
            career.Trips.Find(t => t.FixtureId == id) is not { Result:null, Scarf:null } ticket ||
            ticket.Pledge?.Alone == false || !_world.GoodsRuns.Exists(r =>
                r.Proof.Kind == GoodsKind.Scarf && r.Transfer()?.Holder == career.CharacterId)) return [];
        var game = GetFixture(id);
        var today = _world.CurrentDate;
        if (game.Kind != FootballFixtureKind.Club || game.Date <= today || game.Result != null ||
            ticket.BookedOn > today || ticket.TransactionId == Guid.Empty) return [];
        // A season book has a single debit for several covered home places.
        var account = career.CharacterId.Value.ToString();
        if (!_world.Transactions.Any(t => t.Id == ticket.TransactionId && t.Source == account &&
                t.Amount < 0 && t.Date <= ticket.BookedOn &&
                (t.Amount == -ticket.Cost || ticket is { Cost:0, ClubCard:not null, Travel:PersonalTravel.HomeTicket })))
            return [];

        var choices = new List<ScarfOffer>();
        foreach (var job in _world.GoodsRuns)
        {
            if (job.Proof.Kind != GoodsKind.Scarf || job.Transfer() is not { } sale ||
                sale.Holder != career.CharacterId || job.Lots.Count == 0) continue;
            if (career.Trips.Exists(t => t.Scarf is { } packed && packed.Item == sale.Item &&
                (packed.End == null || packed.MatchDay == game.Date))) continue;
            int before = ScarfTrip.Condition(career,sale.Item);
            if (before <= 0) continue;
            var scarf = new ScarfTrip(job.Id,sale.Item,sale.Record,job.Receipt,job.Lots[0].Record,
                job.Proof.Design,job.Proof.Revision,today,game.Date,before);
            if (scarf.Matches(job,career.CharacterId)) choices.Add(new(ticket.Id,id,scarf));
        }
        return choices;
    }

    public void PackScarf(ScarfOffer offer)
    {
        if (offer == null || !ScarfOffers(offer.Game).Contains(offer))
            throw new InvalidOperationException("The scarf, ticket or travel date has changed.");
        var career = ActiveCareer();
        int slot = career.Trips.FindIndex(t => t.Id == offer.Ticket);
        var ticket = career.Trips[slot];
        career.Trips[slot] = ticket with { Scarf=offer.Scarf };
        _world.History.Add(offer.Scarf.Evidence(career.CharacterId,ticket,false));
    }

    // A repair belongs to the last actual wear, even after a later unused reservation.
    // The settling stamp, receipt and original on-return condition stay immutable.
    public ScarfMend? PreviewScarfMend(PersonalTripId id)
    {
        if (_world.Career is not { IsPersonalMode:true, IsRetired:false } career ||
            career.Trips.Find(t=>t.Id==id)?.Scarf is not { End:{ Result:ScarfResult.Worn } end,Repair:null } cloth ||
            ScarfTrip.LastWear(career,cloth.Item)?.Id != id ||
            career.Trips.Exists(t=>t.Scarf is { End:null } hold && hold.Item==cloth.Item)) return null;
        var day=_world.CurrentDate;
        if (end.Day>=day || ItineraryAt(career,day)!=null || JourneyHomeHours(day)>0 ||
            PersonalFreeHours(day)<ScarfMend.Hours) return null;
        return ScarfMend.On(day,end.After);
    }

    public void MendScarf(PersonalTripId id, ScarfMend quote)
    {
        if (quote==null || PreviewScarfMend(id)!=quote)
            throw new InvalidOperationException("Check the last outing and today's free hour.");
        var career=ActiveCareer();
        int slot=career.Trips.FindIndex(t=>t.Id==id);
        var ticket=career.Trips[slot];
        var cloth=ticket.Scarf! with { Repair=quote };
        var evidence=cloth.RepairEvidence(career.CharacterId,ticket);
        career.Trips[slot]=ticket with { Scarf=cloth };
        _world.History.Add(evidence);
    }

    private void ResolveScarf(Fixture game)
    {
        if (_world.Career is not { } career) return;
        int slot = career.Trips.FindIndex(t => t.FixtureId == game.Id && t.Scarf is { End:null });
        if (slot < 0) return;
        var ticket = career.Trips[slot];
        var stamp = _world.PassportStamps.FirstOrDefault(s => s.CharacterId == career.CharacterId &&
            s.FixtureId == game.Id && s.Date == game.Date);
        bool rain = StandConditions.For(_world,game).Sky == StandSky.Rain;
        FinishScarf(career,slot,ticket.Scarf!.Resolve(ticket,stamp,rain));
    }

    private void FinishScarf(PersonalCareer career, int slot, ScarfEnd end)
    {
        var ticket = career.Trips[slot];
        if (ticket.Scarf is not { End:null } scarf) throw new InvalidOperationException("No scarf is packed.");
        var closed = scarf with { End=end };
        career.Trips[slot] = ticket with { Scarf=closed };
        _world.History.Add(closed.Evidence(career.CharacterId,ticket,true));
    }
}
