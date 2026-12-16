using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static PaperDirectory PublicIndex(WorldState world) => new(world,world.SelectedOrganizationId!.Value);

    [Fact]
    public void Directory_only_shared_work_has_a_profile_and_only_the_author_can_pin()
    {
        var (world,sim,game)=ReportStart(true);
        var owner=world.SelectedOrganizationId!.Value;
        Assert.Empty(PublicIndex(world).Accounts);
        sim.AdvanceTo(game.Date);
        var draft=sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"Behind the goal.");
        var proof=PublicIndex(world);
        Assert.Equal(AccountKind.Club,Assert.Single(proof.Accounts).Key.Kind);
        Assert.Throws<InvalidOperationException>(()=>sim.FeatureColumn(draft.DraftId,true));
        sim.PublishDispatch(game.Id);
        Assert.Equal(proof.Accounts,PublicIndex(world).Accounts);
        var shared=sim.ShareDispatch(game.Id);
        var post=shared.Post!.Id;
        var state=PublicIndex(world);
        var key=new AccountKey(AccountKind.Author,Mikhail.Value);
        Assert.False(Assert.Single(state.Read(key,0)).Featured);
        var before=(world.IdentifierSequence,world.Transactions.Count,world.History.Count,world.Organizations[owner]);
        sim.FeatureColumn(post,true);
        Assert.Throws<InvalidOperationException>(()=>sim.FeatureColumn(post,true));
        Assert.Throws<InvalidOperationException>(()=>sim.FeatureColumn(draft.Result,false));
        Assert.False(Assert.Single(state.Read(key,0)).Featured);
        Assert.True(Assert.Single(PublicIndex(world).Read(key,0)).Featured);
        Assert.Equal(before,(world.IdentifierSequence,world.Transactions.Count,world.History.Count,world.Organizations[owner]));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>sim.FeatureColumn(post,false));
        sim.SetPersonalMode(true);
        sim.FeatureColumn(post,false);
        Assert.Null(CivicSave(world).Career!.FeaturedColumn);
        Assert.Null(sim.PublishedNewsItem(owner,post));
        Assert.NotNull(sim.PublishedNewsItem(owner,draft.Result));
        world.History[world.History.FindIndex(h=>h.Id==draft.Result)]=world.History.Single(h=>h.Id==draft.Result) with {RestrictedTo=[]};
        Assert.Empty(PublicIndex(world).Accounts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Directory_public_copy_and_private_meetings_keep_separate_scopes_on_reload(bool meet)
    {
        var (world,sim,fixture,letter)=SharedLetter();
        var report=sim.ClarifyDispatch(fixture.Id,"Before the whistle.");
        var answer=sim.AnswerReader(sim.ReaderChoices(fixture.Id)!,meet ? null : "Thanks, I agree.");
        sim.MuteReader(letter.Reader,true);
        sim.FeatureColumn(report.Post!.Id,true);
        var active=CivicSave(world);
        var index=PublicIndex(active);
        Assert.Equal(4,index.Accounts.Count);
        var author=Assert.Single(index.Read(new(AccountKind.Author,report.Reporter.Value),0));
        Assert.True(author.Featured);
        Assert.Equal(report.Post.Id,author.Post);
        Assert.Equal(report.Correction,author.Correction);
        Assert.Equal(report.Result,author.Source);
        Assert.Equal(report.Copy,author.Copy);
        Assert.Equal(answer.Copy,author.Answer?.Copy);
        Assert.Equal(meet,author.Answer==null);
        var reader=Assert.Single(index.Read(new(AccountKind.Reader,letter.Reader.Value),0));
        Assert.Equal(letter.Byline,reader.Byline);
        Assert.Equal(letter.Voice,reader.Voice);
        Assert.Equal(author.Post,reader.Post);
        Assert.Equal(author.Answer,reader.Answer);
        var paper=Assert.Single(index.Read(new(AccountKind.Newspaper,Guid.Empty,PressDesk.InTheEnd),0));
        Assert.Equal(author with {Featured=false},paper);
        Assert.Empty(index.Read(new(AccountKind.Newspaper,Guid.Empty,PressDesk.FinalScore),0));
        Assert.Empty(index.Read(new(AccountKind.Author,letter.Reader.Value),0));
        Assert.Equal(world.IdentifierSequence,active.IdentifierSequence);
    }

    [Fact]
    public void Directory_keeps_both_group_signatures_when_the_officer_is_replaced()
    {
        var (world,sim,owner,reply)=OfficialPressFixture();
        var signed=sim.PublishOfficialStatement(owner,reply.Signer,reply.Subject.Source);
        var next=world.Organizations[owner].Members.Keys.First(c=>c!=reply.Signer && sim.IsEligibleLeader(owner,c));
        sim.SetLeader(owner,next);
        sim.AdvanceTo(signed.Issued.AddDays(7));
        var decision=sim.OfficialPressOpportunities(owner).Single(p=>p.Subject.Subject==PressSubject.Succession);
        var second=sim.PublishOfficialStatement(owner,next,decision.Subject.Source);
        var loaded=CivicSave(world);
        var other=loaded.Organizations.Keys.First(id=>id!=owner);
        var index=new PaperDirectory(loaded,other);
        var rows=index.Read(new(AccountKind.Group,owner.Value),0);
        Assert.Equal(new[]{second,signed},rows.Select(r=>r.Statement));
        Assert.Equal(new[]{second.Byline,signed.Byline},rows.Select(r=>r.Byline));
        Assert.All(rows,r=>Assert.NotNull(new CampaignSimulator(loaded).PublishedNewsItem(other,r.Source)));
        Assert.Empty(index.Read(new(AccountKind.Group,other.Value),0));
    }

    [Fact]
    public void Directory_rejects_another_source_impossible_dates_missing_pin_and_downgrade()
    {
        var (world,sim,game,letter)=SharedLetter();
        var article=Assert.Single(world.Career!.Press!.Reports);
        sim.FeatureColumn(article.Post!.Id,true);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            string original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Source","Early","Late","Missing"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(105,j["FormatVersion"]!.GetValue<int>());
                var fan=j["PersonalCareer"]!;
                var pin=fan["FeaturedColumn"]!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=104;break;
                    case "Source":pin["Post"]!["Value"]=letter.Id.Value;break;
                    case "Early":pin["Since"]=game.Date.AddDays(-1).ToString("yyyy-MM-dd");break;
                    case "Late":pin["Since"]=world.CurrentDate.AddDays(1).ToString("yyyy-MM-dd");break;
                    default:fan["FeaturedColumn"]=null;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(7,50)]
    [InlineData(99,100)]
    public void Directory_club_pages_preserve_exact_results_across_long_careers(int seed,int years)
    {
        var world=CivicPilot.Create(seed);
        var sim=CampaignSimulator.ForLivePilot(world);
        var end=world.CurrentDate.AddYears(years);
        sim.AdvanceTo(end);
        var club=world.Organizations[world.SelectedOrganizationId!.Value].ClubId;
        var expected=world.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Result!=null &&
            (f.HomeClubId==club || f.AwayClubId==club)).Select(f=>f.Id).ToHashSet();
        Assert.True(expected.Count>PaperDirectory.PageSize);
        var copy=CivicSave(world);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var index=PublicIndex(copy);
        var key=new AccountKey(AccountKind.Club,club.Value);
        var account=index.Accounts.Single(a=>a.Key==key);
        Assert.Equal(expected.Count,account.Count);
        Assert.Empty(index.Read(key,-1));
        Assert.Empty(index.Read(key,int.MaxValue));
        var records=Enumerable.Range(0,(account.Count+PaperDirectory.PageSize-1)/PaperDirectory.PageSize)
            .SelectMany(page=>index.Read(key,page)).ToArray();
        watch.Stop();
        Console.WriteLine($"DIRECTORY {seed} years={years} rows={records.Length} history={copy.History.Count} fullReadMs={watch.Elapsed.TotalMilliseconds:F3}");
        Assert.Equal(expected.Count,records.Length);
        Assert.Equal(expected.Count,records.Select(r=>r.Source).Distinct().Count());
        Assert.True(expected.SetEquals(records.Select(r=>r.Match!.Id)));
        Assert.True(records.Select(r=>r.On).SequenceEqual(records.Select(r=>r.On).OrderDescending()));
        var volumes=index.Years(key);
        Assert.Equal(years,volumes.Count);
        Assert.Equal(records.Select(r=>r.On.Year).Distinct(),volumes.Select(v=>v.Year));
        Assert.Empty(index.Years(new(AccountKind.Group,Guid.Empty)));
        Assert.Empty(index.Read(key,0,1));
        foreach (var year in volumes)
        {
            var block=records.Where(r=>r.On.Year==year.Year).ToList();
            Assert.Equal(block.Count,year.Count);
            var results=block.Select(c=>c.Match!).Select(f=>f.HomeClubId==club ?
                (Us:f.Result!.Value.HomeGoals,Them:f.Result!.Value.AwayGoals) :
                (Us:f.Result!.Value.AwayGoals,Them:f.Result!.Value.HomeGoals)).ToArray();
            Assert.Equal(results.Count(r=>r.Us>r.Them),year.Won);
            Assert.Equal(results.Count(r=>r.Us<r.Them),year.Lost);
            Assert.Equal(results.Count(r=>r.Us==r.Them),year.Drawn);
            Assert.Equal(results.Sum(r=>r.Us),year.Scored);
            Assert.Equal(results.Sum(r=>r.Them),year.Conceded);
            var pages=(year.Count+PaperDirectory.PageSize-1)/PaperDirectory.PageSize;
            Assert.Equal(block,Enumerable.Range(0,pages).SelectMany(page=>index.Read(key,page,year.Year)));
            Assert.Empty(index.Read(key,pages,year.Year));
            Assert.Empty(index.Read(key,int.MaxValue,year.Year));
            Assert.Empty(index.Read(key,-1,year.Year));
        }
        if (years==100 && Environment.GetEnvironmentVariable("TERRACE_QA_CENTURY_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"century.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(copy,path,compress:true);
        }
        Assert.Equal(world.IdentifierSequence,copy.IdentifierSequence);
    }

    [Fact]
    public void Directory_year_respects_an_older_pin_and_keeps_corrections_with_the_author()
    {
        var world=CampaignFactory.CreateNewCampaign(15);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        var end=world.CurrentDate.AddYears(2);
        while (world.CurrentDate<end)
        {
            var game=sim.UpcomingPersonalFixtures().FirstOrDefault(f=>f.Date<end.AddDays(-3));
            if (game==null || game.Date.DayNumber-world.CurrentDate.DayNumber>7)
            {
                if (world.Career!.Health<78 && sim.PersonalActivityUnavailableReason(PersonalActionKind.Rest)==null)
                    sim.DoPersonalActivity(PersonalActionKind.Rest);
                sim.AdvanceTo(end.DayNumber-world.CurrentDate.DayNumber>7 ? world.CurrentDate.AddDays(7) : end);
                continue;
            }
            var offer=sim.PersonalTripOffers(game.Id).FirstOrDefault(o=>o.UnavailableReason==null);
            if (offer!=null) sim.BookPersonalTrip(game.Id,offer.Travel);
            sim.AdvanceTo(game.Date.AddDays(1));
            if (sim.PreviewDispatch(game.Id,PressDesk.InTheEnd).Block!=null || sim.PersonalFreeHours(world.CurrentDate)<3) continue;
            sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An account from the stands.");
            sim.PublishDispatch(game.Id);
            sim.ShareDispatch(game.Id);
            sim.AdvanceTo(game.Date.AddDays(2));
            if (sim.PersonalFreeHours(world.CurrentDate)>0)
                sim.ClarifyDispatch(game.Id,"A correction to my account.");
        }
        var articles=world.Career!.Press!.Reports;
        var pin=articles.First().Post!.Id;
        sim.FeatureColumn(pin,true);
        var restored=CivicSave(world);
        var index=PublicIndex(restored);
        var key=new AccountKey(AccountKind.Author,Nikita.Value);
        Assert.Equal(pin,index.Read(key,0)[0].Post);
        Assert.Equal(2,index.Years(key).Count);
        Assert.Contains(index.Years(key),y=>y.Corrections>0);
        foreach (var year in index.Years(key))
        {
            var events=articles.Where(a=>a.Post!.Day.Year==year.Year).OrderByDescending(a=>a.Post!.Id==pin)
                .ThenByDescending(a=>a.Post!.Day).ToArray();
            Assert.True(events.Length>PaperDirectory.PageSize);
            Assert.Equal(events.Length,year.Count);
            Assert.Equal(events.Count(a=>a.Correction!=null),year.Corrections);
            var volume=Enumerable.Range(0,1+(year.Count-1)/PaperDirectory.PageSize)
                .SelectMany(page=>index.Read(key,page,year.Year)).ToArray();
            Assert.Equal(events.Select(a=>a.Post!.Id),volume.Select(i=>i.Post!.Value));
            Assert.Equal(events.Select(a=>a.Correction),volume.Select(i=>i.Correction));
        }
    }
}
