using Terrace.Core;

namespace Terrace.Simulation;

public enum SectionBlock { Football, Away, Held, Busy, Money, Time, Health, Full, Location }
public sealed record SectionOffer(SectionFixture Game,FixtureId? Football,SectionBlock? Block);

public sealed partial class CampaignSimulator
{
    public void SetSocietyEnabled(bool enabled)
    {
        if (enabled==(_world.SectionsPausedOn==null)) return;
        _world.SetSectionPause(enabled ? null : _world.CurrentDate);
    }

    public IReadOnlyList<SectionOffer> SocietyCalendar()
    {
        var career=ActiveCareer();
        var actor=GetCharacter(career.CharacterId);
        if (SportingSociety.For(_world,actor.ClubAffinity) is not { } society) return [];
        // During a suspension only commitments already paid for may appear.
        // Leave the original time, conflict and settlement rules in force.
        if (_world.SectionsPausedOn!=null)
        {
            if (!_world.CanHaveSectionBooking(_world.CurrentDate) || career.SectionPasses==null) return [];
            return career.SectionPasses.Where(t=>t.Result==null && t.Day>_world.CurrentDate).OrderBy(t=>t.Day)
                .Select(t=>new SectionOffer(society.Fixture(_world.RandomSeed,t.Game,t.Day),
                    _world.Fixtures.FirstOrDefault(f=>f.Date==t.Day && _world.SupporterVenueOf(actor.ClubAffinity,f)!=null)?.Id,
                    SectionBlock.Held)).ToArray();
        }
        var result=new List<SectionOffer>();
        var club=_world.Clubs[actor.ClubAffinity];
        var start=_world.CurrentDate;
        var end=start.AddDays(Math.Min(SportingSociety.Window, DateOnly.MaxValue.DayNumber-start.DayNumber));
        var games=_world.Fixtures.Where(f=>f.Date>start && f.Date<=end &&
            _world.SupporterVenueOf(club.Id,f)!=null).ToLookup(f=>f.Date);
        foreach (var game in society.Upcoming(_world.RandomSeed,start))
        {
            var day=game.Day;
            var section=game.Section;
            var football=games[day].FirstOrDefault();
            SectionBlock? block=career.SocietyDay(day)!=null ? SectionBlock.Held
                : game.Gate>=section.Capacity ? SectionBlock.Full
                : LocalityOf(actor)!=club.City ? SectionBlock.Location
                : career.Trips.Any(t=>!PersonalRefund.Closed(t) && GetFixture(t.FixtureId).Date==day)
                    || career.AwayDays?.Any(d=>d.Day==day)==true ? SectionBlock.Football
                : ItineraryAt(career,day)!=null || JourneyHomeHours(day)>0 ? SectionBlock.Away
                : career.CourtHours(day)>0 || _world.CommunityEvents.Any(e=>e.EventDate==day &&
                    _world.Organizations[e.OrganizationId].Members.TryGetValue(actor.Id,out var role)
                    && WorldState.IsCurrentMember(role)) ? SectionBlock.Busy
                : PersonalFreeHours(day)<section.Hours ? SectionBlock.Time
                : career.Health<15 ? SectionBlock.Health
                : _world.PersonalBalance(actor.Id)<section.Price ? SectionBlock.Money : null;
            result.Add(new(game,football?.Id,block));
        }
        return result;
    }

    public IReadOnlyList<SectionFixture> SectionResults(SectionGame game)
    {
        var career=ActiveCareer();
        if (_world.SectionsPausedOn!=null ||
            SportingSociety.For(_world,GetCharacter(career.CharacterId).ClubAffinity) is not { } society ||
            !society.Sections.Any(s=>s.Game==game)) return [];
        return society.Recent(_world.RandomSeed,game,career.StartedOn,_world.CurrentDate).ToArray();
    }

    public SectionPass BuySocietyTicket(SectionOffer shown)
    {
        var career=ActiveCareer();
        var offer=SocietyCalendar().SingleOrDefault(o=>o.Game.Id==shown.Game.Id);
        if (offer==null || offer.Block!=null || offer!=shown)
            throw new InvalidOperationException("Recheck this section, date and price.");
        var game=offer.Game;
        var section=game.Section;
        var payment=PersonalPayment(career.CharacterId,-section.Price,SectionPass.Charge);
        var receipt=AddPersonalHistory(SectionPass.Ordered,game.Booking,career.CharacterId.Value,game.Id,payment);
        var ticket=new SectionPass(game.Society,section.Code,game.Id,game.Day,_world.CurrentDate,
            section.Game,section.Price,section.Hours,payment,receipt.Id);
        (career.SectionPasses??=[]).Add(ticket);
        return ticket;
    }

    private void ResolveSocietyGame(DateOnly day)
    {
        if (!_world.CanHaveSectionBooking(day) || _world.Career is not {SectionPasses:{ } passes} career ||
            career.SocietyDay(day) is not {Result:null} ticket) return;
        var actor=GetCharacter(career.CharacterId);
        var society=SportingSociety.For(_world,actor.ClubAffinity)!;
        var game=society.Fixture(_world.RandomSeed,ticket.Game,day);
        var entry=_world.Fixtures.Any(f=>f.Date==day && HasAttended(actor.Id,f.Id)) ? SectionEntry.Football
            : LocalityOf(actor)!=_world.Clubs[actor.ClubAffinity].City ? SectionEntry.Away
            : PersonalHoursBalance(day)<0 ? SectionEntry.WorkConflict
            : career.Health<15 ? SectionEntry.Unwell : SectionEntry.Present;
        var record=AddPersonalHistory(SectionPass.Played,game.Report(entry),actor.Id.Value,game.Id,ticket.Receipt.Value);
        passes[passes.IndexOf(ticket)]=ticket with {Result=new(entry,game.Home,game.Away,game.Gate,record.Id)};
        if (entry!=SectionEntry.Present) return;
        career.Health=Math.Max(0,career.Health-ticket.Hours);
        AddMemories([actor.Id],record,game.Report(entry),game.Home>game.Away ? 3 : 2,true);
    }
}
