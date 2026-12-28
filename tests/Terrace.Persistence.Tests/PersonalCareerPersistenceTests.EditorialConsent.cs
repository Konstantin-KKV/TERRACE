using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false,true,false)]
    [InlineData(false,false,true,false)]
    [InlineData(true,true,false,false)]
    [InlineData(true,true,false,true)]
    [InlineData(true,true,true,false)]
    public void EditorialConsent_separates_public_difference_individual_refusal_and_competition(
        bool both,bool declared,bool personal,bool trusted)
    {
        var (w,a,b,match)=ColumnsWorld(false,both:both);
        var game=CampaignSimulator.ForLivePilot(w);
        var file=game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b)));
        var names=file.Latest().People;
        var lead=names[0];
        var guest=names[1];
        var cash=w.Organizations[a].Cash;
        var prior=game.ProgrammeReplies(a,b).Single(r=>r.Reply==StandReply.Accept);
        CampaignPosition(w,lead,65,declared);
        CampaignPosition(w,guest,-65,declared);
        int trust=trusted ? 30 : 0;
        game.SetRelationship(new(lead,guest,trust,4,true));
        game.SetRelationship(new(guest,lead,personal ? -1 : trust,4,true));
        var offers=game.ProgrammeReplies(a,b);
        var offer=offers.Single(o=>o.Reply==StandReply.Accept);
        Assert.NotNull(offer.Editors);
        Assert.Equal(declared,offer.Editors.PublicDifference);
        Assert.Equal(trusted,offer.Editors.WillSign);
        Assert.Contains(offers,o=>o.Reply==StandReply.Sport);
        Assert.Contains(offers,o=>o.Reply==StandReply.Discuss);
        Assert.Contains(offers,o=>o.Reply==StandReply.Decline);
        if(offer!=prior) Assert.Throws<InvalidOperationException>(()=>game.ReplyToProgramme(prior));
        Assert.Equal(both && !trusted,offer.Replacement!=null);
        Assert.Equal(match.Id,offer.Match);
        if(!declared) MotionSlot(w,both ? "witnesses" : "private");
        else if(!personal) MotionSlot(w,trusted ? "trusted" : "opposed");
        var copy=ReopenMotion(w);
        var live=CampaignSimulator.ForLivePilot(copy);
        var answer=live.ReplyToProgramme(offer).Latest();
        Assert.Equal(cash,copy.Organizations[a].Cash);
        if(!both)
        {
            Assert.Equal(StandReply.Refused,answer.Reply);
            Assert.Equal(StandReply.Refused,CivicSave(copy).StandDebates.Single().Latest().Reply);
            Assert.DoesNotContain(copy.Transactions,t=>t.Date>offer.Today);
            return;
        }
        Assert.Equal(StandReply.Accept,answer.Reply);
        if(!trusted)
        {
            Assert.DoesNotContain(lead,answer.People);
            Assert.DoesNotContain(guest,answer.People);
            Assert.All(answer.People,id=>Assert.Contains(copy.MatchdayPlans,p=>p.FixtureId==match.Id &&
                p.Outcome!.Attendees.Contains(id)));
        }
        else Assert.Equal(names,answer.People);
        live.AdvanceTo(answer.Due!.Value);
        var done=CivicSave(copy);
        Assert.Equal(StandReply.JointReport,done.StandDebates.Single().Latest().Reply);
        Assert.Equal(answer.People,done.StandDebates.Single().Entries[1].People);
        if(!trusted)
        {
            Assert.True(answer.NamedOnly);
            Assert.Equal(answer.People,done.StandDebates.Single().Latest().People);
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>
                j["StandDebates"]![0]!["Entries"]![1]!["NamedOnly"]=false,285));
        }
        Assert.Equal(personal ? -1 : trust,done.Relationships.Single(t=>t.From==guest && t.To==lead).Trust);
    }

    [Fact]
    public void EditorialConsent_private_views_do_not_make_a_public_conflict_or_modify_the_cup()
    {
        var (w,a,b,_)=ColumnsWorld(false,both:true);
        var game=CampaignSimulator.ForLivePilot(w);
        var file=game.ReplyToProgramme(Assert.Single(game.ProgrammeReplies(a,b)));
        var pair=file.Latest().People;
        CampaignPosition(w,pair[0],65,false);
        CampaignPosition(w,pair[1],-65,false);
        game.SetRelationship(new(pair[1],pair[0],-1,4,false));
        var offers=game.ProgrammeReplies(a,b);
        Assert.True(offers.Single(o=>o.Reply==StandReply.Accept).Editors is {WillSign:true,PublicDifference:false});
        var cup=offers.Single(o=>o.Reply==StandReply.Sport);
        game.SetRelationship(new(pair[1],pair[0],-1,4,true));
        var before=w.Organizations[a].Cash;
        var entered=game.ReplyToProgramme(cup).Latest();
        Assert.Equal(StandReply.Sport,entered.Reply);
        Assert.Equal(before-65,w.Organizations[a].Cash);
        game.AdvanceTo(entered.Due!.Value);
        Assert.Equal(StandReply.Played,CivicSave(w).StandDebates.Single().Latest().Reply);
    }
}
