using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_witness_record_changes_local_trust_and_reading_order_without_changing_the_match(bool clarify)
    {
        var (world,sim,home,report) = DisputedDispatch(newspaper:true);
        var owner=world.SelectedOrganizationId!.Value;
        var away=world.Organizations.Keys.First(id=>id!=owner);
        var result=world.Fixtures.Single(f=>f.Id==home.Id).Result;
        var witness=report.Post!.Reply!;
        Assert.NotNull(witness.Question);
        if (clarify) sim.ClarifyDispatch(home.Id,"Two in our row raised the cards. The design required four.");
        var first = new DateOnly(2026,8,1);
        sim.AdvanceTo(first);
        var issue=world.Wire!.Issues.Single(i=>i.Scope==WireScope.Independent);
        Assert.Equal(report.Post.Id,issue.Credits!.Letter!.Post);
        var rating=sim.AssessPaper(owner,issue)!;
        Assert.Equal(clarify ? 3 : -8,rating.Adjustment);
        Assert.Equal(clarify ? 1 : -3,sim.AssessPaper(away,issue)!.Adjustment);
        Assert.Equal(witness.Question!.Source,rating.Current!.Evidence);
        Assert.Equal(clarify,rating.Current.Addressed!=null);
        Assert.Equal(clarify,sim.RecommendedPapers(owner)[0].Scope==WireScope.Independent);
        Assert.Null(sim.AssessPaper(owner,issue with {Readers=0}));
        Assert.Null(sim.AssessPaper(default,issue));
        var after=CivicSave(world);
        var play=new CampaignSimulator(after);
        Assert.Equal(rating,play.AssessPaper(owner,issue));
        play.AdvanceTo(first.AddMonths(1));
        var second=after.Wire!.Issues.Single(i=>i.Scope==WireScope.Independent && i.Number==2);
        Assert.Equal(rating.Adjustment,play.AssessPaper(owner,second)!.Adjustment);
        Assert.Null(play.AssessPaper(owner,second)!.Current);
        Assert.Equal(rating,play.AssessPaper(owner,issue));
        play.SetWireSubscription(WireScope.Independent,false);
        Assert.DoesNotContain(play.RecommendedPapers(owner),i=>i.Scope==WireScope.Independent);
        Assert.Equal(result,after.Fixtures.Single(f=>f.Id==home.Id).Result);
        Assert.Equal(rating,play.AssessPaper(owner,issue));
    }

    private static (WorldState World,CampaignSimulator Play,Fixture Home,Dispatch Report)
        DisputedDispatch(bool early=false, PressDesk desk=PressDesk.InTheEnd, bool newspaper=false)
    {
        var (world,sim,home)=ReportStart(true);
        if (newspaper) { sim.StartWire(); sim.OpenNewsrooms(); }
        var group=world.SelectedOrganizationId!.Value;
        sim.SetPersonalMode(false);
        sim.ConfirmChoreography(group,home.Id,ChoreographyCatalog.CardStripes);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(home.Date);
        sim.DraftDispatch(home.Id,desk,"My account from behind the goal.");
        sim.PublishDispatch(home.Id);
        sim.ShareDispatch(home.Id);
        if (early) sim.ClarifyDispatch(home.Id,"The cards only covered a few seats.");
        sim.AdvanceTo(home.Date.AddDays(1));
        return (world,sim,home,Assert.Single(world.Career!.Press!.Reports));
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void WitnessQuestion_only_pauses_this_writer_and_only_without_a_sourced_correction(bool clarify,bool additional)
    {
        var (world,sim,home,report)=DisputedDispatch();
        var letter=report.Post!.Reply!;
        var question=Assert.IsType<StandQuestion>(letter.Question);
        var display=Assert.Single(world.Choreographies).Outcome!;
        Assert.Contains(letter.Reader,display.OrganizerParticipants);
        Assert.Equal(WitnessFocus.Pattern,question.Focus);
        Assert.Equal(display.HistoryId,question.Source.Source);
        Assert.Equal((2,4,false),(question.Source.Participants,question.Source.Needed,question.Source.Completed));
        var relations=world.Relationships.ToArray();
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var fees=world.Transactions.ToArray();
        sim.ReactToReader(sim.ReaderChoices(home.Id)!,ReaderReaction.Thanks);
        if (clarify) sim.ClarifyDispatch(home.Id,"Two in our row raised the cards. The design required four.");
        Assert.Equal(hours-(clarify ? 1 : 0),sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(fees,world.Transactions);
        Assert.Equal(relations,world.Relationships);
        var group=world.SelectedOrganizationId!.Value;
        var away=sim.UpcomingPersonalFixtures().First();
        var other=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"));
        sim.SetPersonalMode(false);
        if (additional) sim.RecruitMember(group,other);
        sim.ConfirmMatchdayPlan(group,away.Id,MatchdayPlanCatalog.AwayRail);
        sim.SetPersonalMode(true);
        sim.BookPersonalTrip(away.Id,sim.PersonalTripOffers(away.Id).First(o=>o.UnavailableReason==null).Travel);
        var loaded=CivicSave(world);
        var entry=Assert.Single(PublicIndex(loaded).Read(new(AccountKind.Reader,letter.Reader.Value),0));
        Assert.Equal(question,entry.Question);
        Assert.Equal(clarify,entry.Correction!=null);
        var replay=new CampaignSimulator(loaded);
        replay.AdvanceTo(away.Date.AddDays(1));
        Assert.Contains(loaded.PassportStamps,s=>s.FixtureId==away.Id && s.CharacterId==letter.Reader);
        replay.DraftDispatch(away.Id,PressDesk.InTheEnd,"An away report from the second match.");
        replay.PublishDispatch(away.Id);
        replay.ShareDispatch(away.Id);
        replay.AdvanceTo(away.Date.AddDays(2));
        var final=CivicSave(loaded);
        var copy=final.Career!.Press!.Reports.Single(r=>r.Fixture==away.Id);
        Assert.Equal(clarify ? letter.Reader : additional ? other : (CharacterId?)null,copy.Post!.Reply?.Reader);
        var first=final.Career.Press.Reports.Single(r=>r.Fixture==home.Id);
        Assert.Equal(report,first with {Correction=null});
        Assert.Equal(question.Source,new OfficialPressFile(final).Find(display.HistoryId));
        if (clarify)
        {
            var proof=final.History.Single(h=>h.Id==first.Correction!.Id);
            Assert.Contains(letter.Id.Value,proof.RelatedEntityIds);
            Assert.Contains(display.HistoryId.Value,proof.RelatedEntityIds);
        }
        Console.WriteLine($"WITNESS_RETURN correction={clarify} third={additional} away={copy.Score} letter={copy.Post.Reply?.Byline}");
    }

    [Fact]
    public void WitnessQuestion_only_follows_an_unexplained_public_shortfall_in_the_stand_column()
    {
        var (world,_,_,report)=DisputedDispatch();
        var letter=report.Post!.Reply!;
        var reader=world.Characters[letter.Reader];
        Assert.Null(StandQuestion.Ask(world,report,world.Characters[Nikita],letter.Day));
        var limit=letter.Question!.Deadline;
        Assert.False(letter.Question.Paused(limit));
        Assert.True(letter.Question.Paused(limit.AddDays(1)));
        Assert.True(letter.Question.Paused(limit.AddDays(42)));
        Assert.False(letter.Question.Paused(limit.AddDays(43)));
        Assert.Null(StandQuestion.Ask(world,report,reader,limit.AddDays(1)));
        var i=world.History.FindIndex(h=>h.Id==letter.Question.Source.Source);
        world.History[i]=world.History[i] with {RestrictedTo=[]};
        Assert.Null(StandQuestion.Ask(world,report,reader,letter.Day));
        var early=DisputedDispatch(true);
        Assert.Equal(ReaderVoice.Correction,early.Report.Post!.Reply!.Voice);
        Assert.Null(early.Report.Post.Reply.Question);
        Assert.Null(DisputedDispatch(false,PressDesk.FinalScore).Report.Post!.Reply?.Question);
    }

    [Fact]
    public void WitnessQuestion_cannot_change_source_deadline_or_outcome_in_the_save()
    {
        var (world,sim,home,report)=DisputedDispatch();
        sim.AdvanceTo(report.Post!.Reply!.Question!.Deadline);
        sim.ClarifyDispatch(home.Id,"There were two of us with cards.");
        Assert.NotNull(Assert.Single(CivicSave(world).Career!.Press!.Reports).Correction);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            string original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Source","Missing","Participants","Focus","Deadline","Completed","Needed"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(109,j["FormatVersion"]!.GetValue<int>());
                var reply=j["PersonalCareer"]!["Press"]!["Reports"]![0]!["Post"]!["Reply"]!;
                var question=reply["Question"]!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=108;break;
                    case "Source":question["Source"]!["Source"]!["Value"]=report.Result.Value;break;
                    case "Missing":reply["Question"]=null;break;
                    case "Focus":question["Focus"]=(int)WitnessFocus.Turnout;break;
                    case "Deadline":question["Deadline"]=world.CurrentDate.AddDays(1).ToString("yyyy-MM-dd");break;
                    case "Completed":question["Source"]![field]=true;break;
                    default:question["Source"]![field]=3;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
