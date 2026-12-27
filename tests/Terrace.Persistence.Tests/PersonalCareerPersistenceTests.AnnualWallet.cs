using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Annual_wallet_carries_real_savings_and_receipts_across_work_changes_and_later_editions()
    {
        var (world,sim,game) = ReportStart(false);
        var owner = world.SelectedOrganizationId!.Value;
        var first = SupporterYearbook.ForCareer(world,Nikita).Wallet(2026)!;
        Assert.True(first.Opening > 0);
        Assert.Equal(0m,first.Receipts);
        Assert.Null(first.LargestReceipt);
        Assert.Equal(-first.LargestExpense!.Amount,first.Spent);
        sim.AdvanceTo(game.Date.AddDays(1));
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"From the home end");
        sim.PublishDispatch(game.Id);
        sim.AdvanceTo(world.CurrentDate.AddDays(2));
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,owner,Mikhail);
        sim.AdvanceTo(new DateOnly(2026,12,31));
        var old = SupporterYearbook.ForCareer(world,Nikita);
        var closed = old.Wallet(2026)!;
        Assert.Equal(world.PersonalBalance(Nikita),closed.Closing);
        Assert.Equal(first.Opening,closed.Opening);
        Assert.Equal(closed.Closing,closed.Opening + closed.Change);
        Assert.Equal(closed.Receipts + first.Opening,old.Review(2026).Income);
        Assert.NotNull(closed.LargestReceipt);
        Assert.Equal(1,old.Review(2026).Publications);
        Assert.Equal(1,old.Review(2026).Visits);
        Assert.True(old.Review(2026).Contacts > 0);
        sim.AdvanceTo(new DateOnly(2027,1,1));
        sim.ChangePersonalEmployment(PersonalEmployment.PartTime);
        sim.AdvanceTo(new DateOnly(2028,1,4));
        var copy = CoastsLoad(world);
        var later = SupporterYearbook.ForCareer(copy,Nikita);
        Assert.Equal(closed,later.Wallet(2026));
        Assert.Equal(old.Review(2026),later.Review(2026));
        Assert.Equal(closed.Closing,later.Wallet(2027)!.Opening);
        Assert.Equal(later.Wallet(2027)!.Closing,later.Wallet(2028)!.Opening);
        Assert.Equal(copy.PersonalBalance(Nikita),later.Wallet(2028)!.Closing);
        Assert.False(later.Review(2026).FullYear);
        Assert.True(later.Review(2027).FullYear);
        Assert.False(later.Review(2028).FullYear);
        Assert.Null(later.Wallet(2025));
        if (Environment.GetEnvironmentVariable("TERRACE_QA_WALLET_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path = Path.Combine(folder,"career.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(copy,path,compress:true);
        }
        new CampaignSimulator(copy).SetPersonalMode(false);
        Assert.Null(SupporterYearbook.ForGroup(copy,owner).Wallet(2026));
    }
}
