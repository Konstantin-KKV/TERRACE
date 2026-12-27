using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Sandbox_paper_records_only_its_completed_public_rounds_with_a_stable_editor(int chair)
    {
        var initial = SandboxFactory.Example().Upgrade();
        var title = new LocalPublication("North Lock Bulletin","Вестник шлюза",chair);
        var league = initial.Countries[0] with { Publication=title };
        var pack = initial with { Countries=[league,initial.Countries[1]] };
        var project = SupporterSandbox.Read(pack.Export());
        var other = new OrganizationId(project.Countries[1].Key("group",2));
        var world = SandboxFactory.Create(project,99);
        var id = world.SelectedOrganizationId!.Value;
        Assert.Empty(LeaguePaper.Read(world,id)!.Editions);
        Assert.Null(LeaguePaper.Read(world,other));
        var sim = CampaignSimulator.ForLivePilot(world);
        var editor = new ClubId(league.Key("club",chair));
        var opener = world.Fixtures.Where(f => f.HomeClubId == editor || f.AwayClubId == editor).Min(f => f.Date);
        sim.AdvanceTo(opener);
        var paper = LeaguePaper.Read(world,id)!;
        var first = Assert.Single(paper.Editions);
        Assert.Equal(league.Key("publication"),paper.Id);
        Assert.Equal(league.Key("partner",chair),paper.Editor.Value);
        Assert.Equal(title,paper.Title);
        Assert.Equal(1,first.Round);
        Assert.Equal(opener,first.Published);
        Assert.Contains(editor,new[] {first.Lead.Match.HomeClubId,first.Lead.Match.AwayClubId});
        Assert.NotEqual(first.Lead.Record,first.Other.Record);
        sim.AdvanceTo(new DateOnly(2028,12,30));
        var copy = CoastsLoad(world);
        var file = LeaguePaper.Read(copy,id)!;
        Assert.Equal(18,file.Editions.Count);
        Assert.Equal(first,file.Editions.Last());
        Assert.Equal(36,file.Editions.SelectMany(i=>new[]{i.Lead.Record,i.Other.Record}).Distinct().Count());
        if (Environment.GetEnvironmentVariable("TERRACE_QA_NEWSROOM_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var slot = Path.Combine(folder,"league-"+chair+".json.gz");
            Assert.False(File.Exists(slot));
            new JsonCampaignStore().Save(copy,slot,compress:true);
        }
        var index = copy.History.FindIndex(h => h.Id == first.Other.Record);
        var original = copy.History[index];
        copy.History[index] = original with { RestrictedTo = [other] };
        Assert.DoesNotContain(LeaguePaper.Read(copy,id)!.Editions,e => e.Season == first.Season && e.Round == 1);
        copy.History[index] = original with { RelatedEntityIds = original.RelatedEntityIds.Reverse().ToArray() };
        Assert.Equal(17,LeaguePaper.Read(copy,id)!.Editions.Count);
    }

    [Fact]
    public void Sandbox_paper_rejects_bad_names_editor_cross_links_and_duplicate_outlets()
    {
        var legacy = SandboxFactory.Example();
        var start = legacy.Upgrade();
        var press = new LocalPublication("Market Herald","Рынок",2);
        foreach (var bad in new[] { press with {English=""},press with {Russian="[test]"},
            press with {EditorEnd=0}, press with {EditorEnd=5} })
            Assert.Throws<InvalidDataException>(() =>
                (start with { Countries=[start.Countries[0] with { Publication=bad }] }).Validate());
        Assert.Throws<InvalidDataException>(() => (legacy with { Countries=[legacy.Countries[0] with { Publication=press }] }).Validate());
        var first = start.SingleLeague(9001,1) with { Countries=[start.Countries[0] with { Publication=press }] };
        var next = start.SingleLeague(9002,1) with { Countries=[start.Countries[1] with { Publication=press }] };
        Assert.Throws<InvalidDataException>(() => first.WithLeague(next));
        Assert.Equal(first.Export(),SupporterSandbox.Read(first.Export()).Export());
    }
}
