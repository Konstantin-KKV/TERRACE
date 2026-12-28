using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,OrganizationId Host,OrganizationId Other,Fixture Match) ColumnsWorld(
        bool overseas,bool pay=true,int delay=1,bool both=false)
    {
        var entry=CircuitStarts.FindStarts(CircuitStarts.CountryOptions(CircuitStarts.NorthernIreland),"Belfast").First();
        var w=overseas ? CampaignFactory.CreateTwoDivisionCampaign(99)
            : CircuitStarts.CreateCountry(CircuitStarts.NorthernIreland,99,entry.Group);
        var a=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var b=overseas ? PilotWorldGeography.NorthportAssembly :
            w.Organizations.Values.Single(g=>g.Name=="The Glaziers").Id;
        Fixture date;
        if (overseas)
        {
            var signed=sim.ArrangeInternationalProgram(a,InternationalProgramKind.VisitAbroad,b);
            date=w.Fixtures.Single(f=>f.Id==signed.FixtureId);
        }
        else date=w.Fixtures.Single(f=>f.HomeClubId==w.Organizations[b].ClubId &&
            f.AwayClubId==w.Organizations[a].ClubId && f.Date==new DateOnly(2026,10,10));
        if (pay) sim.ConfirmMatchdayPlan(a,date.Id,overseas?MatchdayPlanCatalog.InternationalRail:MatchdayPlanCatalog.AwayRail);
        if (both)
        {
            w.SelectOrganization(b);
            sim.ConfirmMatchdayPlan(b,date.Id,MatchdayPlanCatalog.HomeBanner);
            w.SelectOrganization(a);
        }
        sim.AdvanceTo(date.Date.AddDays(delay));
        Assert.Empty(sim.ProgrammeReplies(a,b));
        sim.HoldOpenMeeting(a,b);
        return (w,a,b,w.Fixtures.Single(f=>f.Id==date.Id));
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void Rival_column_needs_a_prior_score_and_uses_only_actual_witnesses(bool overseas,bool both)
    {
        var (w,a,b,match)=ColumnsWorld(overseas,both:both);
        var game=CampaignSimulator.ForLivePilot(w);
        var opening=Assert.Single(game.ProgrammeReplies(a,b));
        Assert.Equal(StandReply.Invite,opening.Reply);
        var evidence=opening.Column!;
        Assert.NotNull(evidence);
        Assert.Equal(match.Id,evidence.Fixture);
        Assert.Equal(overseas,evidence.Exchange.HasValue);
        Assert.Contains(w.History,h=>h.Type=="FixtureResult" && h.Id==evidence.Result);
        Assert.Equal(game.MatchdayPlanFor(a,match.Id)!.Outcome!.HistoryId,evidence.Visit);
        Console.WriteLine($"COLUMN {overseas} {both} {match.Date} {match.Result} owner={w.Organizations[a].Name} guest={w.Organizations[b].Name}");
        SavePriorities(CivicSave(w),overseas?"foreign":both?"joint":"alone");
        game.ReplyToProgramme(opening);
        Assert.Throws<InvalidOperationException>(()=>game.ReplyToProgramme(opening));
        var options=game.ProgrammeReplies(a,b);
        Assert.Contains(options,o=>o.Reply==StandReply.Decline);
        Assert.DoesNotContain(options,o=>o.Reply==StandReply.Drive);
        var accept=Assert.Single(options,o=>o.Reply==StandReply.Accept);
        Assert.Equal(match.Id,accept.Match);
        Assert.Throws<InvalidOperationException>(()=>game.ReplyToProgramme(accept with {Column=null}));
        var funds=w.Organizations[a].Cash;
        var pending=game.ReplyToProgramme(accept);
        Assert.Equal(StandReply.Accept,pending.Latest().Reply);
        var copy=CivicSave(w);
        var live=CampaignSimulator.ForLivePilot(copy);
        live.AdvanceTo(accept.Today.AddDays(3));
        var done=CivicSave(copy);
        var story=Assert.Single(done.StandDebates);
        var final=story.Latest();
        var expected=done.MatchdayPlans.Where(p=>(p.OrganizationId==a || p.OrganizationId==b) &&
                p.FixtureId==match.Id && p.Cancellation==null)
            .SelectMany(p=>p.Outcome!.Attendees).Distinct().OrderBy(id=>id.Value).ToArray();
        Assert.Equal(both?StandReply.JointReport:StandReply.SingleReport,final.Reply);
        Assert.Equal(expected,final.People.OrderBy(id=>id.Value));
        Assert.Equal(evidence,story.Column);
        Assert.Equal(funds,done.Organizations[a].Cash);
        Assert.All(story.Entries,e=>{
            var paper=done.History.Single(h=>h.Id==e.Record);
            Assert.Equal(new[]{a,b},paper.RestrictedTo);
            Assert.Contains(match.Id.Value,paper.RelatedEntityIds);
        });
        var era=CampaignSimulator.ForLivePilot(done);
        era.AdvanceTo(done.CurrentDate.AddYears(5));
        var last=CivicSave(done);
        Assert.Equal(final.Record,last.ProgrammeBetween(a,b)!.Latest().Record);
        Assert.Equal(match.Result,last.Fixtures.Single(f=>f.Id==match.Id).Result);
    }

    [Theory]
    [InlineData(true,false,1)]
    [InlineData(false,false,1)]
    [InlineData(false,true,0)]
    [InlineData(false,true,29)]
    public void Rival_column_rejects_an_unwitnessed_or_mistimed_meeting(bool overseas,bool pay,int delay)
    {
        var (w,a,b,_)=ColumnsWorld(overseas,pay,delay);
        Assert.Empty(CampaignSimulator.ForLivePilot(w).ProgrammeReplies(a,b));
    }

    [Theory]
    [InlineData(StandReply.Sport,StandReply.Played)]
    [InlineData(StandReply.Decline,StandReply.Decline)]
    [InlineData(StandReply.Mediate,StandReply.Reconciled)]
    [InlineData(StandReply.Postpone,StandReply.Withdraw)]
    [InlineData(StandReply.Discuss,StandReply.Discuss)]
    public void Rival_column_respects_voluntary_delegates_alternative_sport_and_refusal(StandReply take, StandReply expected)
    {
        var (w,a,b,match)=ColumnsWorld(false);
        var game=CampaignSimulator.ForLivePilot(w);
        var before=w.Organizations[a].Cash;
        var invitation=game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b)));
        var submitted=game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b),o=>o.Reply==take));
        Assert.Equal(take,submitted.Latest().Reply);
        if(take==StandReply.Postpone)
            game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b),o=>o.Reply==StandReply.Withdraw));
        var spent=take==StandReply.Sport?65m:0;
        Assert.Equal(before-spent,w.Organizations[a].Cash);
        var current=CivicSave(w);
        var live=CampaignSimulator.ForLivePilot(current);
        live.AdvanceTo(w.CurrentDate.AddDays(7));
        var final=CivicSave(current);
        var story=final.ProgrammeBetween(a,b)!;
        Assert.Equal(expected,story.Latest().Reply);
        Assert.Equal(invitation.Column,story.Column);
        Assert.Equal(match.Result,final.Fixtures.Single(f=>f.Id==match.Id).Result);
        Assert.Empty(live.ProgrammeReplies(a,b));
        Assert.Empty(live.ProgrammeReplies(b,a));
        if(take==StandReply.Sport)
            Assert.Equal(4,story.Latest().People.Count);
    }

    [Fact]
    public void Rival_column_rejects_replaced_sources_a_changed_audience_and_unverified_teams()
    {
        var (w,a,b,_)=ColumnsWorld(true);
        var game=CampaignSimulator.ForLivePilot(w);
        var other=w.Organizations[b];
        w.Organizations[b]=other with { Provenance=DataProvenance.Unverified };
        Assert.Empty(game.ProgrammeReplies(a,b));
        w.Organizations[b]=other;
        var opened=game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b)));
        var proof=opened.Column!;
        foreach(var bad in new RivalColumn?[]{null, proof with {Fixture=default},proof with {Visit=proof.Result},
                    proof with {Result=default},proof with {Exchange=null}})
        {
            var copy=CivicSave(w);
            copy.StandDebates[0]=copy.StandDebates[0] with {Column=bad};
            Assert.Throws<InvalidDataException>(()=>CivicSave(copy));
        }
        var position=w.History.FindIndex(h=>h.Id==opened.Latest().Record);
        w.History[position]=w.History[position] with {RestrictedTo=null};
        Assert.Throws<InvalidDataException>(()=>CivicSave(w));
    }
}
