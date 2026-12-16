using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class SportingSocietyTests
{
    private static (WorldState World,CampaignSimulator Sim,Character Actor) Start(int seed=99,string name="Mikhail Orlov")
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var sim=CampaignSimulator.ForLivePilot(world);
        var actor=sim.CareerChoices().Single(c=>c.Name==name);
        sim.BeginPersonalCareer(actor.Id);
        return (world,sim,actor);
    }

    private static WorldState Roundtrip(WorldState world,Action<JsonObject>? tamper=null)
    {
        var file=Path.GetTempFileName();
        try
        {
            var store=new JsonCampaignStore();
            store.Save(world,file);
            if (tamper!=null)
            {
                var j=JsonNode.Parse(File.ReadAllText(file))!.AsObject();
                tamper(j);
                File.WriteAllText(file,j.ToJsonString());
            }
            return store.Load(file);
        }
        finally { File.Delete(file); }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(100)]
    public void Monthly_calendar_agrees_with_daily_scan_and_only_shows_three_finished_games(int years)
    {
        var north=SportingSociety.North;
        var start=new DateOnly(2026,7,1);
        var epoch=start.AddYears(years);
        // Include February, a short December horizon, the final representable day and a partial opening month.
        foreach (var date in Enumerable.Range(0,366).Select(epoch.AddDays)
            .Concat([DateOnly.MaxValue,DateOnly.MaxValue.AddDays(-22),start,start.AddDays(10)]))
        {
            var days=Enumerable.Range(1,Math.Min(SportingSociety.Window,DateOnly.MaxValue.DayNumber-date.DayNumber))
                .Select(date.AddDays).ToArray();
            foreach (var gap in new[]{1,2})
            {
                var expected=days.Skip(gap-1).SelectMany(d=>north.Sections.Where(h=>h.Plays(d))
                    .Select(h=>north.Fixture(99,h.Game,d)));
                Assert.Equal(expected,north.Upcoming(99,date,gap));
            }
            foreach (var h in north.Sections)
            {
                var recent=Enumerable.Range(0,Math.Min(125,date.DayNumber-start.DayNumber)).Select(i=>date.AddDays(-i))
                    .Where(h.Plays).Take(3).Select(d=>north.Fixture(99,h.Game,d));
                Assert.Equal(recent,north.Recent(99,h.Game,start,date));
            }
        }
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void Public_gates_match_the_private_ticket_without_manufacturing_other_visits(int seed)
    {
        var (world,sim,actor)=Start(seed);
        Assert.Empty(sim.SectionResults(SectionGame.Volleyball));
        var ice=sim.SocietyCalendar().First(o=>o.Game.Section.Game==SectionGame.IceHockey);
        var net=sim.SocietyCalendar().First(o=>o.Game.Section.Game==SectionGame.Volleyball);
        var paid=sim.BuySocietyTicket(ice);
        sim.AdvanceTo(paid.Day.AddDays(-1));
        Assert.Empty(sim.SectionResults(SectionGame.IceHockey));
        Assert.Equal(net.Game,Assert.Single(sim.SectionResults(SectionGame.Volleyball)));
        sim.AdvanceTo(paid.Day);
        var stored=Roundtrip(world);
        var read=CampaignSimulator.ForLivePilot(stored);
        var ledger=stored.Transactions.ToArray();
        var events=stored.History.ToArray();
        var seen=Assert.Single(read.SectionResults(SectionGame.IceHockey));
        Assert.Equal(ice.Game,seen);
        var visit=Assert.Single(stored.Career!.SectionPasses!);
        Assert.Equal(SectionEntry.Present,visit.Result!.Entry);
        Assert.Equal((seen.Home,seen.Away,seen.Gate),(visit.Result.Home,visit.Result.Away,visit.Result.Gate));
        Assert.Equal(net.Game,Assert.Single(read.SectionResults(SectionGame.Volleyball)));
        Assert.Empty(read.SectionContacts(net.Game.Id));
        read.SetSocietyEnabled(false);
        Assert.Empty(read.SectionResults(SectionGame.IceHockey));
        read.SetSocietyEnabled(true);
        Assert.Equal(seen,Assert.Single(read.SectionResults(SectionGame.IceHockey)));
        Assert.Equal(ledger,stored.Transactions);
        Assert.Equal(events,stored.History);
        Assert.Equal(visit,Assert.Single(Roundtrip(stored).Career!.SectionPasses!));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void Paused_calendar_protects_the_hall_ticket_and_football_clash_without_selling_new_places(int seed)
    {
        var (world,sim,actor)=Start(seed);
        var original=sim.SocietyCalendar();
        var ticket=sim.BuySocietyTicket(original.First(o=>o.Game.Section.Game==SectionGame.IceHockey));
        var other=original.First(o=>o.Game.Section.Game==SectionGame.Basketball);
        var free=sim.PersonalFreeHours(ticket.Day);
        var records=world.History.Count;
        var cash=world.PersonalBalance(actor.Id);
        sim.SetSocietyEnabled(false);
        var saved=Roundtrip(world);
        Assert.Equal(world.CurrentDate,saved.SectionsPausedOn);
        var game=CampaignSimulator.ForLivePilot(saved);
        var paid=Assert.Single(game.SocietyCalendar());
        Assert.Equal(SectionBlock.Held,paid.Block);
        Assert.Equal(free,game.PersonalFreeHours(ticket.Day));
        Assert.Throws<InvalidOperationException>(()=>game.BuySocietyTicket(other));
        Assert.Throws<InvalidOperationException>(()=>game.BookPersonalTrip(paid.Football!.Value,PersonalTravel.HomeTicket));
        Assert.Equal(records,saved.History.Count);
        Assert.Equal(cash,saved.PersonalBalance(actor.Id));
        game.AdvanceTo(ticket.Day.AddDays(1));
        game.SetSocietyEnabled(false);
        Assert.Equal(world.CurrentDate,saved.SectionsPausedOn);
        Assert.Empty(game.SocietyCalendar());
        Assert.Empty(game.SectionContacts(ticket.Match));
        var after=Roundtrip(saved);
        Assert.Equal(SectionEntry.Present,Assert.Single(after.Career!.SectionPasses!).Result!.Entry);
        Assert.Throws<InvalidDataException>(()=>Roundtrip(after,x=>x.Remove("SectionsPausedOn")));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(after,x=>x["FormatVersion"]=74));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(after,x=>x["SectionsPausedOn"]="2026-09-10"));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(after,x=>x["SectionsPausedOn"]="2026-06-30"));
        var live=CampaignSimulator.ForLivePilot(after);
        live.SetSocietyEnabled(true);
        var invite=live.SectionContacts(ticket.Match).First(c=>c.Blocked==null);
        live.SetSocietyEnabled(false);
        Assert.Throws<InvalidOperationException>(()=>live.AcceptSectionContact(invite));
        live.SetSocietyEnabled(true);
        var next=live.SocietyCalendar().First(o=>o.Game.Id==other.Game.Id);
        live.BuySocietyTicket(next);
        var on=Roundtrip(after);
        Assert.Null(on.SectionsPausedOn);
        Assert.Equal(2,on.Career!.SectionPasses!.Count);
        Assert.Equal(2,on.Transactions.Count(t=>t.Category=="Personal: "+SectionPass.Charge));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void An_unused_module_does_not_change_five_seasons_of_football_or_create_daily_records(int seed)
    {
        var (world,game,_)=Start(seed);
        var other=Roundtrip(world);
        var disabled=CampaignSimulator.ForLivePilot(other);
        disabled.SetSocietyEnabled(false);
        Assert.Empty(disabled.SocietyCalendar());
        var day=world.CurrentDate.AddYears(5);
        game.AdvanceTo(day);
        disabled.AdvanceTo(day);
        var after=Roundtrip(other);
        Assert.False(after.CanHaveSectionBooking(day));
        Assert.Equal(world.Transactions,after.Transactions);
        Assert.Equal(world.History.Select(h=>(h.Id,h.Type,h.Description)),after.History.Select(h=>(h.Id,h.Type,h.Description)));
        Assert.Equal(world.Fixtures.Select(f=>(f.Id,f.Result)),after.Fixtures.Select(f=>(f.Id,f.Result)));
        Assert.Null(after.Career!.SectionPasses);
        Assert.Empty(after.SectionPrints);
        var reopened=CampaignSimulator.ForLivePilot(after);
        reopened.SetSocietyEnabled(true);
        Assert.Equal(game.SocietyCalendar(),reopened.SocietyCalendar());
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void Hockey_takes_a_real_member_out_of_the_matchday_roster_and_leaves_no_football_stamp(int seed)
    {
        var (world,sim,actor)=Start(seed);
        var offer=sim.SocietyCalendar().First(o=>o.Game.Section.Game==SectionGame.IceHockey);
        Assert.Null(offer.Block);
        var id=offer.Football!.Value;
        var before=world.PersonalBalance(actor.Id);
        var hours=sim.PersonalFreeHours(offer.Game.Day);
        var ticket=sim.BuySocietyTicket(offer);
        Assert.Equal(before-14m,world.PersonalBalance(actor.Id));
        Assert.Equal(hours-3,sim.PersonalFreeHours(ticket.Day));
        Assert.Throws<InvalidOperationException>(()=>sim.BuySocietyTicket(offer));
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(id,PersonalTravel.HomeTicket));
        var loaded=Roundtrip(world);
        var resumed=CampaignSimulator.ForLivePilot(loaded);
        resumed.SetPersonalMode(false);
        var group=loaded.Organizations.Values.Single(g=>g.Members.ContainsKey(actor.Id) && g.Name=="North Stand Collective");
        loaded.SelectOrganization(group.Id);
        resumed.ConfirmMatchdayPlan(group.Id,id,MatchdayPlanCatalog.HomeBanner);
        resumed.AdvanceTo(ticket.Day);
        var saved=Roundtrip(loaded);
        var report=saved.Career!.SectionPasses!.Single().Result!;
        Assert.Equal(SectionEntry.Present,report.Entry);
        Assert.DoesNotContain(actor.Id,saved.MatchdayPlans.Single(p=>p.FixtureId==id && p.OrganizationId==group.Id).Outcome!.Attendees);
        Assert.Single(saved.Memories,m=>m.HistoricalEventId==report.Record);
        Assert.False(resumed.HasAttended(actor.Id,id));
        Assert.Equal(offer.Game.Home,report.Home);
        Assert.Equal(offer.Game.Gate,report.Gate);
        Assert.Equal(1,saved.Transactions.Count(t=>t.Category=="Personal: "+SectionPass.Charge));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(loaded,j=>j["FormatVersion"]=71));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(loaded,j=>j["PersonalCareer"]!["SectionPasses"]![0]!["Result"]!["Gate"]=1));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(loaded,j=>j["PersonalCareer"]!["SectionPasses"]![0]!["Section"]="other"));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(loaded,j=>j["Transactions"]!.AsArray().First(x=>(string?)x!["Destination"]==SectionPass.Charge)!["Amount"]=-1));
    }

    [Fact]
    public void Football_first_prevents_hockey_and_reading_the_offers_does_not_activate_the_module()
    {
        var (world,sim,actor)=Start();
        var ticket=sim.SocietyCalendar().First(o=>o.Game.Section.Game==SectionGame.IceHockey);
        sim.BookPersonalTrip(ticket.Football!.Value,PersonalTravel.HomeTicket);
        Assert.Equal(SectionBlock.Football,sim.SocietyCalendar().Single(o=>o.Game.Id==ticket.Game.Id).Block);
        Assert.Throws<InvalidOperationException>(()=>sim.BuySocietyTicket(ticket));
        sim.AdvanceTo(ticket.Game.Day);
        Assert.True(sim.HasAttended(actor.Id,ticket.Football!.Value));
        var saved=Roundtrip(world,j=>Assert.True((int)j["FormatVersion"]!<74));
        Assert.Null(saved.Career!.SectionPasses);
        Assert.DoesNotContain(saved.History,h=>h.Type is SectionPass.Ordered or SectionPass.Played);
    }

    [Fact]
    public void Four_separate_scored_events_replay_without_indexing_results_by_purchase_order()
    {
        var (world,sim,actor)=Start(99,"Aida Karimova");
        var offers=sim.SocietyCalendar().DistinctBy(o=>o.Game.Section.Game).Reverse().ToArray();
        Assert.Equal(4,offers.Length);
        foreach (var offer in offers) sim.BuySocietyTicket(offer);
        sim.AdvanceTo(offers.Max(o=>o.Game.Day));
        var saved=Roundtrip(world);
        Assert.All(saved.Career!.SectionPasses!,p=>Assert.Equal(SectionEntry.Present,p.Result!.Entry));
        Assert.Equal(4,saved.Career.SectionPasses!.Select(p=>p.Section).Distinct().Count());
        Assert.Equal(4,saved.History.Count(h=>h.Type==SectionPass.Played));
        Assert.Equal(39m,-saved.Transactions.Where(t=>t.Category=="Personal: "+SectionPass.Charge).Sum(t=>t.Amount));
    }

    [Fact]
    public void Remote_supporters_cannot_walk_into_a_city_game_and_unsupported_clubs_have_no_schedule()
    {
        var (_,remote,_)=Start(99,"Yuri Gromov");
        var home=remote.SocietyCalendar();
        Assert.NotEmpty(home);
        Assert.All(home,o=>Assert.IsType<SectionBlock>(o.Block));
        Assert.Contains(home,o=>o.Block==SectionBlock.Location);
        Assert.Throws<InvalidOperationException>(()=>remote.BuySocietyTicket(home[0]));
        var world=CircuitStarts.Create(99,false,CircuitStarts.Options(false).First().Group);
        var other=CampaignSimulator.ForLivePilot(world);
        other.BeginPersonalCareer(other.CareerChoices().First(c=>c.ClubAffinity!=SportingSociety.North.Club).Id);
        Assert.Empty(other.SocietyCalendar());
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void Real_contacts_cost_time_and_two_different_sections_can_lead_to_a_shared_shift(int seed)
    {
        var (world,sim,actor)=Start(seed);
        var event1=sim.SocietyCalendar().First(o=>o.Game.Section.Game==SectionGame.IceHockey);
        var first=sim.BuySocietyTicket(event1);
        var second=sim.BuySocietyTicket(sim.SocietyCalendar().First(o=>o.Game.Section.Game==SectionGame.Basketball));
        Assert.Empty(sim.SectionContacts(first.Match));
        sim.AdvanceTo(first.Day);
        Assert.Empty(sim.SectionContacts(first.Match));
        sim.AdvanceTo(first.Day.AddDays(1));
        var guests=sim.SectionContacts(first.Match);
        Assert.True(guests.Count>=2);
        var meeting=guests.Single(o=>world.Characters[o.Contact].Name=="Elena Sokolova");
        Assert.NotNull(meeting);
        Assert.Null(meeting.Blocked);
        var hours=sim.PersonalFreeHours(first.Day.AddDays(1));
        var record=sim.AcceptSectionContact(meeting);
        Assert.Equal(hours-2,sim.PersonalFreeHours(first.Day.AddDays(1)));
        var friend=record.Contact;
        Assert.Throws<InvalidOperationException>(()=>sim.AcceptSectionContact(meeting));
        Assert.Empty(sim.SectionContacts(first.Match));
        var next=Roundtrip(world);
        var live=CampaignSimulator.ForLivePilot(next);
        live.AdvanceTo(second.Day);
        var shift=live.SectionContacts(second.Match).First();
        Assert.NotNull(shift);
        Assert.Equal(friend,shift.Contact);
        Assert.Equal(record.Receipt,shift.Intro);
        var prior=next.Relationships.Single(t=>t.From==friend && t.To==actor.Id);
        var time=live.PersonalFreeHours(second.Day);
        var worked=live.AcceptSectionContact(shift);
        Assert.Equal(time-3,live.PersonalFreeHours(second.Day));
        var loaded=Roundtrip(next);
        Assert.Equal(2,loaded.Career!.SectionFriends!.Count);
        Assert.Contains(loaded.Career.Activities,a=>a.RecordId==worked.Action && a.Kind==PersonalActionKind.Volunteer);
        Assert.Equal(Math.Min(100,prior.Trust+3),loaded.Relationships.Single(t=>t.From==friend && t.To==actor.Id).Trust);
        Assert.Throws<InvalidDataException>(()=>Roundtrip(loaded,j=>j["FormatVersion"]=74));
        Assert.Throws<InvalidDataException>(()=>Roundtrip(loaded,j=>j["PersonalCareer"]!["SectionFriends"]![1]!["Introduction"]=null));
    }
}
