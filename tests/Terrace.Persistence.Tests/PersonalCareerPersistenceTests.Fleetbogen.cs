using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState PrintedInHamburg(int slot, bool linked=false)
    {
        var g=FleetbogenPress.Group(slot);
        var w=linked ? CircuitStarts.CreateLinked(99,g) : CircuitStarts.CreateCountry(CircuitStarts.Germany,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.True(FleetbogenPress.Participates(w,g));
        Assert.Null(sim.YearbookProposal(g,IndexStyle.Type));
        var preview=sim.NextPressEvening(g)!;
        Assert.Equal(35m,preview.Cost);
        sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,preview.Date,null);
        Assert.Null(sim.YearbookProposal(g,IndexStyle.Hall));
        sim.AdvanceTo(preview.Date);
        Assert.NotNull(w.CommunityEvents.Single(e=>e.OrganizationId==g).Outcome!.CollectibleId);
        return w;
    }

    [Theory]
    [InlineData(227,IndexStyle.BackPage,IndexStyle.Hall,48,23,5,false)]
    [InlineData(247,IndexStyle.BackPage,IndexStyle.Appeal,18,35,5,false)]
    [InlineData(248,IndexStyle.Hall,IndexStyle.BackPage,4,35,2,false)]
    [InlineData(248,IndexStyle.Hall,IndexStyle.Type,12,35,3,false)]
    [InlineData(227,IndexStyle.BackPage,IndexStyle.Hall,48,23,5,true)]
    public void Fleetbogen_edition_terms_follow_real_voters_and_the_next_paid_local_booking(
        int slot,IndexStyle refused,IndexStyle choice,int price,int nextCost,int volunteers,bool linked)
    {
        var w=PrintedInHamburg(slot,linked);
        var g=FleetbogenPress.Group(slot);
        var original=w.Organizations[g];
        var sim=CampaignSimulator.ForLivePilot(w);
        var first=sim.NextPressEvening(g)!;
        Assert.Null(sim.YearbookProposal(g,IndexStyle.Artwork));
        Assert.Null(sim.YearbookProposal(g,IndexStyle.Country));
        var negative=sim.YearbookProposal(g,refused)!;
        Assert.False(negative.Accepted());
        sim.DecideYearbook(negative);
        Assert.Equal(original.Cash,w.Organizations[g].Cash);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        var vote=sim.YearbookProposal(g,choice)!;
        Assert.Equal(original.Governance,vote.Rule);
        Assert.True(vote.Accepted());
        if(slot==227) Assert.Equal((4,5,3),(vote.Support,vote.Total,vote.Required));
        if(slot==247) Assert.Equal((2,2,2),(vote.Support,vote.Total,vote.Required));
        var result=sim.DecideYearbook(vote);
        Assert.Equal(original.Cash-price,w.Organizations[g].Cash);
        Assert.Equal(-price,w.Transactions.Single(t=>t.Id==result.Payment).Amount);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideYearbook(vote));
        Assert.Equal(first.Cost,sim.NextPressEvening(g)!.Cost);
        Assert.Equal(first.ExpectedParticipants,sim.NextPressEvening(g)!.ExpectedParticipants);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(result,w.GroupEdition(g,2026));
        var next=sim.NextPressEvening(g)!;
        Assert.Equal(nextCost,next.Cost);
        Assert.Equal(volunteers,next.ExpectedParticipants);
        if(choice==IndexStyle.Appeal) Assert.Equal(first.EstimatedImpact+2,next.EstimatedImpact);
        var open=sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Open,w.CurrentDate.AddDays(6));
        Assert.Equal(52.5m,open.Cost);
        Assert.Equal(original.Members.Count,open.ExpectedParticipants);
        var before=w.Organizations[g].Cash;
        var booked=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
        Assert.Equal(before-nextCost,w.Organizations[g].Cash);
        w=CoastsLoad(w);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(next.Date);
        w=CoastsLoad(w);
        var actual=w.CommunityEvents.Single(e=>e.Id==booked.Id).Outcome!;
        Assert.Equal(next.EstimatedImpact,actual.Impact);
        Assert.Equal(volunteers,actual.Participants.Count);
        Assert.Equal(original.Members.Count,w.Organizations[g].Members.Count);
        var year=SupporterYearbook.ForGroup(w,g).Review(2026);
        Assert.Equal(1,year.Publications);
        Assert.Equal(35+price+nextCost,year.Expenses);
        if(choice==IndexStyle.BackPage)
            Assert.All(actual.Participants,id=>Assert.True(FleetbogenPress.Statement(g,id)!.Advertising));
    }

    [Fact]
    public void Fleetbogen_declared_appeal_requires_present_signers_and_cannot_bind_the_next_year()
    {
        var w=PrintedInHamburg(247);
        var g=FleetbogenPress.Group(247);
        var sim=CampaignSimulator.ForLivePilot(w);
        var vote=sim.YearbookProposal(g,IndexStyle.Appeal)!;
        sim.DecideYearbook(vote);
        var roster=w.Organizations[g].Members.Keys.ToArray();
        Assert.Equal(2,FleetbogenPress.Interviews(w,g,roster,IndexStyle.Appeal));
        Assert.Equal(0,FleetbogenPress.Interviews(w,g,roster.Where(id=>!FleetbogenPress.Statement(g,id)!.TicketAppeal)
            .Append(roster.First(id=>FleetbogenPress.Statement(g,id)!.TicketAppeal)).ToList(),IndexStyle.Appeal));
        Assert.Null(FleetbogenPress.Terms(w,g,CommunityEventKind.Culture,CommunityEventScale.Local,
            new(2026,12,30),new(2027,1,1)));
        sim.AdvanceTo(new(2027,1,1));
        w=CoastsLoad(w);
        Assert.NotNull(w.GroupEdition(g,2026));
        Assert.Null(w.GroupEdition(g,2027));
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Null(sim.YearbookProposal(g,IndexStyle.Appeal));
        var next=sim.NextPressEvening(g)!;
        sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
        sim.AdvanceTo(next.Date);
        sim.DecideYearbook(sim.YearbookProposal(g,IndexStyle.Type)!);
        w=CoastsLoad(w);
        Assert.Equal(IndexStyle.Type,w.GroupEdition(g,2027)!.Style);
        Assert.Equal(IndexStyle.Appeal,w.GroupEdition(g,2026)!.Style);
    }

    [Fact]
    public void Fleetbogen_public_appeals_cannot_be_signed_by_a_career_on_the_players_behalf()
    {
        var w=PrintedInHamburg(247);
        var g=FleetbogenPress.Group(247);
        var sim=CampaignSimulator.ForLivePilot(w);
        var before=sim.YearbookProposal(g,IndexStyle.Appeal)!;
        var editor=w.Organizations[g].LeaderId!.Value;
        Assert.True(FleetbogenPress.Declared(w,g,editor)!.TicketAppeal);
        sim.BeginPersonalCareer(editor);
        Assert.Null(FleetbogenPress.Declared(w,g,editor));
        Assert.Null(sim.NextPressEvening(g));
        Assert.Null(sim.YearbookProposal(g,IndexStyle.Appeal));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideYearbook(before));
        var after=sim.YearbookProposal(g,IndexStyle.Appeal)!;
        Assert.Equal(before.Support-1,after.Support);
        Assert.False(after.Accepted());
        sim.DecideYearbook(after);
        w=CoastsLoad(w);
        Assert.Null(FleetbogenPress.Declared(w,g,editor));
        Assert.Null(w.GroupEdition(g,2026));
    }

    [Fact]
    public void Fleetbogen_hall_price_cannot_be_forged_and_works_at_exact_cash()
    {
        var w=PrintedInHamburg(227);
        var g=FleetbogenPress.Group(227);
        var sim=CampaignSimulator.ForLivePilot(w);
        var proposal=sim.YearbookProposal(g,IndexStyle.Hall)!;
        var org=w.Organizations[g];
        w.Organizations[g]=org with { Cash=47 };
        Assert.Throws<InvalidOperationException>(()=>sim.DecideYearbook(proposal));
        w.Organizations[g]=org;
        sim.DecideYearbook(proposal);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        var balance=w.Organizations[g];
        w.Organizations[g]=balance with { Cash=22 };
        Assert.NotNull(sim.NextPressEvening(g)!.Funding[0].UnavailableReason);
        w.Organizations[g]=balance with { Cash=23 };
        Assert.Null(sim.NextPressEvening(g)!.Funding[0].UnavailableReason);
        w.Organizations[g]=balance;
        var next=sim.NextPressEvening(g)!;
        var eventId=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,next.Date,null);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            foreach(var edit in new Action<JsonObject>[]
            {
                j=>j["FormatVersion"]=122,
                j=>j["Imprints"]![0]!["Style"]=(int)IndexStyle.Country,
                j=>{
                    j["CommunityEvents"]!.AsArray().First(e=>e!["Id"]!.GetValue<string>()==eventId.Id.Value.ToString())!["Cost"]=1;
                    j["Transactions"]!.AsArray().First(t=>t!["Id"]!.GetValue<string>()==eventId.TransactionId.ToString())!["Amount"]=-1;
                }
            })
            {
                var j=JsonNode.Parse(original)!.AsObject();
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
