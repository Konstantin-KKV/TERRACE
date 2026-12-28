using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CircuitStarts.Germany)]
    [InlineData(CircuitStarts.Serbia)]
    [InlineData(CircuitStarts.Spain)]
    [InlineData(CircuitStarts.Bosnia)]
    [InlineData(CircuitStarts.Belarus)]
    [InlineData(CircuitStarts.Scotland)]
    [InlineData(CircuitStarts.NorthernIreland)]
    [InlineData(CircuitStarts.Kosovo)]
    [InlineData(CircuitStarts.Albania)]
    [InlineData(CircuitStarts.Cyprus)]
    [InlineData(CircuitStarts.Turkiye)]
    [InlineData(CircuitStarts.Ukraine)]
    [InlineData(CircuitStarts.Italy)]
    [InlineData(CircuitStarts.Israel)]
    [InlineData(CircuitStarts.Brazil)]
    [InlineData(CircuitStarts.Morocco)]
    public void CircuitReview_each_installed_country_keeps_its_own_dated_record(string pack)
    {
        var world=CircuitStarts.CreateCountry(pack,99,null);
        var original=ReopenMotion(world);
        Assert.Empty(original.CivicLife);
        var owner=world.SelectedOrganizationId!.Value;
        var country=world.CountryOf(world.Organizations[owner].ClubId)!.Id;
        CivicPilot.EnableRegional(world,AccessClimate.Deliberate);
        Assert.Throws<InvalidOperationException>(()=>CivicPilot.EnableRegional(world,AccessClimate.Standard));
        Assert.Equal(original.History.Select(h=>h.Id),world.History.Take(original.History.Count).Select(h=>h.Id));
        Assert.Equal(world.Countries.Count,world.CivicLife.Count);
        Assert.Equal(world.Countries.Count,world.CivicLife.Select(h=>h.Record).Distinct().Count());
        var opened=ReopenMotion(world);
        var sim=CampaignSimulator.ForLivePilot(opened);
        Assert.Null(sim.ReadingAuthority(owner));
        var on=new DateOnly(2026,10,1);
        sim.AdvanceTo(on);
        var restored=ReopenMotion(opened);
        var office=Assert.IsType<NationalInstitutionalProfile>(sim.ReadingAuthority(owner));
        Assert.Equal(country,office.Country);
        Assert.Equal(AccessClimate.Deliberate,office.Charter.Pace);
        Assert.Equal(opened.CivicLife,restored.CivicLife);
        Assert.Equal(restored.Countries.Count*2,restored.CivicLife.Count);
        Assert.Equal(office,restored.CivicOn(country,on));
        Assert.Equal(original.CircuitOrigin,restored.CircuitOrigin);
        Assert.Equal(original.ClubTransitions.Count,restored.ClubTransitions.Count);
        Assert.Equal(2,sim.CommunityLeadDays(owner,CommunityEventKind.Culture,CommunityEventScale.Local));
        Assert.Equal(4+office.ReadingExtension(),sim.CommunityLeadDays(owner,CommunityEventKind.Culture,CommunityEventScale.Open));
    }

    [Theory]
    [InlineData(99, AccessClimate.Standard)]
    [InlineData(18, AccessClimate.Volatile)]
    public void CircuitReview_domestic_evidence_survives_switch_reload_and_the_next_term(int seed,AccessClimate pace)
    {
        var home=CircuitStarts.CountryOptions(CircuitStarts.Germany).Single(x=>x.GroupName=="Der Papierkahn");
        var other=CircuitStarts.CountryOptions(CircuitStarts.Serbia).Single(x=>x.GroupName=="Rani voz");
        var world=CircuitStarts.CreateLinked(seed,home.Group);
        CivicPilot.EnableRegional(world,pace);
        var sim=CampaignSimulator.ForLivePilot(world);
        var day=new DateOnly(2026,10,1);
        sim.AdvanceTo(day);
        var paper=sim.ReadingAuthority(home.Group)!;
        var abroad=sim.ReadingAuthority(other.Group)!;
        Assert.NotEqual(paper.Country,abroad.Country);
        Assert.NotEqual(paper.Charter,abroad.Charter);
        var slot=sim.NextStoryEvening(home.Group,CommunityEventScale.Open)!;
        Console.WriteLine($"REGION {seed} {pace} {paper.Priority()}/{abroad.Priority()} {paper.ReadingExtension()}/{abroad.ReadingExtension()} {slot.Preview.Date:yyyy-MM-dd} {slot.Preview.Cost}");
        var now=world.Organizations[home.Group].Cash;
        var paid=sim.ScheduleCommunityEvent(home.Group,CommunityEventKind.Culture,CommunityEventScale.Open,slot.Preview.Date,null);
        Assert.Equal(now-paid.Cost,world.Organizations[home.Group].Cash);
        world.SelectOrganization(other.Group);
        var copy=ReopenMotion(world);
        var next=day.AddYears(1);
        sim.AdvanceTo(next);
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(next);
        var final=ReopenMotion(copy);
        var meeting=Assert.Single(final.CommunityEvents,e=>e.Id==paid.Id);
        Assert.Equal(CommunityEventResult.Completed,meeting.Outcome!.Result);
        Assert.Equal(other.Group,final.SelectedOrganizationId);
        Assert.Equal(world.CivicLife,final.CivicLife);
        Assert.Equal(world.LinkedCircuit,final.LinkedCircuit);
        Assert.Equal(paper.Record,final.CivicOn(paper.Country,next)!.Previous);
        Assert.Equal(abroad.Record,final.CivicOn(abroad.Country,next)!.Previous);
        Assert.True(final.CivicOn(paper.Country,next)!.Signals.Culture>0);
        Assert.Null(CampaignSimulator.ForLivePilot(final).ReadCivicPeriod(other.Group,final.CivicOn(paper.Country,next)!.Record)!.Meeting);
        Assert.Single(final.Transactions,t=>t.Id==paid.TransactionId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CircuitReview_the_combined_calendar_keeps_each_nation_across_five_octobers(bool inland)
    {
        var world=CircuitStarts.Create(99,inland,RegionalCircuitCampaign.CustomsHouseStand);
        CivicPilot.EnableRegional(world,AccessClimate.Volatile);
        var on=world.CurrentDate.AddYears(5);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(on);
        var loaded=ReopenMotion(world);
        Assert.Equal(world.Countries.Count*6,loaded.CivicLife.Count);
        Assert.Equal(world.CivicLife,loaded.CivicLife);
        foreach (var country in world.Countries.Keys)
        {
            var issues=loaded.CivicLife.Where(h=>h.Country==country).ToArray();
            Assert.Equal(6,issues.Length);
            Assert.Equal(issues.Take(5).Select(x=>x.Record),issues.Skip(1).Select(x=>x.Previous!.Value));
        }
    }

    [Fact]
    public void CircuitReview_small_party_can_afford_a_local_reading_even_when_the_regional_desk_has_more_notice()
    {
        var stand=CircuitStarts.CountryOptions(CircuitStarts.Serbia).Single(x=>x.GroupName=="Rani voz");
        var world=CircuitStarts.CreateLinked(99,stand.Group);
        CivicPilot.EnableRegional(world,AccessClimate.Standard);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,10,1));
        var authority=sim.ReadingAuthority(stand.Group)!;
        Assert.Equal(6,CommunityEventCatalog.OpenReadingDays(authority));
        Assert.Null(sim.NextStoryEvening(stand.Group,CommunityEventScale.Open));
        var offered=sim.NextStoryEvening(stand.Group)!;
        Assert.True(offered.Preview.Date <= world.CurrentDate.AddDays(6));
        var on=world.CurrentDate.AddDays(6);
        var risk=ReopenMotion(world);
        var planner=CampaignSimulator.ForLivePilot(risk);
        var charge=planner.ScheduleCommunityEvent(stand.Group,CommunityEventKind.Culture,CommunityEventScale.Open,on,null);
        Assert.Equal(52.5m,charge.Cost);
        planner.AdvanceTo(on);
        var failed=ReopenMotion(risk).CommunityEvents.Single(e=>e.Id==charge.Id);
        Assert.Equal(CommunityEventResult.Understaffed,failed.Outcome!.Result);
        Assert.Equal(0,failed.Outcome.Impact);
        var paid=sim.ScheduleCommunityEvent(stand.Group,CommunityEventKind.Culture,CommunityEventScale.Local,on,null);
        Assert.Equal(35m,paid.Cost);
        sim.AdvanceTo(on);
        Assert.Equal(CommunityEventResult.Completed,ReopenMotion(world).CommunityEvents.Single(e=>e.Id==paid.Id).Outcome!.Result);
    }

    [Fact]
    public void CircuitReview_cannot_be_removed_reordered_or_backfilled()
    {
        var w=CircuitStarts.CreateLinked(99,null);
        CivicPilot.EnableRegional(w,AccessClimate.Standard);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2026,10,1));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["FormatVersion"]=302,304));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["CivicLife"]=null,304));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["CivicLife"]!.AsArray().RemoveAt(1),304));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["CivicLife"]![0]!["Country"]!["Value"]=Guid.Empty,304));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["CivicLife"]![w.Countries.Count]!["Signals"]!["Culture"]=150,304));
        var old=CircuitStarts.CreateLinked(99,null);
        CampaignSimulator.ForLivePilot(old).AdvanceTo(old.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>CivicPilot.EnableRegional(old,AccessClimate.Standard));
        Assert.Empty(old.CivicLife);
    }
}
