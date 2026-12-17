using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly OrganizationId NorthLetter=HarbourLease.Assembly;

    [Fact]
    public void Postal_pair_crosses_the_closed_coast_without_spawning_a_fixture_or_voting_for_an_alliance()
    {
        var world=CivicPilot.Create(56,coast:CoastStart.Suspended);
        var group=world.SelectedOrganizationId!.Value;
        var outsider=world.Organizations.Keys.Single(x=>x!=group);
        var sim=CampaignSimulator.ForLivePilot(world);
        var before=world.Organizations[group];
        var sequence=world.IdentifierSequence;
        var offer=sim.EditionOffer(group,NorthLetter)!;
        Assert.NotNull(offer);
        Assert.Equal(1,offer.Home.SeparateOnly);
        Assert.Equal("Aida Karimova",offer.HomeName);
        Assert.Equal("Erik Vale",offer.GuestName);
        Assert.False(offer.SharedAllowed);
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(offer,PressCredit.Shared));
        Assert.DoesNotContain(NorthLetter,world.Organizations.Keys);
        Assert.Equal(sequence,world.IdentifierSequence);
        var first=sim.PublishTogether(offer,PressCredit.Separate);
        Assert.Empty(world.InternationalPrograms);
        Assert.Equal(before.Cash-35m,world.Organizations[group].Cash);
        Assert.Equal(485m,world.Organizations[NorthLetter].Cash);
        Assert.Null(sim.OrganizationRelationshipBetween(group,NorthLetter));
        Assert.Throws<InvalidOperationException>(()=>sim.PublishTogether(offer,PressCredit.Separate));
        Assert.Equal(2,world.CommunityEvents.Count);
        Assert.DoesNotContain(sim.VisibleHistory(outsider),h=>h.Id==first.Agreement);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(first.On);
        var printed=world.TwinEditions.Single();
        Assert.Equal(ReadingResult.Exchanged,printed.Result);
        Assert.Equal(2,sim.OrganizationRelationshipBetween(group,NorthLetter)!.Trust);
        Assert.Equal(4,world.Relationships.Single(x=>x.From==offer.Home.Editor && x.To==offer.Guest.Editor).Trust);
        Assert.False(PressLink.From(world.TwinEditions,first.On).Friends);
        Assert.Null(sim.EditionOffer(group,NorthLetter));
        sim.AdvanceTo(first.On.AddDays(28));
        var again=sim.EditionOffer(group,NorthLetter)!;
        Assert.NotNull(again);
        Assert.True(again.SharedAllowed);
        var second=sim.PublishTogether(again,PressCredit.Shared);
        Assert.Equal(printed.Receipt,second.Previous);
        Assert.Equal(before.Principles,world.Organizations[group].Principles);
        sim.AdvanceTo(second.On);
        Assert.Equal(2,sim.ViewIceberg(group,NorthLetter).BelowSurface.Count(e=>e.WordingKey=="letters-done"));
        Assert.DoesNotContain(sim.ViewIceberg(outsider,NorthLetter).BelowSurface,e=>e.Basis=="Letters");
        Assert.Equal(CoastAgreement.Frozen,sim.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).UnavailableReason);
        Assert.Equal(before.Principles,world.Organizations[group].Principles);
        Assert.True(PressLink.From(world.TwinEditions,second.On).Friends);
        Assert.Equal(6,sim.OrganizationRelationshipBetween(group,NorthLetter)!.Trust);
        Assert.DoesNotContain(world.Fixtures,f=>f.HomeClubId==HarbourLease.Northport || f.AwayClubId==HarbourLease.Northport);
        var restored=CoastsLoad(world);
        Assert.Equal(world.TwinEditions,restored.TwinEditions);
        Assert.Empty(restored.InternationalPrograms);
    }

    [Fact]
    public void Postal_pair_requires_current_funds_free_calendars_and_a_group_mandate()
    {
        var w=CivicPilot.Create(56,coast:CoastStart.Suspended);
        var g=w.SelectedOrganizationId!.Value;
        var game=CampaignSimulator.ForLivePilot(w);
        var offer=game.EditionOffer(g,NorthLetter)!;
        var count=w.IdentifierSequence;
        var owner=w.Organizations[g];
        w.Organizations[g]=owner with {Cash=offer.HomeCost-1m};
        Assert.False(game.EditionOffer(g,NorthLetter)!.CanPay);
        Assert.Throws<InvalidOperationException>(()=>game.PublishTogether(offer,PressCredit.Separate));
        Assert.Equal(count,w.IdentifierSequence);
        w.Organizations[g]=owner;
        game.BeginPersonalCareer(offer.Home.Editor);
        Assert.Empty(game.EditionPartners(g));
        Assert.Throws<InvalidOperationException>(()=>game.PublishTogether(offer,PressCredit.Separate));
        Assert.Empty(w.CommunityEvents);
        Assert.False(w.Organizations.ContainsKey(NorthLetter));
        game.SetPersonalMode(false);
        game.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,offer.On,null);
        Assert.Null(game.EditionOffer(g,NorthLetter));
        Assert.Throws<InvalidOperationException>(()=>game.PublishTogether(offer,PressCredit.Separate));
        Assert.Single(w.CommunityEvents);
        Assert.Empty(CoastsLoad(w).TwinEditions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Postal_pair_requires_both_editors_and_holds_only_the_missing_side_responsible(bool left)
    {
        var w=CivicPilot.Create(56,coast:CoastStart.Suspended);
        var g=w.SelectedOrganizationId!.Value;
        var game=CampaignSimulator.ForLivePilot(w);
        var first=game.PublishTogether(game.EditionOffer(g,NorthLetter)!,PressCredit.Separate);
        var missing=left ? first.Home : first.Guest;
        var present=left ? first.Guest : first.Home;
        w.Organizations[missing.Group].Members[missing.Editor]=MembershipStatus.InactiveMember;
        game.AdvanceTo(first.On);
        Assert.Equal(left ? ReadingResult.HomeMissed : ReadingResult.GuestMissed,w.TwinEditions.Single().Result);
        Assert.Equal(-3,game.OrganizationRelationshipBetween(present.Group,missing.Group)!.Reliability);
        Assert.Null(game.OrganizationRelationshipBetween(missing.Group,present.Group));
        Assert.DoesNotContain(w.Relationships,e=>e.From==present.Editor && e.To==missing.Editor);
        Assert.Equal(0,PressLink.From(w.TwinEditions,first.On).Exchanges);
        Assert.DoesNotContain(w.Fixtures,f=>f.AwayClubId==HarbourLease.Northport);
        Assert.Equal(w.TwinEditions,CoastsLoad(w).TwinEditions);
    }

    [Fact]
    public void Postal_pair_inherits_a_paid_promise_through_a_contested_election()
    {
        var world=CivicPilot.Create(2026,coast:CoastStart.Suspended);
        var group=world.SelectedOrganizationId!.Value;
        var game=CampaignSimulator.ForLivePilot(world);
        var reading=game.PublishTogether(game.EditionOffer(group,NorthLetter)!,PressCredit.Separate);
        var incumbent=world.Organizations[group].LeaderId!.Value;
        var challenger=reading.Home.Editor;
        CharacterId Person(string name)=>world.Characters.Values.Single(c=>c.Name==name).Id;
        var nikita=Person("Nikita Lebedev");
        var sofia=Person("Sofia Volkov");
        var dmitri=Person("Dmitri Fedorov");
        game.Execute(new NominateCandidateCommand(group,nikita));
        Assert.True(game.SeekRecommendation(group,nikita,challenger));
        game.Execute(new AdmitCandidateCommand(group,nikita));
        game.Execute(new NominateCandidateCommand(group,sofia));
        Assert.True(game.SeekRecommendation(group,sofia,incumbent));
        game.Execute(new NominateCandidateCommand(group,dmitri));
        Assert.False(game.SeekRecommendation(group,dmitri,challenger));
        game.Execute(new RaisePolicyQuestionCommand(group,GovernancePolicy.ClubFundedMaterials));
        game.Execute(new ConsultMembersCommand(group));
        game.Execute(new CallLeadershipReviewCommand(group));
        Assert.False(game.NegotiateLeadership(group,new LeadershipSettlementTerms(incumbent,null,null)));
        game.Execute(new AdmitCandidateCommand(group,sofia));
        game.Execute(new HoldLeadershipVoteCommand(group,[incumbent,challenger]));
        Assert.Equal(challenger,world.Organizations[group].LeaderId);
        world=CoastsLoad(world);
        Assert.Equal(reading,world.TwinEditions.Single());
        game=CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(reading.On.AddDays(28));
        Assert.Equal(ReadingResult.Exchanged,world.TwinEditions.Single().Result);
        var next=game.EditionOffer(group,NorthLetter)!;
        Assert.NotNull(next);
        Assert.Equal(world.TwinEditions.Single().Receipt,next.Previous);
        var again=game.PublishTogether(next,PressCredit.Separate);
        game.AdvanceTo(again.On);
        var after=CoastsLoad(world);
        Assert.Equal(challenger,after.Organizations[group].LeaderId);
        Assert.True(PressLink.From(after.TwinEditions,after.CurrentDate).Friends);
        Assert.Equal(reading.Agreement,after.TwinEditions.First().Agreement);
    }

    [Fact]
    public void Postal_pair_cannot_substitute_a_meeting_editor_vote_or_old_version()
    {
        var w=CivicPilot.Create(56,coast:CoastStart.Suspended);
        var g=w.SelectedOrganizationId!.Value;
        var game=CampaignSimulator.ForLivePilot(w);
        var first=game.PublishTogether(game.EditionOffer(g,NorthLetter)!,PressCredit.Separate);
        game.AdvanceTo(first.On);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(135,j["FormatVersion"]!.GetValue<int>());
                change(j,j["TwinEditions"]![0]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((j,_)=>j["FormatVersion"]=134);
            Reject((j,_)=>j["TwinEditions"]=null);
            Reject((_,q)=>q["Home"]!["Meeting"]=q["Guest"]!["Meeting"]!.DeepClone());
            Reject((_,q)=>q["Home"]!["Editor"]=q["Guest"]!["Editor"]!.DeepClone());
            Reject((j,q)=>
            {
                var item=j["CommunityEvents"]![0]!;
                var transaction=item["TransactionId"]!.GetValue<Guid>();
                item["Cost"]=1;
                j["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==transaction)!["Amount"]=-1;
            });
            Reject((_,q)=>q["Credit"]=1);
            Reject((_,q)=>q["Home"]!["SeparateOnly"]=0);
            Reject((_,q)=>q["Receipt"]=null);
            Reject((_,q)=>q["Result"]=2);
            Reject((_,q)=>q["Previous"]=q["Receipt"]!.DeepClone());
        });
    }

    [Fact]
    public void Postal_pair_at_existing_clubs_grows_quiet_then_resumes_after_five_seasons()
    {
        var w=CircuitStarts.CreateLinked(99,EditorialRegister.Group(105));
        var g=w.SelectedOrganizationId!.Value;
        var game=CampaignSimulator.ForLivePilot(w);
        var peer=game.EditionPartners(g).First(id=>game.EditionOffer(g,id)!=null);
        var offer=game.EditionOffer(g,peer)!;
        var other=w.Organizations[peer];
        w.Organizations[peer]=other with {Cash=offer.GuestCost-1m};
        Assert.Null(game.EditionOffer(g,peer));
        Assert.Throws<InvalidOperationException>(()=>game.PublishTogether(offer,PressCredit.Separate));
        Assert.Empty(w.TwinEditions);
        w.Organizations[peer]=other;
        var first=game.PublishTogether(offer,PressCredit.Separate);
        game.AdvanceTo(first.On.AddDays(28));
        var last=game.PublishTogether(game.EditionOffer(g,peer)!,PressCredit.Separate);
        game.AdvanceTo(last.On.AddDays(180));
        Assert.Equal(PressRhythm.Irregular,PressLink.From(w.TwinEditions,w.CurrentDate).Rhythm);
        game.AdvanceTo(last.On.AddYears(5));
        w=CoastsLoad(w);
        game=CampaignSimulator.ForLivePilot(w);
        var link=PressLink.From(w.EditionsOf(g,peer),w.CurrentDate);
        Assert.True(link.Friends);
        Assert.Equal(PressRhythm.Dormant,link.Rhythm);
        Assert.Equal(7,link.Lead);
        for(int i=0;i<30 && game.EditionOffer(g,peer)==null;i++) game.AdvanceTo(w.CurrentDate.AddDays(7));
        var next=game.EditionOffer(g,peer);
        Assert.NotNull(next);
        var restored=game.PublishTogether(next,PressCredit.Separate);
        game.AdvanceTo(restored.On);
        var chain=CoastsLoad(w).EditionsOf(g,peer).ToList();
        Assert.Equal(3,PressLink.From(chain,w.CurrentDate).Exchanges);
        Assert.Equal(PressRhythm.InTouch,PressLink.From(chain,w.CurrentDate).Rhythm);
        Assert.Equal(chain[1].Receipt,chain[2].Previous);
    }
}
