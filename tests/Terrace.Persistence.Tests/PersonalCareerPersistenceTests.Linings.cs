using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ExhibitionShift()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var game = sim.UpcomingMatchdays(owner).First();
        var ids = new List<Guid>();
        sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        foreach (var name in new[]{"North rail","South rail","New cloth"})
        {
            var cloth = sim.CreateBanner(owner,new BannerSpecification(name,"NORTH",BannerMaterial.PaintedCloth,
                DesignColour.Red,DesignColour.White,2,1,Mikhail));
            if (ids.Count<2) sim.BookBanner(owner,cloth.Id,game.Id);
            ids.Add(cloth.Id.Value);
        }
        sim.AdvanceTo(game.Date);
        sim.OpenMuseumExhibition(owner,ids);
        sim.BeginPersonalCareer(Mikhail);
        sim.AdvanceTo(new DateOnly(2026,7,12));
        var visit = sim.AttendCitySession(sim.CityCalendar(owner).First());
        Assert.Equal(CityActivity.Exhibition,visit.Activity);
        Assert.Null(Assert.IsType<CityInvitation>(sim.CurrentCityInvitation()).Blocked);
        Assert.Equal(2,sim.ExhibitionTasks().Count);
        return world;
    }

    [Fact]
    public void Lining_one_shift_only_saves_labour_on_the_selected_cloth_after_closing()
    {
        var world = ExhibitionShift();
        MotionSlot(world,"visit");
        world = ReopenMotion(world);
        var sim = CampaignSimulator.ForLivePilot(world);
        var offers = sim.ExhibitionTasks();
        var pick = offers[1];
        var owner = pick.Work.Group;
        var cash = world.Organizations[owner].Cash;
        var payments = world.Transactions.Count;
        var note = sim.CutExhibitionLining(pick);
        Assert.Equal(pick.Work,RepairLining.Read(note));
        Assert.Equal(owner,Assert.Single(note.RestrictedTo!));
        Assert.DoesNotContain(Mikhail.Value,note.RelatedEntityIds);
        var duty = Assert.Single(world.Career!.Commitments.Where(c=>c.Kind==CareerCommitmentKind.HelpGroup));
        Assert.Equal(owner,duty.OrganizationId);
        Assert.Equal(payments,world.Transactions.Count);
        Assert.Empty(sim.ExhibitionTasks());
        var seq = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>sim.CutExhibitionLining(offers[0]));
        Assert.Equal(seq,world.IdentifierSequence);
        sim.SetPersonalMode(false);
        Assert.Empty(sim.ExhibitionTasks());
        Assert.Equal(BannerRestorationBlock.Exhibition,sim.PreviewBannerRestoration(owner,pick.Work.Item).Block);
        MotionSlot(world,"label");
        world = ReopenMotion(world);
        sim = CampaignSimulator.ForLivePilot(world);
        sim.CloseMuseumExhibition(owner,pick.Work.Exhibition);
        var other = sim.PreviewBannerRestoration(owner,offers[0].Work.Item);
        Assert.Null(other.Lining);
        Assert.Equal(offers[0].Price,other.Cost);
        var quote = sim.PreviewBannerRestoration(owner,pick.Work.Item);
        Assert.Equal(pick.Price-2,quote.Cost);
        Assert.Equal(note.Id,quote.Lining);
        Assert.Equal(cash,world.Organizations[owner].Cash);
        MotionSlot(world,"bench");
        var bill = Assert.Single(sim.RestoreBanner(owner,pick.Work.Item).Restorations);
        Assert.Equal(note.Id,bill.Lining);
        Assert.Equal(pick.After,bill.Cost);
        Assert.Equal(cash-pick.After,world.Organizations[owner].Cash);
        Assert.Equal(payments+1,world.Transactions.Count);
        Assert.Equal(BannerRestorationBlock.Intact,sim.PreviewBannerRestoration(owner,pick.Work.Item).Block);
        sim.OpenMuseumExhibition(owner,[pick.Work.Item.Value]);
        Assert.Equal(bill,Assert.Single(CampaignSimulator.ForLivePilot(ReopenMotion(world)).GetBanner(pick.Work.Item).Restorations));
        MotionSlot(world,"paid");

        foreach (var edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=316,
            j=>j["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()==RepairLining.Evidence)!["Description"]="different",
            j=>j["Banners"]!.AsArray().Single(b=>b!["Restorations"] is JsonArray {Count:1})!["Restorations"]![0]!["Lining"]=null
        }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,edit,317));
    }

    [Fact]
    public void Lining_another_visit_cannot_repeat_the_same_cut_and_a_new_show_cannot_claim_it()
    {
        var world = ExhibitionShift();
        var sim = CampaignSimulator.ForLivePilot(world);
        var first = sim.ExhibitionTasks()[0];
        var (owner,item,show,_) = first.Work;
        var source = sim.CutExhibitionLining(first);
        Assert.Null(sim.ExhibitionWorkOf(sim.GetBanner(item),show));
        Assert.Equal(item,sim.ClothWorkedAt(first.Shift.Visit)?.Id);
        var sunday=world.CurrentDate.AddDays(7);
        var busy=ReopenMotion(world);
        var squeezed=CampaignSimulator.ForLivePilot(busy);
        squeezed.AdvanceTo(sunday);
        squeezed.AttendCitySession(squeezed.PreviewCitySession(owner,CityActivity.Exhibition,sunday));
        Assert.NotNull(Assert.IsType<CityInvitation>(squeezed.CurrentCityInvitation()).Blocked);
        Assert.Empty(squeezed.ExhibitionTasks());
        MotionSlot(busy,"short-hours");
        sim.AdvanceTo(sunday.AddDays(-2));
        sim.DoPersonalActivity(PersonalActionKind.Family);
        sim.AdvanceTo(sunday);
        var repeat = sim.AttendCitySession(sim.PreviewCitySession(owner,CityActivity.Exhibition,world.CurrentDate));
        Assert.Equal(show.Value,repeat.Venue);
        Assert.Null(Assert.IsType<CityInvitation>(sim.CurrentCityInvitation()).Blocked);
        var another = Assert.Single(sim.ExhibitionTasks());
        MotionSlot(world,"second-sunday");
        Assert.NotEqual(item,another.Work.Item);
        sim.CutExhibitionLining(another);
        sim.SetPersonalMode(false);
        Assert.Null(sim.ClothWorkedAt(first.Shift.Visit));
        sim.CloseMuseumExhibition(owner,show);
        sim.RestoreBanner(owner,item);
        sim.OpenMuseumExhibition(owner,[item.Value,another.Work.Item.Value]);
        sim = CampaignSimulator.ForLivePilot(ReopenMotion(world));
        var later = sim.MuseumExhibitionsOf(owner).Last().Id;
        var old = Assert.IsType<LiningRecord>(sim.ExhibitionWorkOf(sim.GetBanner(item),show));
        Assert.Equal(source.Id,old.Source);
        Assert.False(old.Fits);
        Assert.Equal(first.After,old.Bill?.Cost);
        Assert.True(sim.ExhibitionWorkOf(sim.GetBanner(another.Work.Item),show)?.Fits);
        Assert.Null(sim.ExhibitionWorkOf(sim.GetBanner(item),later));
        Assert.Null(sim.ExhibitionWorkOf(sim.GetBanner(another.Work.Item),later));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void Lining_no_automatic_benefit_for_visiting_or_ordinary_help(bool? help)
    {
        var world = ExhibitionShift();
        var sim = CampaignSimulator.ForLivePilot(world);
        var pick = sim.ExhibitionTasks()[0];
        var work = pick.Work;
        if (help!=null) sim.AnswerCityInvitation(pick.Shift,help.Value);
        sim.SetPersonalMode(false);
        sim.CloseMuseumExhibition(work.Group,work.Exhibition);
        sim.SetPersonalMode(true);
        var before = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>sim.CutExhibitionLining(pick));
        Assert.Equal(before,world.IdentifierSequence);
        sim.SetPersonalMode(false);
        Assert.Equal(pick.Price,sim.PreviewBannerRestoration(work.Group,work.Item).Cost);
        Assert.Null(Assert.Single(sim.RestoreBanner(work.Group,work.Item).Restorations).Lining);
        Assert.DoesNotContain(ReopenMotion(world).History,h=>h.Type==RepairLining.Evidence);
    }

    [Fact]
    public void Lining_next_actual_display_invalidates_preparation_and_cannot_be_reused()
    {
        var world = ExhibitionShift();
        var sim = CampaignSimulator.ForLivePilot(world);
        var pick = sim.ExhibitionTasks()[0];
        var (owner,item,show,_) = pick.Work;
        sim.CutExhibitionLining(pick);
        sim.SetPersonalMode(false);
        sim.CloseMuseumExhibition(owner,show);
        var away = sim.UpcomingMatchdays(owner).First();
        sim.ConfirmMatchdayPlan(owner,away.Id,MatchdayPlanCatalog.AwayRail);
        sim.BookBanner(owner,item,away.Id);
        sim.AdvanceTo(away.Date);
        var cloth = sim.GetBanner(item);
        Assert.Equal(2,cloth.Appearances.Count);
        var quote = sim.PreviewBannerRestoration(owner,item);
        Assert.Null(quote.Lining);
        Assert.Equal(RepairLining.Price(cloth.Cost,cloth.Condition),quote.Cost);
        Assert.Null(Assert.Single(sim.RestoreBanner(owner,item).Restorations).Lining);
        ReopenMotion(world);
    }
}
