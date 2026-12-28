using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void GuestEdition_scope_depends_on_actual_competition_stage_date_and_ground()
    {
        const AdmissionFinding yes=AdmissionFinding.Required,no=AdmissionFinding.OutsideList,unknown=AdmissionFinding.Unknown;
        Assert.Equal(new[]{yes,yes,yes,no,yes},GuestMatch.Edition.Select(e=>e.Gate.Finding()));
        var cup=GuestMatch.Find(5)!.Gate;
        Assert.Equal(no,(cup with {Day=new(2026,9,30)}).Finding());
        Assert.Equal(yes,(cup with {Day=new(2026,10,1)}).Finding());
        Assert.Equal(no,(cup with {LeagueVenue=false}).Finding());
        Assert.Equal(unknown,(cup with {LeagueVenue=null}).Finding());
        Assert.Equal(unknown,(cup with {Competition=RussianCompetition.Unmapped}).Finding());
        Assert.Equal(unknown,(cup with {Stage=RussianStage.League}).Finding());
        Assert.Equal(unknown,(cup with {Mens=false}).Finding());
        Assert.Equal(unknown,(cup with {Association="pilot"}).Finding());
        Assert.Equal(unknown,(cup with {Day=new(2027,10,1)}).Finding());
        Assert.Equal(yes,(cup with {Stage=RussianStage.CupFinal,LeagueVenue=false}).Finding());
        Assert.All(GuestMatch.Edition,g=>Assert.False(g.CanPlan(g.Day)));
    }

    [Fact]
    public void GuestEdition_validates_the_bundled_sources_and_fails_closed_on_bad_references()
    {
        var edition=GuestEdition.First;
        edition.Validate();
        var last=edition.Matches.Last();
        foreach(var invalid in new[]{last with {Number=4},last with {Gate=last.Gate with {LeagueVenue=null}},
            last with {Journey=-10m},last with {GroundRu=""},last with {Notice=edition.Matches.First().Notice},
            last with {Gate=last.Gate with {Association="pilot"}},last with {Notice="file://bad/source"}})
        {
            var broken=edition with {Matches=[..edition.Matches.Take(4),invalid]};
            var e=Assert.Throws<InvalidDataException>(()=>broken.Validate());
            Assert.Contains("match 5",e.Message);
        }
    }

    private static WorldState MoscowCareer(DateOnly on)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(sim.CareerChoices().Single(c=>c.Name=="Aida Karimova").Id);
        sim.AdvanceTo(on);
        return CivicSave(world);
    }

    [Theory]
    [InlineData(2,true,false)]
    [InlineData(3,true,false)]
    [InlineData(4,false,false)]
    [InlineData(4,false,true)]
    [InlineData(5,true,false)]
    public void GuestEdition_books_a_private_journey_and_rechecks_work_on_matchday(int number,bool required,bool work)
    {
        var match=GuestMatch.Find(number)!;
        var start=match.Day.AddDays(-7);
        var world=MoscowCareer(start);
        var sim=CampaignSimulator.ForLivePilot(world);
        var who=world.Career!.CharacterId;
        var cash=world.PersonalBalance(who);
        var owner=world.SelectedOrganizationId!.Value;
        var clubCash=world.Organizations[owner].Cash;
        var free=sim.PersonalFreeHours(start);
        var time=sim.PersonalFreeHours(match.Day);
        var sequence=world.IdentifierSequence;
        Assert.Equal(GuestBlock.Date,sim.GuestJourney(1).Block);
        Assert.Throws<InvalidOperationException>(()=>sim.BookGuestJourney(1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>sim.BookGuestJourney(500));
        if(!work) MotionSlot(world,"guest-"+number);
        if(required)
        {
            Assert.Equal(GuestBlock.Card,sim.GuestJourney(number).Block);
            Assert.Throws<InvalidOperationException>(()=>sim.BookGuestJourney(number));
            Assert.Equal(sequence,world.IdentifierSequence);
            sim.RegisterGuestCard();
            Assert.Throws<InvalidOperationException>(()=>sim.RegisterGuestCard());
            Assert.Equal(free-1,sim.PersonalFreeHours(start));
        }
        else
        {
            Assert.Equal(GuestBlock.Date,sim.GuestRegistrationBlock());
            Assert.Throws<InvalidOperationException>(()=>sim.RegisterGuestCard());
            Assert.Equal(sequence,world.IdentifierSequence);
        }
        Assert.Equal(cash,world.PersonalBalance(who));
        Assert.Null(sim.GuestJourney(number).Block);
        var paid=sim.BookGuestJourney(number);
        Assert.Equal(required,paid.Card!=null);
        Assert.Equal(time-GuestTicket.Hours,sim.PersonalFreeHours(match.Day));
        Assert.Throws<InvalidOperationException>(()=>sim.BookGuestJourney(number));
        Assert.Equal(cash-match.Journey,world.PersonalBalance(who));
        Assert.Equal(clubCash,world.Organizations[owner].Cash);
        Assert.Contains(sim.PersonalHistory(who),e=>e.Id==paid.Record);
        Assert.False(sim.IsHistoryVisibleTo(world.History.Single(e=>e.Id==paid.Record),owner));
        var copy=CivicSave(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        if(work)
        {
            Assert.Equal(match.Day,play.PreviewPersonalEmployment(PersonalEmployment.FullTime).ConflictDay);
            play.ChangePersonalEmployment(PersonalEmployment.FullTime);
            MotionSlot(copy,"guest-work");
        }
        play.AdvanceTo(match.Day);
        var saved=CivicSave(copy);
        var attended=Assert.Single(saved.Career!.GuestTickets!);
        Assert.Equal(work?GuestEntry.Busy:GuestEntry.Present,attended.Result!.Entry);
        Assert.Equal(work?0:1,saved.Memories.Count(m=>m.HistoricalEventId==attended.Result.Record));
        Assert.DoesNotContain(saved.PassportStamps,s=>s.Date==match.Day && s.CharacterId==who);
        Assert.Single(saved.Transactions,t=>t.Category=="Personal: "+GuestTicket.Charge);
        if(number!=3) return;
        CheckGuestEdition(saved);
        CampaignSimulator.ForLivePilot(saved).AdvanceTo(new DateOnly(2031,12,30));
        var past=CivicSave(saved);
        Assert.Equal(attended,Assert.Single(past.Career!.GuestTickets!));
        MotionSlot(past,"guest-past");
    }

    [Fact]
    public void GuestEdition_reuses_a_card_only_when_the_next_notice_requires_it()
    {
        var w=MoscowCareer(new DateOnly(2026,7,11));
        var s=CampaignSimulator.ForLivePilot(w);
        s.RegisterGuestCard();
        var ticket=s.BookGuestJourney(2);
        Assert.Equal(ticket.Card,s.BookGuestJourney(3).Card);
        s.AdvanceTo(new DateOnly(2026,8,11));
        Assert.Null(s.BookGuestJourney(4).Card);
        s.AdvanceTo(new DateOnly(2026,10,6));
        Assert.Equal(ticket.Card,s.BookGuestJourney(5).Card);
        s.AdvanceTo(new DateOnly(2026,10,13));
        var saved=CivicSave(w);
        Assert.Equal(4,saved.Career!.GuestTickets!.Count);
        Assert.Single(saved.History,h=>h.Type==GuestRegistration.Evidence);
    }

    [Fact]
    public void GuestEdition_cannot_debit_a_different_city_or_charge_the_organization()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var run=CampaignSimulator.ForLivePilot(world);
        var other=run.CareerChoices().First(c=>(c.Locality??world.Clubs[c.ClubAffinity].City)!="Moscow");
        run.BeginPersonalCareer(other.Id);
        Assert.Equal(GuestBlock.Location,run.GuestRegistrationBlock());
        Assert.Equal(GuestBlock.Location,run.GuestJourney(2).Block);
        Assert.Throws<InvalidOperationException>(()=>run.RegisterGuestCard());
        var moscow=MoscowCareer(new DateOnly(2026,7,5));
        run=CampaignSimulator.ForLivePilot(moscow);
        run.RegisterGuestCard();
        run.BookGuestJourney(2);
        run.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>run.BookGuestJourney(3));
        run.AdvanceTo(GuestMatch.Find(2)!.Day);
        var saved=CivicSave(moscow);
        Assert.Equal(GuestEntry.Present,saved.Career!.GuestTickets!.Single().Result!.Entry);
        Assert.False(saved.Career.IsPersonalMode);
    }

    private static void CheckGuestEdition(WorldState saved)
    {
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(saved,path,compress:false);
            var original=File.ReadAllText(path);
            foreach(var change in new[]{"Version","Remove","Owner","Date","Match","Card","Charge","Memory","Result"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(301,j["FormatVersion"]!.GetValue<int>());
                var c=j["PersonalCareer"]!;
                var t=c["GuestTickets"]![0]!;
                switch(change)
                {
                    case "Version": j["FormatVersion"]=300;break;
                    case "Remove": c.AsObject().Remove("GuestTickets");break;
                    case "Owner": c.AsObject().Remove("GuestCard");break;
                    case "Date": c["GuestCard"]!["On"]="2026-07-20";break;
                    case "Match": t["Number"]=4;break;
                    case "Card": t["Card"]=null;break;
                    case "Charge": j["Transactions"]!.AsArray().Single(p=>
                        p!["Category"]!.GetValue<string>()=="Personal: "+GuestTicket.Charge)!["Amount"]=-1;break;
                    case "Memory": t["Result"]!["Entry"]=1;break;
                    case "Result": t["Result"]=null;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
