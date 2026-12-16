using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Yearbook_uses_completed_work_not_paid_plans_and_reconstructs_honours_on_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var home = sim.UpcomingMatchdays(owner).First();
        var away = sim.UpcomingMatchdays(owner).Skip(1).First();
        sim.ConfirmMatchdayPlan(owner,home.Id,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmMatchdayPlan(owner,away.Id,MatchdayPlanCatalog.AwayRail);
        var song = sim.PrepareChant(owner,home.Id,ChantCatalog.NorthBankPulse);
        sim.ConfirmChoreography(owner,home.Id,ChoreographyCatalog.CoordinatedFlags);
        var first = SupporterYearbook.ForGroup(world,owner);
        Assert.Empty(first.Edition(2026,HonoursScope.Local));
        Assert.Equal(0,first.Review(2026).Visits);
        sim.AdvanceTo(away.Date);
        var nomination = SupporterYearbook.ForGroup(world,owner);
        var pending = nomination.Edition(2026,HonoursScope.Local);
        Assert.Equal(2,pending.Count);
        Assert.All(pending,c => Assert.False(c.Awarded));
        Assert.Equal(2,nomination.Review(2026).Projects);
        var proof = world.ChantPlans.Single(c => c.Id == song.Id).Outcome!.HistoryId;
        Assert.Equal(proof,Assert.Single(pending.Single(c => c.Category == Distinction.Voices).Evidence).Source);
        sim.AdvanceTo(new DateOnly(2027,1,1));
        var state = (world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        var result = SupporterYearbook.ForGroup(world,owner);
        var summary = result.Review(2026);
        Assert.False(summary.FullYear);
        Assert.Equal((2,1),(summary.Visits,summary.Away));
        Assert.Equal(2,summary.ClubProjects);
        Assert.Equal(2,summary.LocalProjects);
        Assert.True(summary.Expenses >= 250m);
        Assert.Empty(result.Edition(2027,HonoursScope.Local));
        Assert.All(result.Edition(2026,HonoursScope.International),c => Assert.False(c.Awarded));
        Assert.All(result.Edition(2026,HonoursScope.National),c =>
        {
            Assert.True(c.Awarded);
            Assert.Null(c.Contributor);
            Assert.NotNull(sim.PublishedNewsItem(owner,c.Evidence[0].Source));
        });
        var members = result.Edition(2026,HonoursScope.Members);
        Assert.Equal(2,members.Count(c => c.Awarded && c.Category == Distinction.Service && c.Evidence.Count == 2));
        Assert.Contains(members,c => c.Awarded && c.Category == Distinction.Travel);
        Assert.Equal(state,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var resumed = new CampaignSimulator(active);
            var day = Enumerable.Range(2,20).Select(n => active.CurrentDate.AddDays(n))
                .First(d => resumed.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,d)
                    .Funding.Any(f => f.UnavailableReason == null));
            resumed.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
            resumed.AdvanceTo(day);
            var updated = SupporterYearbook.ForGroup(active,owner);
            Assert.Equal(summary,updated.Review(2026));
            Assert.Contains(updated.Edition(2027,HonoursScope.National),c => c.Category == Distinction.Community && !c.Awarded);
            Assert.Equal(proof,updated.Edition(2026,HonoursScope.National).Single(c => c.Category == Distinction.Voices).Evidence[0].Source);
        });
    }

    [Fact]
    public void Yearbook_compares_a_paid_byline_and_its_original_receipts_only_in_the_authors_journal()
    {
        var (world,sim,game) = ReportStart(false);
        var owner = world.SelectedOrganizationId!.Value;
        sim.AdvanceTo(game.Date.AddDays(1));
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"Private notes");
        Assert.Equal(0,SupporterYearbook.ForCareer(world,Nikita).Review(2026).Publications);
        sim.PublishDispatch(game.Id);
        var book = SupporterYearbook.ForCareer(world,Nikita);
        var review = book.Review(2026);
        Assert.Equal(world.PersonalBalance(Nikita),review.Income - review.Expenses);
        Assert.Equal((1,1),(review.Visits,review.Publications));
        Assert.Empty(book.Edition(2026,HonoursScope.Members));
        Assert.Throws<InvalidOperationException>(() => SupporterYearbook.ForCareer(world,Mikhail));
        Assert.Throws<InvalidOperationException>(() => SupporterYearbook.ForGroup(world,owner));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => SupporterYearbook.ForCareer(world,Nikita));
        var group = SupporterYearbook.ForGroup(world,owner);
        Assert.Equal(0,group.Review(2026).Publications);
        Assert.Empty(group.Edition(2026,HonoursScope.Local));
        Assert.Throws<ArgumentOutOfRangeException>(() => group.Review(2025));
    }

    [Fact]
    public void Yearbook_tied_small_and_large_groups_keep_equal_credit_and_later_editions_remember_repeat_winners()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var other = world.Organizations.Values.First(c => c.ClubId == world.Organizations[owner].ClubId && c.Id != owner).Id;
        var team = world.Organizations[other];
        foreach (var id in world.Characters.Values.Where(c => c.ClubAffinity == team.ClubId &&
                     !world.Organizations.Values.Any(g => g.Members.ContainsKey(c.Id))).Take(2).Select(c => c.Id))
            team.Members.Add(id,MembershipStatus.RegularMember);
        Assert.True(team.Members.Count > world.Organizations[owner].Members.Count);
        foreach (int year in new[] { 2026,2027 })
        {
            foreach (var org in new[] { other,owner })
            {
                world.SelectOrganization(org);
                var day = Enumerable.Range(2,20).Select(n => world.CurrentDate.AddDays(n))
                    .First(d => sim.PreviewCommunityEvent(org,CommunityEventKind.Culture,CommunityEventScale.Local,d)
                        .Funding.Any(f => f.UnavailableReason == null));
                sim.ScheduleCommunityEvent(org,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
            }
            sim.AdvanceTo(new DateOnly(year + 1,1,1));
            var book = SupporterYearbook.ForGroup(world,owner);
            var result = book.Edition(year,HonoursScope.National).Where(n => n.Category == Distinction.Community).ToList();
            Assert.Equal(2,result.Count);
            Assert.All(result,n => { Assert.True(n.Awarded); Assert.Equal(year - 2026,n.PreviousWins); });
        }
        var copy = world.CommunityEvents.First();
        var history = world.History.FindIndex(h => h.Id == copy.Outcome!.HistoryId);
        world.History[history] = world.History[history] with { RestrictedTo = [other] };
        Assert.DoesNotContain(SupporterYearbook.ForGroup(world,owner).Edition(2026,HonoursScope.Local),
            n => n.Evidence.Any(e => e.Source == copy.Outcome!.HistoryId));
    }

    [Fact]
    public void Yearbook_credits_a_signed_issue_only_after_an_independent_reader_receives_a_copy()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var editor = world.Organizations[owner].LeaderId!.Value;
        var handout = sim.FanzineHandouts(owner).First();
        var named = sim.PublishFanzine(owner,"Match notes","Reporting from the terrace.",20,editor);
        Assert.Empty(SupporterYearbook.ForGroup(world,owner).Edition(2026,HonoursScope.Members));
        sim.ConfirmMatchdayPlan(owner,handout.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(handout.Date);
        var other = world.Organizations.Keys.Single(id => id != owner);
        var book = SupporterYearbook.ForGroup(world,owner);
        var row = Assert.Single(book.Edition(2026,HonoursScope.Members));
        Assert.Equal(Distinction.Editor,row.Category);
        Assert.Equal(editor,row.Contributor);
        Assert.Equal(named.Title,Assert.Single(row.Evidence).Title);
        Assert.NotEmpty(world.CirculationOf(named)!.Readers);
        Assert.Empty(book.Edition(2026,HonoursScope.National));
        world.SelectOrganization(other);
        Assert.Empty(SupporterYearbook.ForGroup(world,other).Edition(2026,HonoursScope.Members));
        Assert.Throws<InvalidOperationException>(() => SupporterYearbook.ForGroup(world,owner));
    }

    [Fact]
    public void Yearbook_international_recognition_requires_actual_work_in_two_countries()
    {
        var world = NorthernCircuitCampaign.Create();
        var sim = new CampaignSimulator(world);
        var home = InternationalExchangeCatalogue.NorthStandCollective;
        var other = PilotWorldGeography.NorthportAssembly;
        foreach (var owner in new[] { home,other })
        {
            world.SelectOrganization(owner);
            var day = Enumerable.Range(2,20).Select(n => world.CurrentDate.AddDays(n))
                .First(d => sim.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,d)
                    .Funding.Any(f => f.UnavailableReason == null));
            sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        }
        sim.AdvanceTo(new DateOnly(2027,1,1));
        var book = SupporterYearbook.ForGroup(world,other);
        var local = Assert.Single(book.Edition(2026,HonoursScope.National));
        Assert.Equal(other,local.Group);
        var awards = book.Edition(2026,HonoursScope.International);
        Assert.Equal(2,awards.Count);
        Assert.All(awards,c => Assert.True(c.Awarded && c.Contributor == null));
    }

    [Fact]
    public void Yearbook_credits_a_reply_in_the_new_year_without_rewriting_the_old_post()
    {
        var (world,sim,game) = ReportStart(true);
        sim.AdvanceTo(game.Date);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"We stayed behind.");
        sim.PublishDispatch(game.Id);
        Assert.Null(SupporterYearbook.ForCareer(world,Mikhail).Correspondence(2026));
        sim.AdvanceTo(new DateOnly(2026,12,31));
        var shared = sim.ShareDispatch(game.Id);
        var previous = SupporterYearbook.ForCareer(world,Mikhail).Correspondence(2026)!;
        Assert.Equal((1,0,shared.Post!.Id),(previous.Shared,previous.Letters,previous.Source!.Value));
        sim.AdvanceTo(new DateOnly(2027,1,1));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var book = SupporterYearbook.ForCareer(active,Mikhail);
            Assert.Equal(previous,book.Correspondence(2026));
            var january = book.Correspondence(2027)!;
            Assert.Equal((0,1,game.Id),(january.Shared,january.Letters,january.Highlight!.Value));
            Assert.Equal(Assert.Single(active.History.Where(h => h.Type == PressBook.Replied)).Id,january.Source);
            sim.SetPersonalMode(false);
            Assert.Null(SupporterYearbook.ForGroup(world,world.SelectedOrganizationId!.Value).Correspondence(2027));
        });
    }

    [Fact]
    public void Yearbook_compares_real_copies_delivered_without_converting_the_print_order_into_readers()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Mikhail);
        sim.SetPersonalMode(false);
        var game = sim.FanzineHandouts(owner).First();
        var issue = sim.PublishFanzine(owner,"Match notes","Reporting from the terrace.",100,Mikhail);
        sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.SetPersonalMode(true);
        Assert.Null(SupporterYearbook.ForCareer(world,Mikhail).Correspondence(2026));
        sim.AdvanceTo(game.Date);
        var summary = SupporterYearbook.ForCareer(world,Mikhail).Correspondence(2026)!;
        Assert.Equal(issue.Id,summary.Issue);
        Assert.Equal(1,summary.Readers);
        Assert.Equal(1,summary.HandedOut);
        Assert.Null(summary.Highlight);
    }

    [Fact]
    public void AnnualSales_show_paid_copies_even_after_credit_is_hidden_but_never_mix_private_accounts()
    {
        var (world,sim,terms)=JointCoverTests.FirstIssue();
        var order=sim.OrderPublication(terms.Fixture,8,3,joint:true);
        IssueSales? Review()=>SupporterYearbook.ForCareer(world,terms.Artist).IndependentSales(2026);
        Assert.Null(Review());
        sim.AdvanceTo(order.Due!.Value);
        var book=world.Career!.Press!;
        var sold=book.Publication!.Last();
        var post=book.Reports.Single().Post!.Id;
        var annual=Review()!;
        Assert.Equal((8,8,8,1,1,sold.Id),(annual.Copies,annual.JointCopies,annual.Best,annual.Issues,annual.Tied,annual.Receipt));
        sim.ListCover(post,sold.Id,true);
        Assert.Equal(annual,Review());
        sim.ListCover(post,sold.Id,false);
        sim.ManagePublication(PrintAction.Draw);
        Assert.Equal(annual,Review());
        sim.SetPersonalMode(false);
        Assert.Null(SupporterYearbook.ForGroup(world,terms.Client).IndependentSales(2026));
        sim.SetPersonalMode(true);
        sim.AdvanceTo(new DateOnly(2027,1,2));
        var active=CivicSave(world);
        var journal=SupporterYearbook.ForCareer(active,terms.Artist);
        Assert.Equal(annual,journal.IndependentSales(2026));
        Assert.Null(journal.IndependentSales(2027));
    }

    [Fact]
    public void AnnualSales_ignore_cancelled_orders_and_sales_lacking_an_exact_receipt()
    {
        var (world,sim,game)=IndependentPressStart();
        var order=sim.OrderPublication(game.Id,8,3);
        var cancelled=CivicSave(world);
        new CampaignSimulator(cancelled).ManagePublication(PrintAction.Close);
        Assert.Null(SupporterYearbook.ForCareer(cancelled,Mikhail).IndependentSales(2026));
        sim.AdvanceTo(order.Due!.Value);
        var sale=world.Career!.Press!.Publication!.Last();
        int at=world.History.FindIndex(h=>h.Id==sale.Id);
        var record=world.History[at];
        Assert.NotNull(SupporterYearbook.ForCareer(world,Mikhail).IndependentSales(2026));
        foreach (var replacement in new[]{record with {Description="extra sales"},record with {RestrictedTo=null},
                     record with {RelatedEntityIds=Array.Empty<Guid>()},record with {Date=order.Day}})
        {
            world.History[at]=replacement;
            Assert.Null(SupporterYearbook.ForCareer(world,Mikhail).IndependentSales(2026));
        }
    }

    [Theory]
    [InlineData(4,1)]
    [InlineData(3,2)]
    public void AnnualSales_combine_only_units_actually_sold_in_both_batches_of_one_issue(int price,int batches)
    {
        var (world,sim,game)=IndependentPressStart();
        var order=sim.OrderPublication(game.Id,40,price);
        sim.AdvanceTo(order.Due!.Value);
        var lowered=sim.ManagePublication(PrintAction.Markdown);
        sim.AdvanceTo(lowered.Due!.Value);
        var sales=world.Career!.Press!.Publication!.Where(e=>e.Sold>0).ToArray();
        Assert.Equal(batches,sales.Length);
        Assert.Equal(2,world.Career.Press.Publication!.Count(e=>e.Action is PrintAction.OpeningSale or PrintAction.LastSale));
        var summary=SupporterYearbook.ForCareer(world,Mikhail).IndependentSales(2026)!;
        Assert.Equal((1,sales.Sum(r=>r.Sold),sales.Last().Id),(summary.Issues,summary.Best,summary.Receipt));
        Assert.InRange(summary.Copies,1,39);
    }
}
