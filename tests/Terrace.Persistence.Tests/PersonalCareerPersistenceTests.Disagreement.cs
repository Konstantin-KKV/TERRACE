using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DissentExit_requires_the_members_own_opposing_vote_and_preserves_personal_ties(bool lose)
    {
        var (world,game,_,_)=Hearing();
        var me=MandateSigner(world,true);
        foreach (var member in world.Organizations[PrintGroup].Members.Keys.Where(id=>id!=me))
            CampaignPosition(world,member,65);
        game.BeginPersonalCareer(me);
        game.TablePersonalQuestion(PrintGroup,TerraceMandate.Id);
        Assert.Throws<InvalidOperationException>(()=>game.LeaveGroup(PrintGroup,DepartureReason.Mandate));
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var vote=game.VoteInPersonalCouncil(PrintGroup,lose?PolicyPosition.For:PolicyPosition.Against);
        Assert.Equal(PolicyPosition.Against,vote.Decision);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var group=world.Organizations[PrintGroup];
        var minutes=world.Decision(PrintGroup)!.SettledHistoryId!.Value;
        var copy=CivicSave(world);
        SavePriorities(copy,lose?"leave":"stay");
        var entries=world.History.Count;
        var ties=world.Relationships.ToArray();
        if (!lose)
        {
            Assert.Null(DepartureNote.Disagreed(world,PrintGroup));
            Assert.Throws<InvalidOperationException>(()=>game.LeaveGroup(PrintGroup,DepartureReason.Mandate));
            Assert.Equal(entries,world.History.Count);
            Assert.NotEqual(MembershipStatus.FormerMember,group.Members[me]);
            return;
        }

        Assert.Equal(minutes,DepartureNote.Disagreed(world,PrintGroup));
        var exit=game.LeaveGroup(PrintGroup,DepartureReason.Mandate);
        Assert.Equal(MembershipStatus.FormerMember,group.Members[me]);
        Assert.Equal(ties,world.Relationships);
        var note=Assert.Single(world.History,h=>h.Type==DepartureNote.Evidence);
        Assert.Contains(minutes.Value,note.RelatedEntityIds);
        Assert.Empty(note.RestrictedTo!);
        Assert.Null(game.HistoryTextFor(note.Id,PrintGroup));
        var restored=CivicSave(world);
        Assert.Equal(exit,restored.Career!.Commitments.Last());
        Assert.Equal(minutes,DepartureNote.Disagreed(restored,PrintGroup,exit.RecordId));
        Assert.Equal(MembershipStatus.FormerMember,restored.Organizations[PrintGroup].Members[me]);
        Assert.Contains(restored.History,h=>h.Id==minutes);
        world.History[world.History.IndexOf(note)] = note with { RelatedEntityIds=note.RelatedEntityIds.Take(3).ToList() };
        Assert.Throws<InvalidDataException>(()=>CivicSave(world));
    }
}
