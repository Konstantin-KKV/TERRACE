using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CareerOpening.Regular, 7, 10, 30)]
    [InlineData(CareerOpening.Trainee, 5, 10, 22)]
    [InlineData(CareerOpening.Carer, 4, 7, 52)]
    public void Opening_week_matches_real_hours_and_first_payroll_after_reload(CareerOpening opening,
        int thursday, int saturday, int expected)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var stamp = (world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        var quote = sim.PreviewOpeningWeek(Nikita,opening);
        Assert.Equal(7,quote.AvailableHours.Count);
        Assert.Equal(thursday,quote.AvailableHours[1]);
        Assert.Equal(saturday,quote.AvailableHours[3]);
        Assert.Equal(6,quote.AvailableHours[4]);
        Assert.Equal(new DateOnly(2026,7,6),quote.Payday);
        Assert.Equal(expected,quote.ExpectedPay);
        Assert.Equal(new DateOnly(2026,8,3),quote.FirstHouseholdBill);
        Assert.Equal(stamp,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        Assert.Null(world.Career);
        sim.BeginPersonalCareer(Nikita,opening);
        Assert.Throws<InvalidOperationException>(() => sim.PreviewOpeningWeek(Nikita,opening));
        var loaded = CoastsLoad(world);
        var actual = CampaignSimulator.ForLivePilot(loaded);
        for (int i=0;i<7;i++)
            Assert.Equal(quote.AvailableHours[i],actual.PersonalFreeHours(world.CurrentDate.AddDays(i)));
        actual.AdvanceTo(quote.Payday);
        Assert.Equal(PersonalCareer.SavingsFor(opening)+quote.ExpectedPay,loaded.PersonalBalance(Nikita));
    }

    [Theory]
    [InlineData("Vera Antonova", CareerOpening.Carer, false)]
    [InlineData("Aida Karimova", CareerOpening.Trainee, true)]
    [InlineData("Aida Karimova", CareerOpening.Regular, false)]
    public void Opening_week_matches_member_eligibility_and_real_assessment(string name,
        CareerOpening opening, bool liable)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var person = sim.CareerChoices().Single(p => p.Name == name);
        var quoted = sim.PreviewOpeningWeek(person.Id,opening);
        Assert.Equal(liable,quoted.Dues != null);
        sim.BeginPersonalCareer(person.Id,opening);
        Assert.Equal(quoted.Dues,sim.PreviewMemberDues());
        if (quoted.Dues is not { } dues) return;
        Assert.True(dues.Paid > 0);
        sim.AdvanceTo(dues.Day);
        Assert.Equal(dues.Paid,Assert.Single(world.Career!.Contributions!).Paid);
    }

    [Fact]
    public void Weekend_start_previews_zero_pay_and_a_move_preserves_club_affinity()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,7,4));
        var club = world.Characters[Nikita].ClubAffinity;
        world.Characters[Nikita] = world.Characters[Nikita] with { Locality = "Kazan" };
        var quote = sim.PreviewOpeningWeek(Nikita,CareerOpening.Carer);
        Assert.Equal("Kazan",quote.Residence);
        Assert.Equal(0m,quote.ExpectedPay);
        Assert.Equal(7,quote.AvailableHours[0]);
        Assert.Equal(club,world.Characters[Nikita].ClubAffinity);
        Assert.Throws<InvalidOperationException>(()=>sim.PreviewOpeningWeek(default,CareerOpening.Regular));
        Assert.Throws<InvalidOperationException>(()=>sim.PreviewOpeningWeek(Nikita,(CareerOpening)99));
        sim.BeginPersonalCareer(Nikita,CareerOpening.Carer);
        sim.AdvanceTo(quote.Payday);
        Assert.Equal(PersonalCareer.SavingsFor(CareerOpening.Carer),world.PersonalBalance(Nikita));
    }

    [Fact]
    public void Preview_excludes_unknown_incoming_and_duplicate_ties()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var others = sim.CareerChoices().Where(c=>c.Id!=Nikita).Take(3).ToArray();
        world.Relationships.Clear();
        world.SupporterBackgrounds.Clear();
        world.Relationships.Add(new(Nikita,others[0].Id,0,0,false));
        world.Relationships.Add(new(others[1].Id,Nikita,0,0,true));
        world.Relationships.Add(new(Nikita,others[2].Id,0,0,true));
        world.Relationships.Add(new(Nikita,others[2].Id,0,0,true));
        var quote = sim.PreviewOpeningWeek(Nikita,CareerOpening.Regular);
        Assert.Equal(others[2].Id,Assert.Single(quote.Known));
        Assert.Equal(1,sim.SupporterStarts().First(s=>s.Person==Nikita).Known);
    }
}
