using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stand_trail_a_new_edition_only_changes_the_public_record_when_carried(bool propose)
    {
        var (world,game,design,next)=Hearing();
        var home=world.Fixtures.Single(f=>f.HomeClubId==next.HomeClubId && f.Kind==FootballFixtureKind.Club &&
            f.Date==new DateOnly(2026,7,10));
        game.BeginPersonalCareer(HesitantCarrier(world));
        var request=game.TablePersonalQuestion(PrintGroup,TerraceMandate.Id);
        Assert.Null(game.ReadMandate(PrintGroup,request.RaisedHistoryId));
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var ballot=game.VoteInPersonalCouncil(PrintGroup,PolicyPosition.Against);
        Assert.Equal(PolicyPosition.Against,ballot.Decision);
        game.SetPersonalMode(false);
        var record=world.Decision(PrintGroup)!.SettledHistoryId!.Value;
        var source=game.ReadMandate(PrintGroup,record)!;
        Assert.False(source.ByAgreement);
        Assert.Equal(ballot.Against,source.Support);
        Assert.Equal(4,source.Cast);
        Assert.Equal(request.RaisedOn,source.Filed);
        Assert.Equal(world.CurrentDate,source.Effective);
        Assert.Equal(0,source.Shown);
        Assert.Null(game.ReadMandate(world.Organizations.Keys.First(id=>id!=PrintGroup),record));
        var layout=StandDesignCatalog.LayoutIdFor(design.Id,1);
        void Vote(Fixture match,MotifMotion motion)=>game.HoldMotifVote(game.ProposeMotif(design.Id,1,match.Id,motion)!);
        Vote(home,MotifMotion.Submit);
        Vote(home,MotifMotion.Civic);
        game.ConfirmChoreography(PrintGroup,home.Id,layout);
        Assert.Equal(source,game.ReadMandate(PrintGroup,request.RaisedHistoryId));
        game.AdvanceTo(home.Date);
        var early=game.ReadMandate(PrintGroup,record)!;
        Assert.Equal(1,early.Shown);
        Assert.Equal(DisplayStatement.Appeal,early.Latest!.Kind);
        var visitor=world.Organizations.Keys.First(id=>id!=PrintGroup);
        var clipping=new PublishedEdition(PrintGroup,home.Date,early.Latest.Record,true,null,null);
        Assert.Equal(clipping,game.EditionInPaper(visitor,early.Latest.Record));
        Assert.Null(game.EditionInPaper(visitor,record));
        Assert.Equal(StandPractice.Campaigning,game.StandRecordOf(PrintGroup).Practice);
        Vote(next,MotifMotion.Submit);
        if(propose)
        {
            Vote(next,MotifMotion.Civic);
            Assert.Equal(MotifVerdict.Rejected,world.MotifReviews.Last().Verdict);
        }
        Vote(next,MotifMotion.Programme);
        game.ConfirmChoreography(PrintGroup,next.Id,layout);
        var copy=CivicSave(world);
        var live=CampaignSimulator.ForLivePilot(copy);
        Assert.Equal(early,live.ReadMandate(PrintGroup,record));
        Assert.Equal(StandPractice.Campaigning,live.StandRecordOf(PrintGroup).Practice);
        live.AdvanceTo(next.Date);
        var late=live.ReadMandate(PrintGroup,record)!;
        Assert.Equal(2,late.Shown);
        Assert.Equal(propose ? DisplayStatement.Compromise : DisplayStatement.Artwork,late.Latest!.Kind);
        Assert.Equal(next.Date,late.Latest.Day);
        Assert.Equal(clipping,live.EditionInPaper(visitor,early.Latest.Record));
        var repeat=new PublishedEdition(PrintGroup,next.Date,late.Latest.Record,false,early.Latest.Record,home.Date);
        Assert.Equal(repeat,live.EditionInPaper(visitor,late.Latest.Record));
        Assert.Equal(repeat,live.EditionInPaper(PrintGroup,late.Latest.Record));
        MotionSlot(copy,propose?"paper-vote":"paper-work");
        Assert.Equal(1,live.StandRecordOf(PrintGroup).Appeals);
        Assert.Equal(propose ? 1 : 0,live.StandRecordOf(PrintGroup).Compromises);
        Assert.Equal(StandPractice.IndividualHearing,live.StandRecordOf(PrintGroup).Practice);
        Assert.Equal(early.Latest.Record,PrintConcern.Report(copy,PrintGroup,next.Date));
        Assert.Null(PrintConcern.Report(copy,PrintGroup,next.Date.AddDays(1)));
        var saved=CivicSave(copy);
        SavePriorities(saved,propose ? "compromise" : "edition");
        var game2=CampaignSimulator.ForLivePilot(saved);
        game2.AdvanceTo(next.Date.AddDays(365));
        Assert.Null(game2.StandRecordOf(PrintGroup).Latest);
        Assert.Equal(clipping,game2.EditionInPaper(visitor,early.Latest.Record));
        Assert.Equal(repeat,game2.EditionInPaper(visitor,late.Latest.Record));
        Assert.Equal(late,game2.ReadMandate(PrintGroup,record));
        Assert.Contains(saved.History,h=>h.Id==early.Latest.Record);
    }

    [Fact]
    public void Stand_trail_an_agreement_uses_the_original_deciders_and_only_actions_in_its_term()
    {
        var (world,host,_)=NeutralStand();
        var game=CampaignSimulator.ForLivePilot(world);
        var guest=world.Organizations.Keys.Single(id=>id!=host);
        var day=game.UpcomingMatchdays(host).First();
        var vote=world.Decision(host)!;
        var terms=game.ReadMandate(host,vote.RaisedHistoryId)!;
        Assert.True(terms.ByAgreement);
        Assert.Equal((2,2),(terms.Support,terms.Cast));
        Assert.Equal(0,terms.Partnerships);
        var agreement=game.ProposeJointChoreography(host,day.Id,ChoreographyCatalog.CoordinatedFlags,guest);
        PartnerRule(world,guest,false);
        world.SelectOrganization(host);
        var saved=CivicSave(world);
        var restored=CampaignSimulator.ForLivePilot(saved);
        Assert.Equal(terms with { Partnerships=1,LastPartnerRecord=agreement.HistoryId },
            restored.ReadMandate(host,terms.Decision));
        Assert.Equal(0,restored.ReadMandate(guest,saved.Decision(guest)!.RaisedHistoryId)!.Partnerships);
        SavePriorities(saved,"agreement");
    }
}
