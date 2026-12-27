using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(StartingRoute.Casual,"Nikita Lebedev")]
    [InlineData(StartingRoute.Active,"Aida Karimova")]
    [InlineData(StartingRoute.Volunteer,"Vera Antonova")]
    [InlineData(StartingRoute.Artist,"Yuri Gromov")]
    [InlineData(StartingRoute.Organizer,"Pavel Morozov")]
    public void Supporter_start_uses_real_cast_skills_ties_and_opening_terms(StartingRoute route,string name)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var stamp=(world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        var person=sim.CareerChoices().Single(c=>c.Name==name);
        var offer=sim.SupporterStarts(person.ClubAffinity).Single(o=>o.Route==route && o.Person==person.Id);
        var ties=world.Relationships.ToArray();
        var seats=world.Organizations.Values.Where(g=>g.Members.ContainsKey(person.Id))
            .Select(g=>(g.Id,g.Members[person.Id])).ToArray();
        var job=SupporterStart.Contract(route);
        var draft=new CareerApplication(Aim:SupporterStart.Aim(route));
        Assert.Throws<InvalidOperationException>(()=>sim.BeginFromRoute(offer with {Known=offer.Known+1},job,draft));
        Assert.Throws<InvalidOperationException>(()=>sim.BeginFromRoute(offer with {Route=(StartingRoute)100},job,draft));
        Assert.Null(world.Career);
        Assert.Equal(stamp,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        sim.BeginFromRoute(offer,job,draft);
        Assert.Empty(sim.SupporterStarts());
        Assert.Equal(ties,world.Relationships);
        var copy=CoastsLoad(world);
        Assert.Equal(offer,copy.Career!.StartAs);
        Assert.Equal(person.Skills.ToArray(),copy.Characters[person.Id].Skills.ToArray());
        Assert.Equal(seats,copy.Organizations.Values.Where(g=>g.Members.ContainsKey(person.Id))
            .Select(g=>(g.Id,g.Members[person.Id])).ToArray());
        Assert.Equal(PersonalCareer.SavingsFor(job),copy.PersonalBalance(person.Id));
        Assert.Equal(PersonalCareer.OpeningJob(job),copy.Career.Employment);
        Assert.Equal(draft.Aim,Assert.Single(copy.Career.Aims!).Aim);
        Assert.Empty(Assert.Single(copy.History,h=>h.Type==SupporterStart.Evidence).RestrictedTo!);
    }

    [Fact]
    public void Supporter_start_finishes_a_paid_commission_without_becoming_a_member()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=sim.SupporterStarts().Single(o=>o.Route==StartingRoute.Artist && world.Characters[o.Person].Name=="Yuri Gromov");
        sim.BeginFromRoute(start,CareerOpening.Regular,new(Aim:CareerAim.Artwork));
        var job=sim.AnswerDesignOffer(sim.DesignOffer(false,true)!,true);
        var cut=new ArtCut("Белый ромб",10,DesignColour.Red,DesignColour.White,ArtMotif.Band,DesignMaterial.Paper,0);
        var done=sim.SubmitArtwork(job.Brief,sim.PreviewArtwork(cut).Study!,true);
        Assert.Equal(ArtResult.Accepted,done.Closure!.Result);
        var copy=CoastsLoad(world);
        Assert.Equal(112m,copy.PersonalBalance(start.Person));
        Assert.Single(copy.StandDesigns);
        Assert.DoesNotContain(copy.Organizations.Values,g=>g.Members.ContainsKey(start.Person));
    }

    [Fact]
    public void Supporter_start_independent_visits_collects_and_meets_fellow_volunteers()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=sim.SupporterStarts().Single(o=>o.Route==StartingRoute.Casual && o.Person==Nikita);
        sim.BeginFromRoute(start,CareerOpening.Regular,new(Aim:CareerAim.Grounds));
        var game=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(new DateOnly(2026,7,15));
        sim.FilePassportKeepsake(game.Id,PassportKeepsakeKind.TicketCollection,"Home debut");
        sim.SetPersonalAim(CareerAim.Community);
        foreach(var day in new[]{FairDay,FairDay.AddDays(7)})
        {
            sim.AdvanceTo(day);
            sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        }
        sim.AdvanceTo(FairDay.AddDays(8));
        sim.MeetThroughInterest(sim.InterestInvitations().First());
        var copy=CoastsLoad(world);
        Assert.Single(copy.Career!.InterestSessions!);
        Assert.Equal(new[]{CareerAim.Grounds,CareerAim.Community},copy.Career.Aims!.Select(a=>a.Aim));
        Assert.DoesNotContain(copy.Organizations.Values,g=>g.Members.ContainsKey(Nikita));
        Assert.Single(CampaignSimulator.ForLivePilot(copy).PersonalTickets());
    }

    [Fact]
    public void Supporter_start_allows_other_terms_but_rejects_lost_invented_or_public_opening()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=sim.SupporterStarts().First(o=>o.Route==StartingRoute.Organizer);
        sim.BeginFromRoute(start,CareerOpening.Trainee,new(Aim:CareerAim.Archive));
        Assert.Equal(CareerAim.Archive,Assert.Single(CoastsLoad(world).Career!.Aims!).Aim);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                edit(root);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(root=>root["FormatVersion"]=204);
            Reject(root=>root["PersonalCareer"]!.AsObject().Remove("StartAs"));
            Reject(root=>root["PersonalCareer"]!["StartAs"]!["Known"]=start.Known+1);
            Reject(root=>root["PersonalCareer"]!["StartAs"]!["Route"]=0);
            Reject(root=>root["PersonalCareer"]!["StartAs"]!["Status"]=null);
            Reject(root=>root["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()==SupporterStart.Evidence)!["RestrictedTo"]=null);
        });
    }
}
