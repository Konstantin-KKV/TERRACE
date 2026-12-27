using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Regional_honours_follow_paid_days_and_reopen_the_previous_title_after_reload()
    {
        var g = CircuitStarts.Options(true).Where(c => c.Region.Name == "Calandra Coast")
            .OrderByDescending(c => c.Members).First().Group;
        var w = CircuitStarts.Create(99,true,g);
        var sim = CampaignSimulator.ForLivePilot(w);
        foreach (var year in new[] { 2026, 2027 })
        {
            for (int count = 0; count < 3; count++)
            {
                sim.AdvanceTo(w.CurrentDate.AddDays(32));
                var day = Enumerable.Range(2,20).Select(n => w.CurrentDate.AddDays(n))
                    .First(d => sim.PreviewCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,d)
                        .Funding.Any(f => f.UnavailableReason == null));
                sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
                Assert.DoesNotContain(SupporterYearbook.ForGroup(w,g).Edition(year,HonoursScope.Regional),
                    n => n.Category == Distinction.Reliability && n.Group == g);
                sim.AdvanceTo(day);
            }
            var open = SupporterYearbook.ForGroup(w,g);
            Assert.NotNull(open.Region);
            Assert.Equal("Серрандия",open.CountryRu);
            Assert.Contains(HonoursScope.Regional,open.Scopes);
            var run = Assert.Single(open.Edition(year,HonoursScope.Regional),
                n => n.Category == Distinction.Reliability && n.Group == g);
            Assert.False(run.Awarded);
            Assert.Equal(3,run.Merit);
            Assert.Equal(3,open.Review(year).Projects);
            sim.AdvanceTo(new DateOnly(year+1,1,1));
        }
        var first = w.CommunityEvents.First(p => p.OrganizationId == g);
        w = CoastsLoad(w);
        var book = SupporterYearbook.ForGroup(w,g);
        foreach (var tier in new[] { HonoursScope.Local, HonoursScope.Regional, HonoursScope.National })
        {
            var last = book.Edition(2027,tier).Single(n => n.Category == Distinction.Reliability && n.Group == g);
            Assert.True(last.Awarded);
            Assert.Equal(1,last.PreviousWins);
            Assert.Equal(new[]{2026},book.PriorTitles(2027,tier,last));
            Assert.Contains(book.Edition(2026,tier).Single(n => n.Category == last.Category && n.Group == g)
                .Evidence,c => c.Source == first.Outcome!.HistoryId);
        }
        var international = book.Edition(2027,HonoursScope.International);
        Assert.Contains(international,n => n.Category == Distinction.Community && n.Group == g && n.Awarded);
        Assert.Contains(international,n => n.Category == Distinction.Reliability && n.Group == g && !n.Awarded);
        Assert.DoesNotContain(international,n => n.Category == Distinction.Reliability && n.Awarded);
        var region = book.Edition(2026,HonoursScope.Regional);
        var home = book.PublicHighlight(2027,false)!;
        var peer = book.PublicHighlight(2027,true)!;
        Assert.Equal(g,home.Group);
        Assert.Equal(Distinction.Reliability,home.Category);
        Assert.NotEqual(w.Organizations[g].ClubId,w.Organizations[peer.Group].ClubId);
        Assert.Contains(peer,book.Edition(2027,HonoursScope.Regional));
        Assert.All(new[] {home,peer}, clip => Assert.Null(w.History.Single(e => e.Id == clip.Evidence[0].Source).RestrictedTo));
        Assert.True(book.Review(2026).RegionProjects < book.Review(2026).CountryProjects);
        Assert.All(region,n => {
            Assert.Null(n.Contributor);
            var venue = w.Clubs[w.Organizations[n.Group].ClubId].HomeVenueId!.Value;
            Assert.Equal(book.Region!.Id,w.RegionFor(w.Venues[venue].CityId)!.Id);
        });
        Assert.Equal(region.SelectMany(n => n.Evidence).DistinctBy(p => p.Source).Count(),book.Review(2026).RegionProjects);
        if (Environment.GetEnvironmentVariable("TERRACE_QA_HONOURS_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path = Path.Combine(folder,"region.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:true);
        }
        var index = w.Transactions.FindIndex(x => x.Id == first.TransactionId);
        w.Transactions[index] = w.Transactions[index] with { Amount = -1m };
        var incomplete = SupporterYearbook.ForGroup(w,g);
        Assert.DoesNotContain(incomplete.Edition(2026,HonoursScope.Regional),
            n => n.Category == Distinction.Reliability && n.Group == g);
        Assert.Equal(0,incomplete.Edition(2027,HonoursScope.Regional)
            .Single(n => n.Category == Distinction.Reliability && n.Group == g).PreviousWins);
    }

    [Fact]
    public void Regional_honours_do_not_duplicate_a_national_circuit()
    {
        var g = FleetbogenPress.Group(247);
        var book = SupporterYearbook.ForGroup(PrintedInHamburg(247),g);
        Assert.DoesNotContain(HonoursScope.Regional,book.Scopes);
        Assert.Contains(HonoursScope.National,book.Scopes);
    }

    [Fact]
    public void Regional_honours_require_a_real_region_and_every_meeting_to_be_staffed()
    {
        var w = CampaignFactory.CreateNewCampaign();
        var g = w.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(w);
        void Hold(CommunityEventKind kind,CommunityEventScale scale)
        {
            var date = Enumerable.Range(6,15).Select(n => w.CurrentDate.AddDays(n))
                .First(d => sim.PreviewCommunityEvent(g,kind,scale,d).Funding.Any(f => f.UnavailableReason == null));
            sim.ScheduleCommunityEvent(g,kind,scale,date,null);
            sim.AdvanceTo(date);
        }
        for (int i=0;i<3;i++)
        {
            sim.AdvanceTo(w.CurrentDate.AddDays(32));
            Hold(CommunityEventKind.Culture,CommunityEventScale.Local);
        }
        var full = SupporterYearbook.ForGroup(w,g);
        Assert.DoesNotContain(HonoursScope.Regional,full.Scopes);
        Assert.Contains(full.Edition(2026,HonoursScope.Local),n => n.Category == Distinction.Reliability);
        Hold(CommunityEventKind.Tournament,CommunityEventScale.Open);
        Assert.Equal(CommunityEventResult.Understaffed,w.CommunityEvents.Last().Outcome!.Result);
        var missed = SupporterYearbook.ForGroup(w,g);
        Assert.DoesNotContain(missed.Edition(2026,HonoursScope.Local),n => n.Category == Distinction.Reliability);
        Assert.Equal(3,missed.Review(2026).Projects);
    }
}
