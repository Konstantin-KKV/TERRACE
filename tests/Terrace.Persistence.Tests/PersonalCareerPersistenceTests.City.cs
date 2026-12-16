using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void City_sessions_are_real_meetings_with_one_fee_and_a_distinct_week_of_print_practice()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var start = world.CurrentDate;
        var cash = world.PersonalBalance(Nikita);
        var hours = sim.PersonalFreeHours(start);
        var calendar = sim.CityCalendar(owner,14);
        Assert.Equal(6,calendar.Count);
        Assert.Equal(CityBlock.MembersOnly,calendar[2].Block);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(calendar[1]));
        Assert.Null(world.Career!.CityVisits);
        var visit = sim.AttendCitySession(calendar[0]);
        Assert.Equal(cash-3,world.PersonalBalance(Nikita));
        Assert.Equal(hours-2,sim.PersonalFreeHours(start));
        Assert.Equal(1,sim.CareerPractice().WorkshopWeeks);
        Assert.Equal(visit.Host,Assert.Single(world.Career.Commitments).Counterpart);
        Assert.Contains(world.Relationships,r => r.From == Nikita && r.To == visit.Host && r.IsKnown);
        Assert.Equal(CityBlock.AlreadyVisited,sim.CityCalendar(owner)[0].Block);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(calendar[0]));
        Assert.Equal(cash-3,world.PersonalBalance(Nikita));
        Assert.Null(sim.PublishedNewsItem(owner,visit.Receipt));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var resumed = new CampaignSimulator(active);
            Assert.Equal(visit.Payment,Assert.Single(active.Career!.CityVisits!).Payment);
            resumed.AdvanceTo(start.AddDays(3));
            var sport = resumed.AttendCitySession(resumed.CityCalendar(owner).First());
            Assert.Equal(CityActivity.Training,sport.Activity);
            Assert.Equal(cash-8,active.PersonalBalance(Nikita));
            Assert.Equal(1,resumed.CareerPractice().WorkshopWeeks);
            resumed.AdvanceTo(start.AddDays(7));
            resumed.AttendCitySession(resumed.CityCalendar(owner).First());
            resumed.AdvanceTo(start.AddDays(14));
            resumed.AttendCitySession(resumed.CityCalendar(owner).First());
            Assert.True(resumed.CareerPractice().HasWorkshopRoutine);
            store.Save(active,path,false,true);
            var loaded = store.Load(path);
            Assert.Equal(4,loaded.Career!.CityVisits!.Count);
            Assert.Equal(3,new CampaignSimulator(loaded).CareerPractice().WorkshopWeeks);
        });
    }

    [Fact]
    public void City_session_prior_location_survives_room_fitting_return_and_an_exhibition_closing()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var start = world.CurrentDate;
        var lease = sim.RentHeadquartersRoom(owner);
        var improvement = sim.FitOutHeadquartersRoom(owner);
        var banner = sim.CreateBanner(owner,new BannerSpecification("Exhibition cloth","TERRACE",BannerMaterial.PaintedCloth,
            DesignColour.Red,DesignColour.White,3,1,Mikhail));
        sim.OpenMuseumExhibition(owner,[banner.Id.Value]);
        sim.BeginPersonalCareer(Mikhail);
        Assert.Equal(CityBlock.Renovation,sim.CityCalendar(owner).First().Block);
        sim.AdvanceTo(improvement.Project.ReadyOn);
        var workshop = sim.AttendCitySession(sim.CityCalendar(owner).First());
        Assert.Equal(lease.Decision.Id,workshop.Tenancy);
        Assert.Equal(42,workshop.Capacity);
        sim.AdvanceTo(start.AddDays(11));
        var visit = sim.AttendCitySession(sim.CityCalendar(owner).First());
        Assert.Equal(CityActivity.Exhibition,visit.Activity);
        var original = Assert.Single(sim.MuseumExhibitionsOf(owner));
        Assert.Equal(original.Id.Value,visit.Venue);
        sim.SetPersonalMode(false);
        sim.CloseMuseumExhibition(owner,original.Id);
        sim.AdvanceTo(start.AddDays(28));
        sim.ReturnToInformalPremises(owner);
        sim.SetPersonalMode(true);
        var next = sim.CityCalendar(owner);
        Assert.Equal(12,next.First().Capacity);
        Assert.Equal(CityBlock.NoExhibition,next.Single(item => item.Activity == CityActivity.Exhibition).Block);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var loaded = store.Load(path);
            Assert.All(loaded.Career!.CityVisits!,entry =>
            {
                Assert.Equal(lease.Decision.Place,entry.Place);
                Assert.Equal(42,entry.Capacity);
            });
        });
    }

    [Fact]
    public void City_door_rechecks_residents_capacity_fixture_room_and_shift_hours()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var offer = sim.CityCalendar(owner).First();
        Assert.Null(offer.Block);
        Assert.Equal(CityBlock.Closed,sim.PreviewCitySession(owner,CityActivity.Training,world.CurrentDate).Block);
        sim.SetPersonalMode(false);
        sim.RentHeadquartersRoom(owner);
        sim.SetPersonalMode(true);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(offer));
        Assert.Empty(world.Career!.Commitments);
        for (int i = 0; i < HeadquartersCatalog.RentedIndoorCapacity; i++)
        {
            var person = new CharacterId(world.NextDeterministicGuid());
            world.Characters[person] = world.Characters[Mikhail] with { Id = person, Name = $"Local {i}" };
            world.Organizations[owner].Members[person] = MembershipStatus.RegularMember;
        }
        Assert.Equal(CityBlock.Full,sim.CityCalendar(owner).First().Block);
        world.Fixtures.Add(world.Fixtures.First() with { Date = world.CurrentDate, Id = new FixtureId(world.NextDeterministicGuid()) });
        Assert.Equal(CityBlock.Fixture,sim.CityCalendar(owner).First().Block);
        Assert.Null(world.Career.CityVisits);

        world = CampaignFactory.CreateNewCampaign();
        sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(CampaignFactory.PilotVeraId);
        Assert.Equal(CityBlock.WrongCity,sim.CityCalendar(owner).First().Block);

        world = CampaignFactory.CreateNewCampaign();
        sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        sim.DoPersonalActivity(PersonalActionKind.Family);
        sim.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(CityBlock.Hours,sim.CityCalendar(owner).First().Block);
    }

    [Fact]
    public void City_visit_rejects_mismatched_host_fee_capacity_date_and_downgrade()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        sim.AttendCitySession(sim.CityCalendar(owner).First());
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var saved = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(saved)!;
                Assert.Equal(45,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!["CityVisits"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"] = 42);
            Reject((_,row) => row["Capacity"] = 0);
            Reject((_,row) => row["Rate"] = 1.5m);
            Reject((_,row) => row["Place"] = "Somewhere else");
            Reject((_,row) => row["On"] = "2026-07-02");
            Reject((_,row) => row["Host"]!["Value"] = Nikita.Value);
            Reject((_,row) => row["Participants"] = new JsonArray());
            Reject((root,_) => root["Transactions"]!.AsArray().Last()!["Amount"] = -1m);
            Reject((root,_) => root["PersonalCareer"]!["CityVisits"] = null);
        });
    }

    [Fact]
    public void City_turns_away_unfunded_visitors_and_preserves_a_paid_quote_after_regional_price_changes()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var offer = sim.CityCalendar(owner).First();
        var country = world.CountryOf(world.Characters[Nikita].ClubAffinity)!;
        world.Countries[country.Id] = country with { SimulatedEconomy = EconomyRates.Normal with { Materials = 1.25m } };
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(offer));
        Assert.Empty(world.Career!.Commitments);
        var current = sim.CityCalendar(owner).First();
        Assert.Equal(3.75m,current.Cost);
        var before = world.PersonalBalance(Nikita);
        var paid = sim.AttendCitySession(current);
        Assert.Equal(before - 3.75m,world.PersonalBalance(Nikita));
        world.Countries[country.Id] = country;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            Assert.Equal(1.25m,Assert.Single(active.Career!.CityVisits!).Rate);
            Assert.Equal(-3.75m,active.Transactions.Single(t => t.Id == paid.Payment).Amount);
        });
        world = CampaignFactory.CreateNewCampaign();
        sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        var games = sim.UpcomingPersonalFixtures().Take(2).ToArray();
        sim.BookPersonalTrip(games[0].Id,PersonalTravel.HomeTicket);
        sim.BookPersonalTrip(games[1].Id,PersonalTravel.AwayExpress);
        Assert.Equal(3m,world.PersonalBalance(Nikita));
        Assert.Equal(CityBlock.Funds,sim.CityCalendar(owner).Single(x => x.Activity == CityActivity.Training).Block);
    }
}
