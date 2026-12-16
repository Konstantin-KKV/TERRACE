using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InterruptedCup_exchanges_stay_closed_and_allocation_follows_the_real_venue(bool reserve)
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        var notice=world.Interruption!;
        var home=HarbourLease.Assembly;
        var owner=world.SelectedOrganizationId!.Value;
        var domestic=world.Fixtures.ToArray();
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.DoesNotContain(world.Seasons,s=>s.CompetitionId==InterruptedSeason.Cup);
        Assert.Equal(160m,world.Organizations[home].Cash);
        Assert.Equal(InterruptedSeason.Town.Name,world.Characters[PrintResidency.Guest].Locality);
        Assert.Equal(HarbourLease.Norhaven,world.CountryOf(world.Characters[PrintResidency.Guest].ClubAffinity)!.Id);
        Assert.Equal((1,0),ResidenceRegister.Read(world).Changes(InterruptedSeason.Town.Id));
        Assert.Equal(InterruptedSeason.Unavailable,sim.PreviewInternationalProgram(owner,InternationalProgramKind.VisitAbroad).UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>sim.ArrangeInternationalProgram(owner,InternationalProgramKind.HostExchange));
        Assert.Null(sim.PreviewInternationalProgram(owner,InternationalProgramKind.NationalMatch).UnavailableReason);
        var cash=world.Organizations[owner].Cash;
        if (reserve)
        {
            sim.ShareYard(owner,notice);
            Assert.Equal(cash-InterruptedSeason.Rent,world.Organizations[owner].Cash);
            Assert.Throws<InvalidOperationException>(()=>sim.ShareYard(owner,notice));
        }
        else Assert.Equal(cash,world.Organizations[owner].Cash);
        world=CoastsLoad(world);
        var calendar=world.Interruption!;
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(calendar.Release().AddDays(-1));
        Assert.DoesNotContain(world.Fixtures,f=>f.Id==InterruptedSeason.First || f.Id==InterruptedSeason.Second);
        Assert.Null(world.Interruption!.Reissued);
        sim.AdvanceTo(calendar.Release());
        Assert.False(sim.CanShareYard(owner,world.Interruption!));
        Assert.NotNull(world.Interruption!.Reissued);
        var games=calendar.Programme();
        Assert.Equal(notice.On.AddDays(reserve ? 28 : 63),games[0].Date);
        Assert.Equal(games,world.Fixtures.Where(f=>f.Id==InterruptedSeason.First || f.Id==InterruptedSeason.Second));
        Assert.Equal(InterruptedSeason.Yard.Id,world.GroundIdOf(games[0]));
        Assert.Equal(InterruptedSeason.Harbour,world.Clubs[HarbourLease.Northport].HomeVenueId);
        world.SelectOrganization(home);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var preview=sim.PreviewMatchdayOptions(home,games[0].Id).Single();
        Assert.Equal(reserve ? 2 : 1,preview.Option.Capacity);
        var plan=sim.ConfirmMatchdayPlan(home,games[0].Id,MatchdayPlanCatalog.HomeBanner);
        Assert.Equal(preview.Option.Capacity,plan.Capacity);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(games[1].Date);
        world=CoastsLoad(world);
        Assert.Equal(reserve ? 2 : 1,world.MatchdayPlans.Single(p=>p.Id==plan.Id).Outcome!.Attendees.Count);
        Assert.True(world.Seasons.Single(s=>s.Id==InterruptedSeason.Edition).IsComplete);
        Assert.All(domestic,g=>Assert.Contains(world.Fixtures,f=>f.Id==g.Id && f.Date==g.Date));
        Assert.Equal(2,world.Fixtures.Count(f=>(f.Id==InterruptedSeason.First || f.Id==InterruptedSeason.Second) && f.Result!=null));
        Assert.Equal(1,world.History.Count(h=>h.Type==InterruptedSeason.Return));
    }

    [Fact]
    public void InterruptedCup_is_opt_in_and_the_reservation_is_not_a_personal_payment()
    {
        foreach (var opening in Enum.GetValues<CoastStart>().Where(c=>c!=CoastStart.Interrupted))
        {
            var control=CoastsLoad(CivicPilot.Create(15,coast:opening));
            Assert.Null(control.Interruption);
            Assert.False(control.Cities.ContainsKey(InterruptedSeason.Town.Id));
        }
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(world);
        sim.BeginPersonalCareer(PrintResidency.Guest);
        Assert.False(sim.CanShareYard(owner,world.Interruption!));
        Assert.Throws<InvalidOperationException>(()=>sim.ShareYard(owner,world.Interruption!));
        Assert.Null(CoastsLoad(world).Interruption!.Share);
    }

    [Fact]
    public void InterruptedCup_relocation_preserves_the_following_headquarters_tenancy()
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        var home=HarbourLease.Assembly;
        world.SelectOrganization(home);
        var sim=CampaignSimulator.ForLivePilot(world);
        var rent=sim.RentHeadquartersRoom(home);
        world=CoastsLoad(world);
        Assert.Equal(InterruptedSeason.Room,rent.Decision.PreviousPlace);
        Assert.Equal(rent.Decision.Place,world.Organizations[home].Seat);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.ReturnToInformalPremises(home));
        sim.AdvanceTo(rent.Decision.EffectiveOn.AddDays(28));
        world=CoastsLoad(world);
        Assert.Equal(InterruptedSeason.Room,world.Organizations[home].Seat);
        Assert.Equal(rent.Decision.Id,world.HeadquartersDecisions.Last(d=>d.OrganizationId==home).EndsTenancyId);
    }

    [Fact]
    public void InterruptedCup_no_orphan_grants_forged_dates_or_early_reopening()
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        var sim=new CampaignSimulator(world);
        var offer=sim.ShareYard(world.SelectedOrganizationId!.Value,world.Interruption!);
        sim.AdvanceTo(offer.Release());
        world.SelectOrganization(HarbourLease.Assembly);
        sim.ConfirmMatchdayPlan(HarbourLease.Assembly,InterruptedSeason.First,MatchdayPlanCatalog.HomeBanner);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var contents=File.ReadAllText(path);
            Assert.NotNull(store.Load(path).Interruption);
            foreach (var field in new[]{"Format","Notice","Missing","Late","Duplicate","Relocation","Cost","Contact","Programme","Ground","Capacity","Early"})
            {
                var j=JsonNode.Parse(contents)!;
                Assert.Equal(115,j["FormatVersion"]!.GetValue<int>());
                var item=j["Interruption"]!;
                var payment=j["Transactions"]!.AsArray().Single(t=>t!["Category"]!.GetValue<string>()==InterruptedSeason.ShareAccount)!;
                var fixture=j["Fixtures"]!.AsArray().Single(t=>t!["Id"]!.GetValue<string>()==InterruptedSeason.First.Value.ToString())!;
                var plan=j["MatchdayPlans"]!.AsArray().Single(t=>t!["FixtureId"]!.GetValue<string>()==InterruptedSeason.First.Value.ToString())!;
                switch (field)
                {
                    case "Format": j["FormatVersion"]=114; break;
                    case "Notice": item["Notice"]!["Value"]=Guid.Empty; break;
                    case "Missing": j["Interruption"]=null; break;
                    case "Late": item["Share"]!["On"]=offer.Review().ToString("yyyy-MM-dd"); break;
                    case "Duplicate": j["Transactions"]!.AsArray().Add(payment.DeepClone()); break;
                    case "Relocation": item["Removal"]=Guid.Empty; break;
                    case "Cost": payment["Amount"]=-1; break;
                    case "Contact": item["Share"]!["Group"]!["Value"]=HarbourLease.Assembly.Value; break;
                    case "Programme": fixture["Date"]=offer.On.ToString("yyyy-MM-dd"); break;
                    case "Ground": fixture["VenueId"]=InterruptedSeason.Harbour.Value; break;
                    case "Capacity": plan["Capacity"]=25; break;
                    case "Early": plan["ConfirmedOn"]=offer.On.ToString("yyyy-MM-dd"); break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
