using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void PartnershipSlot(WorldState w, string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_PARTNERSHIP_OUT") is not {Length:>0} folder) return;
        var path = Path.Combine(folder,name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(w,path,compress:false);
    }

    [Theory]
    [InlineData(false,true)]
    [InlineData(true,true)]
    [InlineData(true,false)]
    public void Hearing_follows_the_transfer_date_and_keeps_the_earlier_vote(bool after,bool staffed)
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var owner=w.SelectedOrganizationId!.Value;
        var club=w.Organizations[owner].ClubId;
        var sim=CampaignSimulator.ForLivePilot(w);
        if(staffed) sim.RecruitMember(owner,Nikita);
        var first=w.Fixtures.Where(f=>f.HomeClubId==club).MinBy(f=>f.Date)!;
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        var prior=sim.SubmitHomePrice(sim.HomePriceBallot(owner,first.Id,2)!);
        Assert.True(prior.Mandate);
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,
            first.Date.AddDays(-4),null);
        sim.AdvanceTo(new DateOnly(2027,7,1));
        var target=w.Fixtures.Where(f=>f.HomeClubId==club && f.Date>=w.CurrentDate.AddDays(19)).MinBy(f=>f.Date)!;
        sim.AdvanceTo(target.Date.AddDays(-19));
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,
            target.Date.AddDays(after ? -12 : -16),null);
        sim.AdvanceTo(target.Date.AddDays(-18));
        var transfer=sim.FollowClubTransition(owner);
        sim.AdvanceTo(transfer.TransferOn);
        var fees=sim.RequestSupporterCredentials(owner);
        sim.AdvanceTo(target.Date.AddDays(-8));
        sim.ConfirmMatchdayPlan(owner,target.Id,MatchdayPlanCatalog.HomeBanner);
        var offer=sim.HomePriceBallot(owner,target.Id,6)!;
        Assert.NotNull(offer);
        Assert.Null(offer.Reference);
        var eligible = after && staffed;
        Assert.All(w.CommunityEvents.Where(e=>e.OrganizationId==owner),e=>Assert.Equal(staffed,e.Outcome!.Impact>0));
        Assert.Equal(eligible,offer.Partnership!=null);
        if(eligible) Assert.Equal(w.ClubTransitions.Single().TransferId,offer.Partnership!.Transfer);
        PartnershipSlot(w,!staffed?"short":after?"new-owner":"old-owner");
        var motion=sim.SubmitHomePrice(offer);
        Assert.True(motion.Mandate);
        sim.AdvanceTo(motion.Due);
        var later=CoastsLoad(w);
        Assert.Equal(eligible ? PricingAnswer.Granted : PricingAnswer.EvidenceRequired,
            later.PriceOrder(target.Id)!.AdmissionVote!.Reply);
        Assert.Equal(prior.Filed,later.PriceOrder(first.Id)!.AdmissionVote!.Filed);
        Assert.Equal(eligible ? 6 : 0,later.HomeReduction(target.Id,motion.Due));
        var sibling=later.Organizations.Values.Single(o=>o.Id!=owner && o.ClubId==club).Id;
        var peer=CampaignSimulator.ForLivePilot(later);
        var before=peer.OutlookFor(sibling,target.Id)!;
        Assert.True(before.Identification);
        Assert.Equal(eligible?6:0,before.PublicCut);
        Assert.InRange(before.ExpectedInterest,-12,12);
        Assert.Null(peer.MatchdayPlanFor(sibling,target.Id));
        peer.AdvanceTo(target.Date.AddDays(-2));
        var reserve=later.Organizations[sibling].Cash;
        if (eligible)
        {
            // Same day, same published tariff. Neither an unpayable bundle
            // nor taking control of the second group authorizes NPC spending.
            var lean=CoastsLoad(later);
            lean.Organizations[sibling]=lean.Organizations[sibling] with { Cash=87 };
            var halted=CampaignSimulator.ForLivePilot(lean);
            halted.AdvanceTo(target.Date);
            Assert.Equal(87m,lean.Organizations[sibling].Cash);
            Assert.DoesNotContain(lean.ClubTransitions.Single().Credentials,c=>c.SponsorId==sibling);
            Assert.Null(halted.MatchdayPlanFor(sibling,target.Id));
            var manual=CoastsLoad(later);
            manual.SelectOrganization(sibling);
            var held=CampaignSimulator.ForLivePilot(manual);
            held.AdvanceTo(target.Date);
            Assert.Equal(reserve,manual.Organizations[sibling].Cash);
            Assert.Null(held.MatchdayPlanFor(sibling,target.Id));
        }
        if(staffed && Environment.GetEnvironmentVariable("TERRACE_QA_TRIAL_OUT") is {Length:>0} trial)
        {
            var file=Path.Combine(trial,after?"trial.json":"no-cut.json");
            Assert.True(Path.IsPathFullyQualified(trial) && !File.Exists(file));
            new JsonCampaignStore().Save(later,file,compress:false);
        }
        peer.AdvanceTo(target.Date.AddDays(-1));
        var issued=later.ClubTransitions.Single().Credentials.Where(c=>c.TrialMatch==target.Id).ToArray();
        Console.WriteLine($"TRIAL price={before.PublicCut} interest={before.ExpectedInterest} reserve={reserve} left={later.Organizations[sibling].Cash} issued={issued.Length} crowd={peer.StandSequence(sibling,target.Id).PublicStudy}");
        Assert.Equal(eligible?1:0,issued.Length);
        Assert.Equal(eligible,peer.MatchdayPlanFor(sibling,target.Id)!=null);
        if(eligible)
        {
            var stamp=Assert.Single(issued);
            Assert.Equal(sibling,stamp.SponsorId);
            Assert.Equal("Elena Sokolova",later.Characters[stamp.CharacterId].Name);
            WithSave(path =>
            {
                var store=new JsonCampaignStore();
                store.Save(later,path,compress:false);
                var baseline=File.ReadAllText(path);
                JsonNode Receipt(JsonNode j)=>j["ClubTransitions"]![0]!["Credentials"]!.AsArray()
                    .Single(c=>c!["TrialMatch"]!=null)!;
                foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                    j=>j["FormatVersion"]=263,
                    j=>Receipt(j)["TrialMatch"]=null,
                    j=>Receipt(j)["TrialMatch"]!["Value"]=first.Id.Value,
                    j=>Receipt(j)["SponsorId"]!["Value"]=owner.Value
                })
                {
                    var j=JsonNode.Parse(baseline)!;
                    edit(j);
                    File.WriteAllText(path,j.ToJsonString());
                    Assert.Throws<InvalidDataException>(()=>store.Load(path));
                }
            });
            var paid=peer.MatchdayPlanFor(sibling,target.Id)!;
            Assert.Equal(reserve-paid.Cost-ClubTransition.CredentialPrice,later.Organizations[sibling].Cash);
            Assert.False(peer.IsHistoryVisibleTo(later.History.Single(e=>e.Id==motion.Evidence(
                later.PriceOrder(target.Id)!,target,true).Id),sibling));
        }
        var copy=CoastsLoad(later);
        var replay=CampaignSimulator.ForLivePilot(copy);
        replay.AdvanceTo(target.Date);
        var end=CoastsLoad(copy);
        Assert.Equal(before,CampaignSimulator.ForLivePilot(end).OutlookFor(sibling,target.Id));
        if(eligible) Assert.Contains(issued[0].CharacterId,replay.MatchdayPlanFor(sibling,target.Id)!.Outcome!.Attendees);
        Console.WriteLine($"PRICE owner={transfer.TransferOn} drive={w.CommunityEvents.Last().EventDate} game={target.Date} after={after} credentials={fees} yes={motion.Yes}/{motion.Required}");
    }

    [Theory]
    [InlineData(CounterRequest.Card,0)]
    [InlineData(CounterRequest.Community,2)]
    public void Casual_interest_uses_only_a_published_general_cut(CounterRequest request,int cut)
    {
        var (w,game,owner)=TicketRefusal(true);
        var play=CampaignSimulator.ForLivePilot(w);
        var offer=play.TicketCounter(owner,game.Id,request)!;
        var forecast=play.OutlookFor(owner,game.Id)!;
        play.MeetTicketOffice(owner,game.Id,offer);
        Assert.Equal(forecast,play.OutlookFor(owner,game.Id));
        play.AdvanceTo(offer.Effective());
        var next=play.OutlookFor(owner,game.Id)!;
        Assert.Equal(cut,next.PublicCut);
        Assert.Equal(request==CounterRequest.Card,next.CardOnly);
        Assert.Equal(cut/2,next.PriceResponse);
        Assert.Equal(forecast.RecentPoints,next.RecentPoints);
        Assert.Empty(w.Career!.Trips);
        Assert.Empty(w.PassportStamps.Where(s=>s.FixtureId==game.Id));
        Assert.Null(w.PriceOrder(game.Id)!.Outcome);
        Assert.Equal(next,CampaignSimulator.ForLivePilot(CoastsLoad(w)).OutlookFor(owner,game.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Earlier_season_and_renewed_food_drive_affect_a_real_ticket_sale(bool renew)
    {
        var (w,game,owner) = TicketRefusal(true);
        var sim = CampaignSimulator.ForLivePilot(w);
        var desk = sim.TicketCounter(owner,game.Id,CounterRequest.Community)!;
        sim.MeetTicketOffice(owner,game.Id,desk);
        sim.AdvanceTo(game.Date.AddYears(1).AddDays(-22));
        var next = w.Fixtures.Where(f => f.HomeClubId == game.HomeClubId &&
            f.Date >= w.CurrentDate.AddDays(16)).OrderBy(f => f.Date).First();
        Console.WriteLine($"PRICE return {game.Date} {next.Date} cash={w.Organizations[owner].Cash}");
        sim.AdvanceTo(next.Date.AddDays(-16));
        if (renew) sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,
            next.Date.AddDays(-11),null);
        sim.AdvanceTo(next.Date.AddDays(-8));
        sim.ConfirmMatchdayPlan(owner,next.Id,MatchdayPlanCatalog.HomeBanner);
        var offer = sim.HomePriceBallot(owner,next.Id,6)!;
        Assert.NotNull(offer);
        Assert.Null(offer.Reference);
        Assert.Null(sim.HomePriceBallot(owner,next.Id,2)!.Partnership);
        Assert.Equal(renew,offer.Partnership!=null);
        PartnershipSlot(w,renew ? "renew" : "expire");
        var prior = w.PriceOrder(game.Id)!;
        if(offer.Partnership is {} proof)
        {
            Assert.Equal(prior.AdmissionVote!.Evidence(prior,game,true).Id,proof.PriorReply);
            Assert.Contains(proof.Witness,prior.Outcome!.Attendees);
            Assert.NotEqual(proof.FirstDrive,proof.Renewal);
            Assert.Throws<InvalidOperationException>(() => sim.SubmitHomePrice(offer with {Partnership=null}));
        }
        var vote=sim.SubmitHomePrice(offer);
        Assert.True(vote.Mandate);
        if (renew) WithSave(path =>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Proof(JsonNode root)=>root["MatchdayPlans"]!.AsArray()
                .Single(x=>x!["AdmissionVote"]?["Partnership"]!=null)!["AdmissionVote"]!["Partnership"]!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=262,
                j=>Proof(j)["FirstDrive"]=Proof(j)["Renewal"]!.DeepClone(),
                j=>Proof(j)["Witness"]!["Value"]=Guid.Empty,
                j=>Proof(j)["PriorReply"]=Proof(j)["FirstDrive"]!.DeepClone(),
                j=>Proof(j)["Transfer"]=Proof(j)["PriorReply"]!.DeepClone()
            })
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(263,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(vote.Due);
        Assert.Equal(renew ? PricingAnswer.Granted : PricingAnswer.EvidenceRequired,
            w.PriceOrder(next.Id)!.AdmissionVote!.Reply);
        sim.SetPersonalMode(true);
        var price=sim.PersonalTripOffers(next.Id).Single().Cost;
        Assert.Equal(renew ? offer.Proposed : offer.Standard,price);
        sim.BookPersonalTrip(next.Id,PersonalTravel.HomeTicket);
        var old=CoastsLoad(w);
        Assert.Equal(price,Assert.Single(old.Career!.Trips).Cost);
        Console.WriteLine($"PRICE renewed={renew} on={next.Date} {offer.Standard}->{price}");
        CampaignSimulator.ForLivePilot(old).AdvanceTo(next.Date.AddYears(5));
        Assert.Equal(offer.Partnership,CoastsLoad(old).PriceOrder(next.Id)!.AdmissionVote!.Partnership);
    }
}
