using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,OrganizationId Group,CityVisit Last) TwoPrintDays()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Nikita);
        var start = world.CurrentDate;
        var first = sim.AttendCitySession(sim.CityCalendar(owner).First());
        Assert.True(first.Participants.Count >= 2);
        sim.AdvanceTo(start.AddDays(7));
        Assert.Empty(sim.CityCircle(owner,CityActivity.PrintTable,world.CurrentDate));
        Assert.Equal(CityBlock.NoHost,sim.PreviewCitySession(owner,CityActivity.PrintTable,world.CurrentDate,first.Host).Block);
        var second = sim.AttendCitySession(sim.CityCalendar(owner).First());
        Assert.NotEqual(first.Host,second.Host);
        sim.AdvanceTo(start.AddDays(14));
        return (world,sim,owner,second);
    }

    [Fact]
    public void City_regulars_require_two_real_visits_then_one_paid_meeting_after_reload()
    {
        var (world,_,owner,second) = TwoPrintDays();
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var sim = new CampaignSimulator(active);
            var start = active.CurrentDate;
            var cash = active.PersonalBalance(Nikita);
            var ties = active.Relationships.ToArray();
            var hours = sim.PersonalFreeHours(start);
            var meetings = active.Career!.Commitments.Count;
            Assert.Empty(sim.CityCircle(owner,CityActivity.Training,start.AddDays(3)));
            var firstChoice = sim.CityCalendar(owner).First().Host;
            Assert.NotEqual(firstChoice,second.Host);
            for (int i = 0; i < 10; ++i)
            {
                var circle = sim.CityCircle(owner,CityActivity.PrintTable,start);
                Assert.Equal(2,circle.Count);
                Assert.All(circle,person =>
                {
                    Assert.Equal(2,person.Visits);
                    Assert.Equal(1,person.Hosted);
                    Assert.Equal(second.Meeting,person.LastTogether.Meeting);
                });
            }
            var prefer = sim.PreviewCitySession(owner,CityActivity.PrintTable,start,second.Host);
            Assert.Null(prefer.Block);
            Assert.Equal(ties,active.Relationships);
            Assert.Equal(cash,active.PersonalBalance(Nikita));
            Assert.Equal(hours,sim.PersonalFreeHours(start));
            Assert.Equal(meetings,active.Career.Commitments.Count);
            var actual = sim.AttendCitySession(prefer);
            Assert.Equal(second.Host,actual.Host);
            Assert.Equal(actual.Host,actual.Participants[0]);
            Assert.Equal(meetings+1,active.Career.Commitments.Count);
            Assert.Equal(hours-2,sim.PersonalFreeHours(start));
            Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(prefer));
            Assert.Equal(CityBlock.AlreadyVisited,sim.PreviewCitySession(owner,CityActivity.PrintTable,start,firstChoice).Block);
            Assert.Equal(cash-prefer.Cost,active.PersonalBalance(Nikita));
            var before = ties.Single(t => t.From == Nikita && t.To == second.Host);
            Assert.Equal(Math.Min(100,before.Trust+10),active.Relationships.Single(t => t.From == Nikita && t.To == second.Host).Trust);
            Assert.Equal(ties.Single(t => t.From == Nikita && t.To == firstChoice),
                active.Relationships.Single(t => t.From == Nikita && t.To == firstChoice));
            store.Save(active,path,false,true);
            var again = store.Load(path);
            Assert.Equal(second.Host,again.Career!.CityVisits!.Last().Host);
            Assert.Equal(3,again.Transactions.Count(t => t.Category == "Personal: " + CityVisit.Fee));
        });
    }

    [Fact]
    public void City_regulars_cannot_reuse_a_departed_host_or_duplicate_a_direct_meeting()
    {
        var (world,sim,owner,second) = TwoPrintDays();
        var day = world.CurrentDate;
        var quote = sim.PreviewCitySession(owner,CityActivity.PrintTable,day,second.Host);
        var group = world.Organizations[owner];
        var status = group.Members[second.Host];
        var cash = world.PersonalBalance(Nikita);
        group.Members[second.Host] = MembershipStatus.FormerMember;
        Assert.DoesNotContain(sim.CityCircle(owner,CityActivity.PrintTable,day),r => r.Person == second.Host);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(quote));
        group.Members[second.Host] = status;
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,owner,second.Host);
        var ties = world.Relationships.ToArray();
        Assert.DoesNotContain(sim.CityCircle(owner,CityActivity.PrintTable,day),r => r.Person == second.Host);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(quote));
        Assert.Equal(CityBlock.NoHost,sim.PreviewCitySession(owner,CityActivity.PrintTable,day,second.Host).Block);
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        Assert.Equal(ties,world.Relationships);
        Assert.Equal(2,world.Career!.CityVisits!.Count);
    }

    [Fact]
    public void City_regulars_age_out_without_altering_prior_meetings()
    {
        var (world,sim,owner,second) = TwoPrintDays();
        sim.AdvanceTo(second.On.AddDays(CampaignSimulator.CircleDays));
        Assert.Null(sim.PreviewCitySession(owner,CityActivity.PrintTable,world.CurrentDate).Block);
        Assert.Empty(sim.CityCircle(owner,CityActivity.PrintTable,world.CurrentDate));
        Assert.Equal(CityBlock.NoHost,sim.PreviewCitySession(owner,CityActivity.PrintTable,world.CurrentDate,second.Host).Block);
        Assert.Equal(second,world.Career!.CityVisits!.Last());
        Assert.Contains(world.Relationships,t => t.From == Nikita && t.To == second.Host && t.IsKnown);
    }
}
