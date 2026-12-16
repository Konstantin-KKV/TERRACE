using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState PortClosure(int seed=99)
    {
        var (world,sim,file)=NorthportStart(seed);
        world.SelectOrganization(file.Host);
        sim.ScheduleCommunityEvent(file.Host,CommunityEventKind.Culture,CommunityEventScale.Local,
            world.CurrentDate.AddDays(4),null);
        world.SelectOrganization(file.Visitor);
        sim.AdvanceTo(file.Hearing());
        Assert.NotEmpty(sim.CollectiblesOf(file.Host));
        Assert.True(world.ClubDissolved(file.Club,world.CurrentDate));
        return CivicSave(world);
    }

    [Theory]
    [InlineData(true,99)]
    [InlineData(false,2026)]
    public void PortClubs_share_a_predecessor_but_no_members_money_matches_or_museum_objects(bool dockers,int seed)
    {
        var world=PortClosure(seed);
        var file=world.NorthportLease!;
        var sponsor=file.Visitor;
        var sim=new CampaignSimulator(world);
        var first=dockers ? HarbourBid.Dockers : HarbourBid.Printers;
        var last=dockers ? HarbourBid.Printers : HarbourBid.Dockers;
        var old=world.Organizations[file.Host];
        var oldFixture=world.Fixtures.Single(f=>f.Id==file.Fixture);
        var oldProperty=sim.CollectiblesOf(file.Host);
        var oldRelations=world.OrganizationRelationships.ToArray();
        var funds=world.Organizations[sponsor].Cash;
        var a=sim.SponsorHarbour(sponsor,first);
        var half=CivicSave(world);
        var play=new CampaignSimulator(half);
        Assert.False(play.CanSponsorHarbour(sponsor,first));
        Assert.True(play.CanSponsorHarbour(sponsor,last));
        Assert.Throws<InvalidOperationException>(()=>play.SponsorHarbour(sponsor,first));
        var b=play.SponsorHarbour(sponsor,last);
        Assert.Equal(funds-100m,half.Organizations[sponsor].Cash);
        Assert.Equal(old.Cash,half.Organizations[file.Host].Cash);
        Assert.Equal(old.Members,half.Organizations[file.Host].Members);
        Assert.Equal(oldRelations,half.OrganizationRelationships);
        Assert.Equal(oldProperty,play.CollectiblesOf(file.Host));
        Assert.Equal(world.Fixtures,half.Fixtures);
        foreach (var bid in HarbourBid.Bids())
        {
            var people=half.Organizations[bid.Group];
            Assert.Equal(0m,people.Cash);
            Assert.Equal(bid.Rules,people.Governance);
            Assert.Equal(bid.Club,people.ClubId);
            Assert.Equal(2,people.Members.Count);
            Assert.Empty(old.Members.Keys.Intersect(people.Members.Keys));
            Assert.Empty(play.CollectiblesOf(bid.Group));
            Assert.Equal(PilotWorldGeography.Norhaven,half.CountryOf(bid.Club)!.Id);
            Assert.Equal(bid.Venue,half.Clubs[bid.Club].HomeVenueId);
            Assert.Contains(play.CareerChoices(),c=>c.Id==bid.Second);
        }
        Assert.NotEqual(a.Group,b.Group);
        Assert.NotEqual(a.Club,b.Club);
        Assert.NotEqual(a.Venue,b.Venue);
        Assert.Empty(half.Organizations[a.Group].Members.Keys.Intersect(half.Organizations[b.Group].Members.Keys));
        Assert.Equal(PortRegistration.Registered,play.PublishedNewsItem(sponsor,b.Record)!.Type);
        var game=play.ArrangeInternationalProgram(sponsor,InternationalProgramKind.HostExchange,a.Group);
        Assert.Equal(a.Club,half.Fixtures.Single(f=>f.Id==game.FixtureId).AwayClubId);
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInternationalProgram(sponsor,InternationalProgramKind.HostExchange,b.Group));
        play.ConfirmMatchdayPlan(sponsor,game.FixtureId,MatchdayPlanCatalog.HomeBanner);
        play.AdvanceTo(new DateOnly(2027,1,1));
        var next=CivicSave(half);
        var run=new CampaignSimulator(next);
        Assert.NotEmpty(next.InternationalPrograms.Single(p=>p.Id==game.Id).Outcome!.Participants);
        var away=run.ArrangeInternationalProgram(sponsor,InternationalProgramKind.VisitAbroad,b.Group);
        var match=next.Fixtures.Single(f=>f.Id==away.FixtureId);
        Assert.Equal(b.Venue,match.VenueId);
        Assert.Equal(b.Club,match.HomeClubId);
        Assert.Equal(2,run.InternationalVisitBookingDays(match.Id,sponsor));
        run.ConfirmMatchdayPlan(sponsor,match.Id,MatchdayPlanCatalog.InternationalRail);
        run.AdvanceTo(match.Date);
        var end=CivicSave(next);
        Assert.Equal(new[]{a,b},end.PortRegistrations);
        Assert.Equal(oldFixture,Assert.Single(end.Fixtures,f=>f.HomeClubId==file.Club || f.AwayClubId==file.Club));
        Assert.NotEmpty(end.InternationalPrograms.Single(p=>p.Id==away.Id).Outcome!.Participants);
        Assert.Equal(oldProperty,end.Collectibles.Where(i=>i.OwnerId==old.Id));
        Assert.Equal(oldProperty.Count,end.Collectibles.Count);
        Assert.Equal(file,end.NorthportLease);
        Console.WriteLine($"SUCCESSION {seed} first={first.ClubName} next={last.ClubName} registration=100 museum={oldProperty.Count} fixtures=3");
    }

    [Fact]
    public void PortClubs_refuse_premature_rescued_foreign_forged_and_unfunded_filings()
    {
        var (world,sim,file)=NorthportStart(party:3);
        var bid=HarbourBid.Printers;
        Assert.False(sim.CanSponsorHarbour(file.Visitor,bid));
        sim.AdvanceTo(file.Hearing());
        Assert.False(sim.CanSponsorHarbour(file.Visitor,bid));
        var closed=PortClosure();
        var play=new CampaignSimulator(closed);
        var id=file.Visitor;
        Assert.False(play.CanSponsorHarbour(file.Host,bid));
        Assert.False(play.CanSponsorHarbour(id,bid with {Fee=-500}));
        var original=closed.Organizations[id];
        var serial=closed.IdentifierSequence;
        closed.Organizations[id]=original with {Cash=39};
        Assert.Throws<InvalidOperationException>(()=>play.SponsorHarbour(id,bid));
        Assert.Equal(serial,closed.IdentifierSequence);
        closed.Organizations[id]=original with {Cash=40};
        play.BeginPersonalCareer(closed.Organizations[file.Host].LeaderId!.Value);
        Assert.False(play.CanSponsorHarbour(id,bid));
        play.SetPersonalMode(false);
        play.SponsorHarbour(id,bid);
        Assert.Equal(0m,CivicSave(closed).Organizations[id].Cash);
    }

    [Fact]
    public void PortClubs_inherit_permit_processing_and_border_policy_but_no_club_licence()
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Application);
        var play=CampaignSimulator.ForLivePilot(world);
        var sponsor=world.SelectedOrganizationId!.Value;
        play.ArrangeInternationalProgram(sponsor,InternationalProgramKind.VisitAbroad);
        var file=play.FollowNorthport(play.NorthportReview(sponsor)!);
        play.AdvanceTo(file.Hearing());
        var bid=play.SponsorHarbour(sponsor,HarbourBid.Dockers);
        var expected=world.CoastOn(world.CurrentDate)!;
        var offer=play.PreviewInternationalProgram(sponsor,InternationalProgramKind.HostExchange,bid.Group);
        Assert.Equal(40m+expected.Fee(offer.Kind),offer.Cost);
        Assert.Equal(8+expected.Processing(offer.Kind),offer.BookingLeadDays);
        var program=play.ArrangeInternationalProgram(sponsor,offer.Kind,bid.Group);
        var saved=CoastsLoad(world);
        Assert.Contains(expected.Record.Value,saved.History.Single(h=>h.Id==program.AgreementHistoryId).RelatedEntityIds);
        var next=CampaignSimulator.ForLivePilot(saved);
        next.AdvanceTo(new DateOnly(2026,10,9));
        Assert.NotNull(next.PreviewInternationalProgram(sponsor,InternationalProgramKind.VisitAbroad,bid.Group).UnavailableReason);
        Assert.Equal(bid,Assert.Single(CoastsLoad(saved).PortRegistrations));
    }

    [Fact]
    public void PortClubs_refuse_reassigned_property_a_false_predecessor_and_duplicate_registrations()
    {
        var world=PortClosure();
        var sim=new CampaignSimulator(world);
        var visitor=world.NorthportLease!.Visitor;
        var a=sim.SponsorHarbour(visitor,HarbourBid.Printers);
        var b=sim.SponsorHarbour(visitor,HarbourBid.Dockers);
        var home=sim.ArrangeInternationalProgram(visitor,InternationalProgramKind.HostExchange,b.Group);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var contents=File.ReadAllText(path);
            foreach (var field in new[]{"Lost","Duplicate","Format","Ground","Club","Group","Authority","Ruling","Filed",
                         "Alias","Payer","Fee","Old","Object","Clone","Future","Evidence"})
            {
                var j=JsonNode.Parse(contents)!;
                Assert.Equal(112,j["FormatVersion"]!.GetValue<int>());
                var rows=j["PortRegistrations"]!.AsArray();
                var row=rows[0]!;
                var items=j["Collectibles"]!.AsArray();
                var fixtures=j["Fixtures"]!.AsArray();
                switch(field)
                {
                    case "Lost":j["PortRegistrations"]=null;break;
                    case "Duplicate":rows[1]=row.DeepClone();break;
                    case "Format":j["FormatVersion"]=111;break;
                    case "Ground":row["Venue"]!["Value"]=b.Venue.Value;break;
                    case "Club":row["Club"]!["Value"]=b.Club.Value;break;
                    case "Group":row["Group"]!["Value"]=b.Group.Value;break;
                    case "Authority":row["Association"]!["Value"]=PilotWorldGeography.DomesticCountry.Value;break;
                    case "Ruling":row["Ruling"]!["Value"]=b.Record.Value;break;
                    case "Filed":row["Filed"]="2026-07-01";break;
                    case "Alias":row["Predecessor"]!["Value"]=b.Club.Value;break;
                    case "Payer":row["Sponsor"]!["Value"]=HarbourLease.Assembly.Value;break;
                    case "Fee":j["Transactions"]!.AsArray().First(t=>t!["Category"]!.GetValue<string>()==PortRegistration.Purpose)!["Amount"]=-1;break;
                    case "Old":fixtures.Single(f=>f!["Id"]!.GetValue<string>()==world.NorthportLease.Fixture.Value.ToString())!["HomeClubId"]=a.Club.Value;break;
                    case "Object":items[0]!["OwnerId"]=a.Group.Value;break;
                    case "Clone":
                        var copy=items[0]!.DeepClone();copy["OwnerId"]=b.Group.Value;items.Add(copy);break;
                    case "Future":fixtures.Single(f=>f!["Id"]!.GetValue<string>()==home.FixtureId.Value.ToString())!["AwayClubId"]=a.Club.Value;break;
                    default:row["Record"]!["Value"]=a.Ruling.Value;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
