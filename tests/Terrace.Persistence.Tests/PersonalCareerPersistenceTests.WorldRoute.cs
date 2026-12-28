using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void WorldRoute_national_ticket_and_two_grounds_across_five_seasons(int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var first = sim.UpcomingMatchdays(owner).First();
        var programme = sim.ArrangeInternationalProgram(owner,InternationalProgramKind.NationalMatch);
        var friendly = world.Fixtures.Single(f=>f.Id==programme.FixtureId);
        sim.ConfirmMatchdayPlan(owner,friendly.Id,MatchdayPlanCatalog.NationalStand);
        var stripe = new DesignElement(DesignElementKind.Cards,0,0,1,12,DesignColour.Red,DesignMaterial.Card)
        {
            SecondaryColour = DesignColour.White, LayerId = Guid.Parse("93010000-0000-0000-0000-000000000001")
        };
        var design = sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,[stripe]);
        var layout = StandDesignCatalog.LayoutIdFor(design.Id,1);
        sim.ConfirmChoreography(owner,first.Id,layout);
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Mikhail);
        var choice = sim.FollowNational(sim.NationalOption(friendly.AwayClubId)!);
        sim.BookPersonalTrip(friendly.Id,PersonalTravel.HomeTicket);
        sim.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
        var start = WorldCheckpoint(world,first.Date);
        var later = CampaignSimulator.ForLivePilot(start);
        later.SetPersonalMode(false);
        var transfer = later.FileEnd(later.ReviewEnd(owner,HeritageGoal.PreserveGate,true)!);
        var next = start.Fixtures.First(f => GroundTransfer.Home(f) && f.Date>transfer.LastMatch);
        later.ConfirmMatchdayPlan(owner,transfer.Farewell,MatchdayPlanCatalog.HomeBanner);
        later.ConfirmChoreography(owner,transfer.Farewell,layout);
        later.ConfirmMatchdayPlan(owner,next.Id,MatchdayPlanCatalog.HomeBanner);
        later.SetPersonalMode(true);
        later.BookPersonalTrip(next.Id,PersonalTravel.HomeTicket);
        var final = WorldCheckpoint(start,transfer.ClosedOn());
        var atOpening = CampaignSimulator.ForLivePilot(final);
        var club = final.Clubs[GroundTransfer.Club];
        Assert.Equal(GroundTransfer.Bank, final.HomeGroundOn(club,transfer.LastMatch));
        Assert.Equal(GroundTransfer.Wharf.Id, final.HomeGroundOn(club,transfer.ClosedOn()));
        Assert.Equal(GroundTransfer.Wharf,atOpening.ClubRegisterFor(club.Id)!.Home);
        Assert.Equal(GroundTransfer.Wharf,atOpening.CityProgramme(GroundTransfer.City).Single(t=>t.Club.Id==club.Id).Ground);
        Assert.Equal(GroundTransfer.Bank,club.HomeVenueId);
        if(seed==99)
        {
            var copy = CivicSave(final);
            CampaignSimulator.ForLivePilot(copy).SetPersonalMode(false);
            SavePriorities(copy,"club-move");
        }
        var atWharf = WorldCheckpoint(final,next.Date);
        var venues = new[] { friendly.Id, first.Id, next.Id };
        var papers = venues.Select(id=>atWharf.PassportStamps.Single(p=>p.FixtureId==id && p.CharacterId==Mikhail)).ToArray();
        Assert.Equal(new[] {"Common Field","North Bank Ground","Wharf Park"},papers.Select(p=>p.Ground));
        var original = atWharf.Fixtures.Where(m=>venues.Contains(m.Id)).ToList();
        var last = atWharf;
        for (int year=2026; year<=2030; year++)
        {
            last = WorldCheckpoint(last,new DateOnly(year,12,30));
            Assert.Equal(choice,last.Career!.National);
            Assert.Equal(original,last.Fixtures.Where(m=>venues.Contains(m.Id)));
            Assert.Equal(GroundTransfer.Bank,last.GroundIdOf(last.Fixtures.Single(m=>m.Id==transfer.Farewell)));
            Assert.All(last.Fixtures.Where(f=>GroundTransfer.Home(f) && f.Date>transfer.LastMatch),
                f=>Assert.Equal(GroundTransfer.Wharf.Id,last.GroundIdOf(f)));
            foreach (var stamp in papers) Assert.Contains(stamp,last.PassportStamps);
        }
        Assert.Equal(HeritageDecision.Protected,last.OldEnd!.Settlement!.Review.Decision);
        SavePriorities(last,"wharf-"+seed);
        Console.WriteLine($"ROUTE transfer={seed} fixtures={last.Fixtures.Count} stamps={last.PassportStamps.Count} old={first.Date:yyyy-MM-dd} new={next.Date:yyyy-MM-dd}");
    }

    private static WorldState WorldCheckpoint(WorldState w,DateOnly date)
    {
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(date);
        var copy = CivicSave(w);
        Assert.Equal(date,copy.CurrentDate);
        Assert.Equal(w.Fixtures,copy.Fixtures);
        Assert.Equal(w.PassportStamps,copy.PassportStamps);
        Assert.Equal(w.Transactions,copy.Transactions);
        var matches = copy.Fixtures.ToDictionary(m => m.Id);
        var occupied = new HashSet<(ClubId, DateOnly)>();
        foreach (var m in matches.Values)
        {
            Assert.NotEqual(m.HomeClubId,m.AwayClubId);
            Assert.Equal(m.Date <= date,m.Result.HasValue);
            Assert.True(occupied.Add((m.HomeClubId,m.Date)));
            Assert.True(occupied.Add((m.AwayClubId,m.Date)));
            Assert.Contains(m.HomeClubId,copy.Clubs.Keys);
            Assert.Contains(m.AwayClubId,copy.Clubs.Keys);
            var ground = copy.GroundIdOf(m);
            Assert.NotNull(ground);
            Assert.Equal(w.GroundIdOf(m),ground);
            var city = copy.Venues[ground.Value].CityId;
            Assert.Contains(copy.Cities[city].CountryId,copy.Countries.Keys);
        }
        foreach (var s in copy.Seasons)
        {
            Assert.Equal(s.FixtureIds.Count,s.FixtureIds.Distinct().Count());
            foreach (var id in s.FixtureIds)
            {
                var m = matches[id];
                Assert.Contains(m.HomeClubId,s.Participants);
                Assert.Contains(m.AwayClubId,s.Participants);
                if (s.IsComplete) Assert.NotNull(m.Result);
            }
        }
        var history = copy.History.Select(e => e.Id).ToHashSet();
        foreach (var s in copy.PassportStamps)
        {
            var match = matches[s.FixtureId];
            Assert.Equal(match.Date,s.Date);
            Assert.NotNull(match.Result);
            Assert.Equal(copy.Venues[copy.GroundIdOf(match)!.Value].Name,s.Ground);
            Assert.Contains(s.CharacterId,copy.Characters.Keys);
            Assert.Contains(s.HistoryId,history);
        }
        return copy;
    }

    [Theory]
    [InlineData(99,9001)]
    [InlineData(2026,9002)]
    public void WorldRoute_reassembled_leagues_send_a_third_country_follower_to_the_national_match(int seed,int number)
    {
        var project = SandboxFactory.Example().Upgrade();
        var other = number==9001 ? 9002 : 9001;
        var a = SupporterSandbox.Read(project.SingleLeague(number,1).Export());
        var b = SupporterSandbox.Read(project.SingleLeague(other,2).Export());
        var combined = a.WithLeague(b);
        var world = SandboxFactory.Create(SupporterSandbox.Read(combined.Export()),seed);
        var local = world.SelectedOrganizationId!.Value;
        var visitor = world.Organizations[local].LeaderId!.Value;
        var club = world.PrimaryClub(visitor);
        var alternative = new OrganizationId(b.Countries[0].Key("group",2));
        var domestic = world.Organizations.Values.Single(o=>o.Members.ContainsKey(Mikhail)).Id;
        world.SelectOrganization(domestic);
        var sim = CampaignSimulator.ForLivePilot(world);
        var programme = sim.ArrangeInternationalProgram(domestic,InternationalProgramKind.NationalMatch);
        var match = world.Fixtures.Single(f=>f.Id==programme.FixtureId);
        sim.ConfirmMatchdayPlan(domestic,match.Id,MatchdayPlanCatalog.NationalStand);
        world.SelectOrganization(local);
        sim.BeginPersonalCareer(visitor);
        Assert.Empty(sim.PersonalTripOffers(match.Id));
        var choice = sim.FollowNational(sim.NationalOption(match.AwayClubId)!);
        sim.BookPersonalTrip(match.Id,PersonalTravel.AwayExpress);
        var paid = CivicSave(world);
        var entered = WorldCheckpoint(paid,match.Date);
        Assert.Equal(choice,entered.Career!.National);
        Assert.Equal(PersonalTripResult.Attended,Assert.Single(entered.Career.Trips).Result);
        var stamp = Assert.Single(entered.PassportStamps,s=>s.CharacterId==visitor && s.FixtureId==match.Id);
        Assert.Equal(MatchdayVenue.Away,stamp.Venue);
        Assert.Equal("Common Field",stamp.Ground);
        var played = entered.Fixtures.Single(m=>m.Id==match.Id);
        CampaignSimulator.ForLivePilot(entered).SetPersonalMode(false);
        var current = entered;
        for (int year=2026; year<=2030; year++)
        {
            var owner = year%2==0 ? alternative : local;
            current.SelectOrganization(owner);
            current = WorldCheckpoint(current,new DateOnly(year,12,30));
            Assert.Equal(owner,current.SelectedOrganizationId);
            Assert.Equal(combined.Export(),current.Sandbox!.Export());
            Assert.Equal(played,current.Fixtures.Single(f=>f.Id==match.Id));
            Assert.Equal(choice,current.Career!.National);
            Assert.Equal(club,current.PrimaryClub(visitor));
            Assert.Contains(stamp,current.PassportStamps);
            foreach (var country in combined.Countries)
            {
                var seasons = current.Seasons.Where(s=>s.CompetitionId.Value==country.Key("competition")).ToList();
                Assert.Equal(year-2025,seasons.Count(s=>s.IsComplete));
                Assert.All(seasons,s=>Assert.Equal(12,s.FixtureIds.Count));
            }
        }
        CampaignSimulator.ForLivePilot(current).SetPersonalMode(true);
        var back = CivicSave(current);
        Assert.Equal(visitor,back.Career!.CharacterId);
        Assert.True(back.Career.IsPersonalMode);
        SavePriorities(back,"league-"+number);
        Console.WriteLine($"ROUTE imported={number} seed={seed} fixtures={back.Fixtures.Count} stamps={back.PassportStamps.Count} paid={back.Career.Trips[0].Cost}");
    }
}
