using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,false)]
    public void PortLoyalty_previous_home_ticket_and_membership_survive_a_choice_and_a_new_away_ticket(bool move,bool ink)
    {
        var (world,sim,file)=NorthportStart();
        var actor=world.Characters.Values.Single(c=>c.Name=="Erik Vale").Id;
        sim.BeginPersonalCareer(actor);
        Assert.False(sim.CanRememberPort());
        sim.BookPersonalTrip(file.Fixture,PersonalTravel.HomeTicket);
        sim.AdvanceTo(file.Hearing());
        var first=Assert.Single(world.PassportStamps,s=>s.CharacterId==actor);
        Assert.Equal(file.Club,first.HostClubId);
        Assert.Equal(MatchdayVenue.Home,first.Venue);
        sim.SetPersonalMode(false);
        var a=sim.SponsorHarbour(file.Visitor,ink ? HarbourBid.Printers : HarbourBid.Dockers);
        var b=sim.SponsorHarbour(file.Visitor,ink ? HarbourBid.Dockers : HarbourBid.Printers);
        var program=sim.ArrangeInternationalProgram(file.Visitor,InternationalProgramKind.HostExchange,a.Group);
        var match=world.Fixtures.Single(f=>f.Id==program.FixtureId);
        Assert.False(sim.CanRememberPort());
        sim.SetPersonalMode(true);
        var free=sim.PersonalFreeHours(world.CurrentDate);
        var memory=sim.RememberPort();
        Assert.Equal(free-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.False(sim.CanChangePort(a));
        Assert.Throws<InvalidOperationException>(()=>sim.RememberPort());
        var saved=CivicSave(world);
        var play=new CampaignSimulator(saved);
        play.AdvanceTo(file.Hearing().AddDays(1));
        Assert.False(play.CanChangePort(a));
        Assert.Empty(play.PersonalTripOffers(match.Id));
        Assert.Equal(file.Club,saved.PrimaryClub(actor));
        Assert.Contains(play.PersonalHistory(actor),h=>h.Id==memory.Memory);
        Assert.False(play.IsHistoryVisibleTo(saved.History.Single(h=>h.Id==memory.Memory),file.Visitor));
        var pay=saved.PersonalBalance(actor);
        if (move)
        {
            play.DoCareerChoice(CareerCommitmentKind.Resign,file.Host);
            var remaining=play.PersonalFreeHours(saved.CurrentDate);
            Assert.False(play.CanChangePort(a with {Club=file.Club}));
            var chosen=play.ChangePort(a);
            var journal=play.BiographyOf(actor);
            Assert.Equal(file.Club,journal[saved.Career!.Commitments.Last(c=>c.Kind==CareerCommitmentKind.Resign).RecordId].Club);
            Assert.Equal(a.Club,journal[saved.Career.Port!.Change!.Record].Club);
            Assert.Equal(remaining-1,play.PersonalFreeHours(saved.CurrentDate));
            Assert.Equal(pay,saved.PersonalBalance(actor));
            Assert.Throws<InvalidOperationException>(()=>play.ChangePort(b));
            Assert.Equal(a.Club,saved.PrimaryClub(actor));
            Assert.All(play.ProgrammeMarket().Listings,copy=>Assert.Equal(a.Club,copy.Club));
            Assert.DoesNotContain(play.ProgrammeMarket().Listings,copy=>copy.Fixture==file.Fixture);
            Assert.All(play.ProgrammeMarket().Readers,reader=>Assert.Equal(a.Club,reader.ClubAffinity));
            Assert.Equal(file.Club,saved.Characters[actor].ClubAffinity);
            Assert.Equal(MembershipStatus.FormerMember,saved.Organizations[file.Host].Members[actor]);
            Assert.False(saved.Organizations[a.Group].Members.ContainsKey(actor));
            Assert.Equal(a.Group,Assert.Single(play.CareerOrganizations()).Id);
            Assert.DoesNotContain(play.PersonalProgressionChoices(a.Group),c=>c.Kind==CareerCommitmentKind.Apply && c.UnavailableReason!=null);
            play.BookPersonalTrip(match.Id,PersonalTravel.AwayExpress);
            Assert.Equal(pay-75m,saved.PersonalBalance(actor));
            Assert.Equal(chosen,CivicSave(saved).Career!.Port!.Change);
            play.AdvanceTo(saved.CurrentDate.AddDays(1));
            play.DoCareerChoice(CareerCommitmentKind.Apply,a.Group);
            Assert.Equal(MembershipStatus.Candidate,saved.Organizations[a.Group].Members[actor]);
            Assert.False(saved.Organizations[b.Group].Members.ContainsKey(actor));
        }
        else
        {
            Assert.True(WorldState.IsCurrentMember(saved.Organizations[file.Host].Members[actor]));
            Assert.Throws<InvalidOperationException>(()=>play.BookPersonalTrip(match.Id,PersonalTravel.AwayExpress));
            Assert.Equal(pay,saved.PersonalBalance(actor));
        }
        var active=CivicSave(saved);
        var run=new CampaignSimulator(active);
        run.AdvanceTo(match.Date.AddDays(5));
        var end=CivicSave(active);
        var stamps=end.PassportStamps.Where(s=>s.CharacterId==actor).ToList();
        Assert.Equal(move ? 2 : 1,stamps.Count);
        Assert.Equal(first,stamps[0]);
        Assert.Equal(memory.Memory,end.Career!.Port!.Memory);
        Assert.Equal(move ? a.Club : file.Club,end.PrimaryClub(actor));
        Assert.All(end.History.Where(h=>PortLoyalty.Private(h.Type)),h=>Assert.Empty(h.RestrictedTo!));
        Console.WriteLine($"PORT_LOYALTY actor=Erik switched={move} press={ink} stamps={stamps.Count} old={end.Organizations[file.Host].Members[actor]} next={end.Organizations[a.Group].Members.GetValueOrDefault(actor,MembershipStatus.FormerMember)}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void PortLoyalty_an_old_stamp_cannot_buy_a_role_at_the_new_end(int meetings)
    {
        var (world,play,file)=NorthportStart();
        var fan=world.Characters.Values.Single(c=>c.Name=="Erik Vale").Id;
        play.BeginPersonalCareer(fan);
        play.BookPersonalTrip(file.Fixture,PersonalTravel.HomeTicket);
        play.AdvanceTo(file.Hearing());
        var story=play.RememberPort();
        play.SetPersonalMode(false);
        var club=play.SponsorHarbour(file.Visitor,HarbourBid.Dockers);
        play.SetPersonalMode(true);
        play.AdvanceTo(story.Gathering.AddDays(1));
        play.DoCareerChoice(CareerCommitmentKind.Resign,file.Host);
        play.ChangePort(club);
        play.DoCareerChoice(CareerCommitmentKind.Apply,club.Group);
        for(int i=0;i<meetings;i++)
        {
            play.AdvanceTo(world.CurrentDate.AddDays(1));
            play.DoCareerChoice(CareerCommitmentKind.MeetSupporter,club.Group,HarbourBid.Dockers.First);
        }
        if (meetings>0) play.DoCareerChoice(CareerCommitmentKind.SeekSponsor,club.Group,HarbourBid.Dockers.First);
        play.AdvanceTo(story.Gathering.AddDays(10));
        var review=Assert.Single(world.MembershipCandidacies,c=>c.OrganizationId==club.Group);
        Assert.Equal(meetings==1 ? 1 : 0,review.Refusals.Count);
        Assert.Equal(meetings==2,review.Recommendation!=null);
        if (meetings<2)
        {
            Assert.Equal(MembershipStatus.FormerMember,CivicSave(world).Organizations[club.Group].Members[fan]);
            Assert.Equal(club.Club,world.PrimaryClub(fan));
            return;
        }
        Assert.Equal(MembershipStatus.RegularMember,world.Organizations[club.Group].Members[fan]);
        play.DoCareerChoice(CareerCommitmentKind.HelpGroup,club.Group);
        Assert.Throws<InvalidOperationException>(()=>play.DoCareerChoice(CareerCommitmentKind.Promote,club.Group));
        play.SetPersonalMode(false);
        var game=play.ArrangeInternationalProgram(file.Visitor,InternationalProgramKind.HostExchange,club.Group);
        play.SetPersonalMode(true);
        play.BookPersonalTrip(game.FixtureId,PersonalTravel.AwayExpress);
        play.AdvanceTo(world.Fixtures.Single(f=>f.Id==game.FixtureId).Date.AddDays(1));
        play.DoCareerChoice(CareerCommitmentKind.Promote,club.Group);
        Assert.Equal(MembershipStatus.ActiveMember,CivicSave(world).Organizations[club.Group].Members[fan]);
    }

    [Fact]
    public void PortLoyalty_denies_wrong_owner_earlier_date_fake_filing_and_publication_of_private_records()
    {
        var world=PortClosure();
        var play=new CampaignSimulator(world);
        var file=world.NorthportLease!;
        var fan=world.Characters.Values.Single(c=>c.Name=="Erik Vale").Id;
        var a=play.SponsorHarbour(file.Visitor,HarbourBid.Printers);
        var b=play.SponsorHarbour(file.Visitor,HarbourBid.Dockers);
        play.BeginPersonalCareer(fan);
        var meeting=play.RememberPort();
        play.AdvanceTo(world.CurrentDate.AddDays(1));
        play.DoCareerChoice(CareerCommitmentKind.Resign,file.Host);
        var chosen=play.ChangePort(a);
        Assert.Empty(play.PersonalHistory(HarbourBid.Printers.First));
        Assert.False(play.IsHistoryVisibleTo(world.History.Single(e=>e.Id==chosen.Record),a.Group));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var contents=File.ReadAllText(path);
            foreach(var field in new[]{"Lost","Format","Memory","Hearing","Original","Early","Filing","Alias","Source","Public","Day","Unpaid","Member"})
            {
                var j=JsonNode.Parse(contents)!;
                Assert.Equal(113,j["FormatVersion"]!.GetValue<int>());
                var career=j["PersonalCareer"]!;
                var port=career["Port"]!;
                var change=port["Change"]!;
                var report=j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<string>()==chosen.Record.Value.ToString())!;
                switch(field)
                {
                    case "Lost":career["Port"]=null;break;
                    case "Format":j["FormatVersion"]=112;break;
                    case "Memory":port["Memory"]!["Value"]=chosen.Record.Value;break;
                    case "Hearing":port["Ruling"]!["Value"]=file.Opening.Value;break;
                    case "Original":port["Original"]!["Value"]=b.Club.Value;break;
                    case "Early":port["Gathering"]="2026-07-01";break;
                    case "Filing":change["Filing"]!["Value"]=b.Record.Value;break;
                    case "Alias":change["Next"]!["Value"]=b.Club.Value;break;
                    case "Source":change["Record"]!["Value"]=meeting.Memory.Value;break;
                    case "Public":report["RestrictedTo"]=null;break;
                    case "Day":change["Day"]=meeting.Gathering.ToString("yyyy-MM-dd");break;
                    case "Unpaid":change["Next"]!["Value"]=file.Club.Value;break;
                    default:
                        j["Organizations"]!.AsArray().Single(o=>o!["Id"]!.GetValue<string>()==file.Host.Value.ToString())!["Members"]![fan.Value.ToString()]=(int)MembershipStatus.RegularMember;
                        break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
