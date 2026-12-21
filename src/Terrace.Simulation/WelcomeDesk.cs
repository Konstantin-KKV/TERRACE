using Terrace.Core;

namespace Terrace.Simulation;

public enum WelcomeBlock { Gallery, Admission, Hours, Health }

public sealed record WelcomeOffer(PersonalTripId Ticket, FixtureId Game, DateOnly Today, DateOnly MatchDay,
    int AvailableHours, int Health, bool Release, WelcomeBlock? Block, SectionSwap? Place);

public sealed partial class CampaignSimulator
{
    public WelcomeOffer? WelcomeDesk(FixtureId id)
    {
        if (_world.Career is not { IsPersonalMode:true } career ||
            career.Trips.Find(t=>t.FixtureId==id) is not
                { Travel:PersonalTravel.HomeTicket, Venue:MatchdayVenue.Home, Result:null, OtherSide:null } ticket ||
            ticket.Welcome?.End != null || ticket.Pledge?.Alone == false) return null;
        var game = GetFixture(id);
        if (game.Kind != FootballFixtureKind.Club || game.Date <= _world.CurrentDate || game.Result != null) return null;
        int hours = PersonalHoursBalance(game.Date);
        bool release = ticket.Welcome != null;
        WelcomeBlock? block = release ? null :
            ticket.Place is { Section:HomeSection.Gallery, Released:null } ? WelcomeBlock.Gallery :
            !PersonalAccess(career,game) ? WelcomeBlock.Admission :
            hours < WelcomeShift.Hours ? WelcomeBlock.Hours :
            career.Health < WelcomeShift.MinimumHealth + 5 ? WelcomeBlock.Health : null;
        return new(ticket.Id, id, _world.CurrentDate, game.Date, hours, career.Health, release, block, ticket.Place);
    }

    public void ChooseWelcome(WelcomeOffer offer)
    {
        if (offer == null || offer.Block != null || WelcomeDesk(offer.Game) != offer)
            throw new InvalidOperationException("The match, ticket or time available has changed.");
        var career = ActiveCareer();
        int slot = career.Trips.FindIndex(t => t.Id == offer.Ticket);
        if (offer.Release)
        {
            FinishWelcome(career,slot,WelcomeResult.Released,null,offer.Today);
            return;
        }
        var ticket = career.Trips[slot];
        var shift = new WelcomeShift(offer.Today, offer.MatchDay);
        career.Trips[slot] = ticket with { Welcome=shift };
        _world.History.Add(shift.Evidence(career.CharacterId, ticket, false));
    }

    private void FinishWelcome(PersonalCareer career, int slot, WelcomeResult result, EventId? source, DateOnly day)
    {
        var ticket = career.Trips[slot];
        if (ticket.Welcome is not { End:null } shift) throw new InvalidOperationException("No open welcome duty.");
        var finished = shift with { End=new(day, result, source) };
        career.Trips[slot] = ticket with { Welcome=finished };
        _world.History.Add(finished.Evidence(career.CharacterId,ticket,true));
        if (result != WelcomeResult.Served) return;
        career.Health -= WelcomeShift.Fatigue;
        UpdateRecognition(career);
    }

    private void ResolveWelcome(Fixture game)
    {
        if (_world.Career is not { } career) return;
        int slot = career.Trips.FindIndex(t=>t.FixtureId==game.Id && t.Welcome is { End:null });
        if (slot < 0) return;
        var ticket = career.Trips[slot];
        // An early volunteer enters separately. A shortfall releases the
        // extra hour and leaves the personal ticket and existing stamp intact.
        var admitted = ticket.Result == PersonalTripResult.Attended &&
            _world.PassportStamps.Any(s => s.PersonalTripId==ticket.Id && s.CharacterId==career.CharacterId &&
                s.FixtureId==game.Id && s.Date==game.Date && s.HistoryId==ticket.OutcomeId);
        var result = !admitted ? WelcomeResult.Missed
            : PersonalHoursBalance(game.Date)<0 ? WelcomeResult.ShortOfTime
            : career.Health<WelcomeShift.MinimumHealth ? WelcomeResult.Rested : WelcomeResult.Served;
        FinishWelcome(career,slot,result,ticket.OutcomeId,game.Date);
    }
}
