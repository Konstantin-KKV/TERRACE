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

    [Fact]
    public void Atlas_only_lists_resident_groups_without_opening_the_personal_journal()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        Assert.Empty(sim.LocalHosts("Moscow"));
        sim.BeginPersonalCareer(Nikita);
        var hosts = sim.LocalHosts("Moscow");
        Assert.Equal(2,hosts.Count);
        sim.SetPersonalMode(false);
        var before = (world.IdentifierSequence,world.CurrentDate,world.SelectedOrganizationId,world.PersonalBalance(Nikita));
        Assert.Empty(sim.LocalHosts("Kazan"));
        Assert.Equal(hosts,sim.LocalHosts("Moscow"));
        Assert.Throws<InvalidOperationException>(() => sim.CityCalendar(hosts[0].Id));
        Assert.False(world.Career!.IsPersonalMode);
        Assert.Equal(before,(world.IdentifierSequence,world.CurrentDate,world.SelectedOrganizationId,world.PersonalBalance(Nikita)));
        world.Characters[Nikita] = world.Characters[Nikita] with { Locality="Kazan" };
        Assert.Empty(sim.LocalHosts("Moscow"));
        Assert.Empty(sim.LocalHosts("Kazan"));
    }

    [Fact]
    public void City_alternatives_find_another_room_today_but_only_entry_spends_the_fee()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.RentHeadquartersRoom(owner);
        sim.FitOutHeadquartersRoom(owner);
        sim.BeginPersonalCareer(Nikita);
        var closed = sim.CityCalendar(owner).First();
        Assert.Equal(CityBlock.Renovation,closed.Block);
        var before = (world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        var cash = world.PersonalBalance(Nikita);
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var alternative = sim.CityAlternatives(closed).First();
        Assert.Equal((closed.Activity,closed.City,closed.Day),(alternative.Activity,alternative.City,alternative.Day));
        Assert.NotEqual(owner,alternative.Group);
        Assert.Equal(world.Organizations[owner].ClubId,world.Organizations[alternative.Group].ClubId);
        Assert.NotEqual(closed.Place,alternative.Place);
        Assert.NotNull(alternative.Host);
        Assert.Null(alternative.Block);
        Assert.Empty(sim.CityAlternatives(alternative));
        Assert.Empty(sim.CityAlternatives(alternative with { Block=CityBlock.Full, Place="Not this room", Crew=[] }));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(closed));
        Assert.Null(world.Career!.CityVisits);
        Assert.Empty(world.Career.Commitments);
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        var visit = sim.AttendCitySession(alternative);
        Assert.Equal(alternative.Group,visit.Group);
        Assert.Equal(alternative.Host,visit.Host);
        Assert.Equal(cash-alternative.Cost,world.PersonalBalance(Nikita));
        Assert.Equal(hours-CityVisit.Hours,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Empty(sim.CityAlternatives(closed));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(alternative));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var actual = Assert.Single(active.Career!.CityVisits!);
            Assert.Equal(visit.Receipt,actual.Receipt);
            Assert.Equal(alternative.Place,actual.Place);
            Assert.Equal(-alternative.Cost,active.Transactions.Single(t => t.Id == actual.Payment).Amount);
            Assert.Empty(new CampaignSimulator(active).CityAlternatives(closed));
        });
    }

    [Fact]
    public void City_members_exhibition_stays_with_its_own_collection_after_the_fit_out()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var lease = sim.RentHeadquartersRoom(owner);
        var work = sim.FitOutHeadquartersRoom(owner);
        var cloth = sim.CreateBanner(owner,new BannerSpecification("Exhibition cloth","TERRACE",BannerMaterial.PaintedCloth,
            DesignColour.Red,DesignColour.White,3,1,Mikhail));
        sim.OpenMuseumExhibition(owner,[cloth.Id.Value]);
        sim.BeginPersonalCareer(Mikhail);
        var closed = sim.CityCalendar(owner).Single(c => c.Activity == CityActivity.Exhibition);
        Assert.Equal(CityBlock.Renovation,closed.Block);
        var future = sim.CityAlternatives(closed).First();
        Assert.Equal(owner,future.Group);
        Assert.Equal(closed.Day.AddDays(7),future.Day);
        Assert.True(future.Day >= work.Project.ReadyOn);
        Assert.Equal(closed.Activity,future.Activity);
        Assert.Equal(lease.Decision.Id,future.Tenancy);
        Assert.Equal(closed.Venue,future.Venue);
        Assert.Null(future.Block);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(future));
        Assert.Null(world.Career!.CityVisits);
        sim.AdvanceTo(future.Day);
        Assert.Null(world.Career.CityVisits);
        var today = sim.PreviewCitySession(owner,future.Activity,future.Day);
        Assert.Equal(future.Host,today.Host);
        var visit = sim.AttendCitySession(today);
        Assert.Equal(42,visit.Capacity);
        Assert.Equal(future.Venue,visit.Venue);
    }

    [Fact]
    public void City_shared_court_is_one_place_and_a_reserved_date_cannot_be_bypassed_by_changing_host()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var day = world.CurrentDate.AddDays(3);
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        sim.BeginPersonalCareer(Nikita);
        var reserved = sim.PreviewCitySession(owner,CityActivity.Training,day);
        Assert.Equal(CityBlock.Reserved,reserved.Block);
        var next = sim.CityAlternatives(reserved).First();
        Assert.Equal(owner,next.Group);
        Assert.Equal(day.AddDays(7),next.Day);
        Assert.Equal(CityActivity.Training,next.Activity);
        Assert.Null(next.Block);
        Assert.Null(world.Career!.CityVisits);
        // A moved fixture on the final Saturday leaves no later training within today's horizon.
        world.Fixtures.Add(world.Fixtures.First() with { Date=next.Day, Id=new FixtureId(world.NextDeterministicGuid()) });
        var matchday = sim.PreviewCitySession(owner,next.Activity,next.Day);
        Assert.Equal(CityBlock.Fixture,matchday.Block);
        Assert.Empty(sim.CityAlternatives(matchday));
        Assert.Empty(sim.CityAlternatives(reserved));
        Assert.Null(world.Career.CityVisits);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void City_full_or_unstaffed_print_table_has_a_real_same_day_substitute(bool full)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var open = sim.CityCalendar(owner).First();
        Assert.Null(open.Block);
        if (full)
        {
            for (int i=0; i<open.Capacity; ++i)
            {
                var id = new CharacterId(world.NextDeterministicGuid());
                world.Characters[id] = world.Characters[Mikhail] with { Id=id, Name=$"Local {i}" };
                world.Organizations[owner].Members[id] = MembershipStatus.RegularMember;
            }
        }
        else
        {
            foreach (var id in open.Crew)
                world.Characters[id] = world.Characters[id] with { Skills = [CharacterSkill.Finance] };
        }
        var actual = sim.CityCalendar(owner).First();
        Assert.Equal(full ? CityBlock.Full : CityBlock.NoHost,actual.Block);
        var other = sim.CityAlternatives(actual).First();
        Assert.NotEqual(owner,other.Group);
        Assert.NotEqual(actual.Place,other.Place);
        Assert.Equal(actual.Day,other.Day);
        Assert.Equal(actual.Activity,other.Activity);
        Assert.Null(other.Block);
        Assert.NotNull(other.Host);
        Assert.Null(world.Career!.CityVisits);
    }
}
