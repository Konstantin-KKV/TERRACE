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

    [Fact]
    public void City_place_shows_the_closed_week_and_the_actual_fitted_room_then_recalls_one_visit()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var start = world.CurrentDate;
        sim.BeginPersonalCareer(Nikita);
        var informal = sim.CityPlace(group,CityActivity.PrintTable,start);
        Assert.Equal(CityPlaceKind.Informal,informal.Kind);
        Assert.Null(informal.Session.Block);
        sim.SetPersonalMode(false);
        var lease = sim.RentHeadquartersRoom(group).Decision;
        var works = sim.FitOutHeadquartersRoom(group).Project;
        sim.SetPersonalMode(true);
        var before = (world.IdentifierSequence,world.Transactions.Count,world.History.Count,world.PersonalBalance(Nikita));
        var file = sim.CityPlace(group,CityActivity.PrintTable,start);
        Assert.Equal(CityPlaceKind.Renovating,file.Kind);
        Assert.Equal(works.ReadyOn,file.ReadyOn);
        Assert.Equal(lease.Id,file.Session.Tenancy);
        Assert.Equal(CityBlock.Renovation,file.Session.Block);
        Assert.Empty(file.Visits);
        Assert.Equal(new[]{ start,works.ReadyOn },file.Dates.Select(d => d.Day).ToArray());
        Assert.Equal(CityBlock.Renovation,file.Dates[0].Block);
        Assert.Null(file.Dates[1].Block);
        Assert.All(file.Dates,d =>
        {
            Assert.Equal(lease.Id,d.Tenancy);
            Assert.Equal(group,d.Group);
            Assert.Equal(CityActivity.PrintTable,d.Activity);
            Assert.Equal(lease.Place,d.Place);
        });
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(informal.Session));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(file.Dates[1]));
        Assert.Equal(before,(world.IdentifierSequence,world.Transactions.Count,world.History.Count,world.PersonalBalance(Nikita)));
        sim.AdvanceTo(works.ReadyOn);
        var open = sim.CityPlace(group,CityActivity.PrintTable,world.CurrentDate);
        Assert.Equal(CityPlaceKind.Fitted,open.Kind);
        Assert.Equal(42,open.Session.Capacity);
        var visit = sim.AttendCitySession(open.Session);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var current = CampaignSimulator.ForLivePilot(active).CityPlace(group,CityActivity.PrintTable,active.CurrentDate);
            Assert.Equal(CityPlaceKind.Fitted,current.Kind);
            Assert.Equal(CityBlock.AlreadyVisited,current.Session.Block);
            Assert.Equal(visit.Receipt,Assert.Single(current.Visits).Receipt);
            Assert.Equal(visit.Payment,Assert.Single(active.Career!.CityVisits!).Payment);
        });
    }

    [Fact]
    public void City_place_same_rental_name_does_not_transfer_an_earlier_tenancy_or_admit_its_quote()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var first = sim.RentHeadquartersRoom(group).Decision;
        sim.BeginPersonalCareer(Nikita);
        var door = sim.CityPlace(group,CityActivity.PrintTable,world.CurrentDate);
        Assert.Equal(CityPlaceKind.Workshop,door.Kind);
        var old = sim.AttendCitySession(door.Session);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(first.RecordedOn.AddDays(28));
        sim.ReturnToInformalPremises(group);
        sim.AdvanceTo(world.CurrentDate.AddDays(28));
        var second = sim.RentHeadquartersRoom(group).Decision;
        Assert.Equal(first.Place,second.Place);
        Assert.NotEqual(first.Id,second.Id);
        sim.SetPersonalMode(true);
        var fresh = sim.CityPlace(group,CityActivity.PrintTable,world.CurrentDate);
        Assert.Equal(second.Id,fresh.Session.Tenancy);
        Assert.Empty(fresh.Visits);
        Assert.All(fresh.Dates,d => Assert.Equal(second.Id,d.Tenancy));
        var cash = world.PersonalBalance(Nikita);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(door.Session));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(fresh.Session with { Tenancy=first.Id }));
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        Assert.Equal(old.Receipt,Assert.Single(world.Career!.CityVisits!).Receipt);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var prior = Assert.Single(active.Career!.CityVisits!);
            Assert.Equal(first.Id,prior.Tenancy);
            Assert.Equal(old.Receipt,prior.Receipt);
            var after = CampaignSimulator.ForLivePilot(active).CityPlace(group,CityActivity.PrintTable,active.CurrentDate);
            Assert.Equal(second.Id,after.Session.Tenancy);
            Assert.Empty(after.Visits);
        });
    }

    [Fact]
    public void City_place_rehanging_the_same_cloth_does_not_reuse_the_first_exhibition_audience()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var banner = sim.CreateBanner(group,new BannerSpecification("Exhibition cloth","TERRACE",BannerMaterial.PaintedCloth,
            DesignColour.Red,DesignColour.White,3,1,Mikhail));
        sim.OpenMuseumExhibition(group,[banner.Id.Value]);
        var first = Assert.Single(sim.MuseumExhibitionsOf(group));
        sim.BeginPersonalCareer(Mikhail);
        sim.AdvanceTo(world.CurrentDate.AddDays(4));
        var show = sim.CityPlace(group,CityActivity.Exhibition,world.CurrentDate);
        Assert.Equal(CityPlaceKind.Gallery,show.Kind);
        Assert.Equal(first.Id.Value,show.Session.Venue);
        var visit = sim.AttendCitySession(show.Session);
        Assert.Equal(visit.Receipt,Assert.Single(sim.CityPlace(group,CityActivity.Exhibition,world.CurrentDate).Visits).Receipt);
        sim.SetPersonalMode(false);
        sim.CloseMuseumExhibition(group,first.Id);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.OpenMuseumExhibition(group,[banner.Id.Value]);
        sim.SetPersonalMode(true);
        var next = sim.CityPlace(group,CityActivity.Exhibition,world.CurrentDate.AddDays(6));
        Assert.Equal(show.Session.Place,next.Session.Place);
        Assert.NotEqual(show.Session.Venue,next.Session.Venue);
        Assert.Equal(sim.MuseumExhibitionsOf(group).Last().Id.Value,next.Session.Venue);
        Assert.Empty(next.Visits);
        Assert.All(next.Dates,d => Assert.Equal(next.Session.Venue,d.Venue));
        Assert.Equal(visit.Receipt,Assert.Single(world.Career!.CityVisits!).Receipt);
    }

    [Fact]
    public void City_place_court_shares_physical_ground_but_not_private_attendance_between_hosts_or_modes()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var other = sim.LocalHosts("Moscow").Single(g => g.Id!=owner).Id;
        sim.AdvanceTo(world.CurrentDate.AddDays(3));
        var day = world.CurrentDate;
        var court = sim.CityPlace(owner,CityActivity.Training,day);
        Assert.Equal(CityPlaceKind.Court,court.Kind);
        Assert.NotNull(court.Session.Venue);
        var visit = sim.AttendCitySession(court.Session);
        Assert.Equal(visit.Receipt,Assert.Single(sim.CityPlace(owner,CityActivity.Training,day).Visits).Receipt);
        var nearby = sim.CityPlace(other,CityActivity.Training,day);
        Assert.Equal(court.Session.Venue,nearby.Session.Venue);
        Assert.Empty(nearby.Visits);
        var before = (world.IdentifierSequence,world.Transactions.Count,world.PersonalBalance(Nikita));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.CityPlace(owner,CityActivity.Training,day));
        Assert.False(world.Career!.IsPersonalMode);
        sim.SetPersonalMode(true);
        world.Characters[Nikita] = world.Characters[Nikita] with { Locality="Kazan" };
        Assert.Throws<InvalidOperationException>(() => sim.CityPlace(owner,CityActivity.Training,day));
        Assert.Equal(before,(world.IdentifierSequence,world.Transactions.Count,world.PersonalBalance(Nikita)));
    }

    [Fact]
    public void City_public_dates_are_opt_in_and_the_fixture_blocks_the_square_without_substituting_a_room()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var before = (world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        var ordinary = sim.CityCalendar(owner,14);
        var extended = sim.CityCalendar(owner,14,true);
        Assert.Equal(6,ordinary.Count);
        Assert.Equal(12,extended.Count);
        var added = extended.Where(c => c.Activity is CityActivity.Square or CityActivity.SupportersPub
            or CityActivity.ClubShop).ToArray();
        Assert.Equal(new[]{3,6,7,10,13,14},added.Select(c => c.Day.Day).ToArray());
        Assert.Equal(3,added.Select(c => c.Venue).Distinct().Count());
        Assert.Equal(ordinary.Select(c => (c.Day,c.Activity,c.Block)),
            extended.Except(added).Select(c => (c.Day,c.Activity,c.Block)));
        var blocked = added.Single(c => c.Day == new DateOnly(2026,7,10));
        Assert.Equal(CityActivity.Square,blocked.Activity);
        Assert.Equal(CityBlock.Fixture,blocked.Block);
        Assert.Equal(added[0].Venue,blocked.Venue);
        Assert.Empty(sim.CityAlternatives(blocked));
        Assert.Equal(before,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        sim.AdvanceTo(blocked.Day);
        var balance = world.PersonalBalance(Nikita);
        var hours = sim.PersonalFreeHours(blocked.Day);
        var square = sim.CityPlace(owner,CityActivity.Square,blocked.Day);
        Assert.Equal(CityBlock.Fixture,square.Session.Block);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(square.Session with { Block=null }));
        Assert.Equal(balance,world.PersonalBalance(Nikita));
        Assert.Equal(hours,sim.PersonalFreeHours(blocked.Day));
        Assert.Null(world.Career!.CityVisits);
        Assert.Null(sim.CurrentCityInvitation());
    }

    [Theory]
    [InlineData(CityActivity.Square,CityPlaceKind.Square,3,16,1)]
    [InlineData(CityActivity.SupportersPub,CityPlaceKind.SupportersPub,6,10,2)]
    [InlineData(CityActivity.ClubShop,CityPlaceKind.ClubShop,7,8,3)]
    public void City_public_venue_is_independent_of_headquarters_and_earns_one_paid_visit_and_volunteer_shift(
        CityActivity activity, CityPlaceKind kind, int day, int capacity, int fee)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var date = new DateOnly(2026,7,day);
        sim.BeginPersonalCareer(Nikita);
        var first = sim.CityPlace(owner,activity,date);
        Assert.Equal(kind,first.Kind);
        Assert.Equal("Moscow",first.Session.City);
        Assert.False(string.IsNullOrWhiteSpace(first.Session.Place));
        Assert.NotNull(first.Session.Venue);
        Assert.NotEqual(Guid.Empty,first.Session.Venue!.Value);
        Assert.Null(first.Session.Tenancy);
        Assert.Equal(2,first.Dates.Count);
        Assert.All(first.Dates,d => Assert.Equal(first.Session.Venue,d.Venue));
        sim.SetPersonalMode(false);
        var lease = sim.RentHeadquartersRoom(owner).Decision;
        sim.FitOutHeadquartersRoom(owner);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(date);
        var file = sim.CityPlace(owner,activity,date);
        var door = file.Session;
        Assert.Equal(kind,file.Kind);
        Assert.Equal(first.Session.Place,door.Place);
        Assert.Equal(first.Session.Venue,door.Venue);
        Assert.NotEqual(lease.Place,door.Place);
        Assert.Null(door.Tenancy);
        Assert.Null(door.Block);
        Assert.NotNull(door.Host);
        Assert.Equal(capacity,door.Capacity);
        Assert.Equal((decimal)fee,door.Cost);
        var cash = world.PersonalBalance(Nikita);
        var group = world.Organizations[owner].Cash;
        var hours = sim.PersonalFreeHours(date);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(door with { Venue=Guid.Empty }));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(door with { Tenancy=lease.Id }));
        var visit = sim.AttendCitySession(door);
        Assert.Equal(door.Host,visit.Host);
        Assert.Equal(door.Venue,visit.Venue);
        Assert.Null(visit.Tenancy);
        Assert.Equal(hours-CityVisit.Hours,sim.PersonalFreeHours(date));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(door));
        var invitation = Assert.IsType<CityInvitation>(sim.CurrentCityInvitation());
        Assert.Equal(visit.Receipt,invitation.Visit.Receipt);
        Assert.Null(invitation.Blocked);
        var reply = sim.AnswerCityInvitation(invitation,true);
        Assert.Equal(CityVisit.FollowUp,reply.Type);
        Assert.Equal(PersonalActionKind.Volunteer,Assert.Single(world.Career!.Activities).Kind);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerCityInvitation(invitation,true));
        Assert.Equal(group,world.Organizations[owner].Cash);
        Assert.Equal(cash-fee,world.PersonalBalance(Nikita));
        Assert.Equal(hours-CityVisit.Hours-invitation.Hours,sim.PersonalFreeHours(date));
        var debit = Assert.Single(world.Transactions.Where(t => t.Category=="Personal: "+CityVisit.Fee));
        Assert.Equal(visit.Payment,debit.Id);
        Assert.Equal(-(decimal)fee,debit.Amount);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original = File.ReadAllText(path);
            Assert.Equal(183,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            var active = store.Load(path);
            var restored = CampaignSimulator.ForLivePilot(active);
            var place = restored.CityPlace(owner,activity,date);
            Assert.Equal(kind,place.Kind);
            Assert.Equal(visit.Receipt,Assert.Single(place.Visits).Receipt);
            Assert.Equal(door.Venue,place.Session.Venue);
            Assert.Equal(CityBlock.AlreadyVisited,place.Session.Block);
            Assert.Null(restored.CurrentCityInvitation());
            Assert.Equal(reply.Id,restored.CityReply(place.Visits[0])!.Id);
            Assert.Equal(cash-fee,active.PersonalBalance(Nikita));
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j = JsonNode.Parse(original)!;
                change(j,j["PersonalCareer"]!["CityVisits"]![0]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((j,_) => j["FormatVersion"]=182);
            Reject((_,v) => v["Venue"]=Guid.Empty);
            Reject((_,v) => v["Venue"]=null);
            Reject((_,v) => v["Place"]=lease.Place);
            Reject((_,v) => v["Capacity"]=capacity+1);
            Reject((_,v) => v["Activity"]=(int)CityActivity.PrintTable);
            Reject((_,v) => v["Tenancy"]=new JsonObject { ["Value"]=lease.Id.Value });
        });
    }

    [Fact]
    public void City_shop_handover_changes_admission_only_after_the_public_transfer_record()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2026,7,7));
        var visit = sim.AttendCitySession(sim.PreviewCitySession(group,CityActivity.ClubShop,world.CurrentDate));
        sim.SetPersonalMode(false);
        var notice = sim.FollowClubTransition(group);
        sim.SetPersonalMode(true);
        var next = world.CurrentDate.AddDays(7);
        var pending = sim.PreviewCitySession(group,CityActivity.ClubShop,next);
        Assert.Equal(visit.Venue,pending.Venue);
        Assert.Null(pending.Block);
        sim.AdvanceTo(next);
        var proof = world.ClubTransitions.Single(change => change.Id == notice.Id);
        var held = sim.PreviewCitySession(group,CityActivity.ClubShop,next);
        Assert.Equal(CityBlock.Stocktake,held.Block);
        Assert.Equal(proof.TransferId!.Value.Value,held.Venue);
        Assert.NotEqual(visit.Venue,held.Venue);
        Assert.Equal(6,held.Capacity);
        var cash = world.PersonalBalance(Nikita);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(pending));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(held));
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        var later = sim.CityAlternatives(held)[0];
        Assert.Equal(next.AddDays(7),later.Day);
        Assert.Equal(group,later.Group);
        Assert.Equal(held.Venue,later.Venue);
        sim.AdvanceTo(later.Day);
        var current = sim.CityPlace(group,CityActivity.ClubShop,later.Day);
        Assert.Empty(current.Visits);
        var reopened = sim.AttendCitySession(current.Session);
        Assert.Equal(6,reopened.Capacity);
        Assert.Equal(CivicPlace.Successor,reopened.Place);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var active = store.Load(path);
            Assert.Equal(visit.Venue,active.Career!.CityVisits![0].Venue);
            var page = new CampaignSimulator(active).CityPlace(group,CityActivity.ClubShop,later.Day);
            Assert.Equal(reopened.Receipt,Assert.Single(page.Visits).Receipt);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            json["PersonalCareer"]!["CityVisits"]![1]!["Venue"] = visit.Venue!.Value;
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        });
    }
}
