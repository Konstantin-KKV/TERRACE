using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState StandReunionStart(bool met = true)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        world.SelectOrganization(CopyGroup);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(CopyEditor);
        var peer = world.Organizations[CopyGroup].Members.Keys.Single(id => id != CopyEditor);
        if (met) game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,CopyGroup,peer);
        game.AdvanceTo(new DateOnly(2031,7,9));
        Assert.Empty(game.StandReunions());
        return ReopenMotion(world);
    }

    [Fact]
    public void StandReunion_no_disclosure_without_a_prior_meeting_and_a_willing_contact()
    {
        foreach (bool met in new[] {false,true})
        {
            var world = StandReunionStart(met);
            var game = CampaignSimulator.ForLivePilot(world);
            game.AdvanceTo(new DateOnly(2031,7,11));
            if (!met)
            {
                Assert.Empty(game.StandReunions());
                SavePriorities(world,"solo");
                continue;
            }
            var seen = Assert.Single(game.StandReunions());
            game.SetPersonalMode(false);
            Assert.Throws<InvalidOperationException>(() => game.CompareStandVisits(seen));
            game.SetPersonalMode(true);
            game.SetRelationship(new(seen.Peer,CopyEditor,-40,0,true));
            var history = world.History.Count;
            Assert.Empty(game.StandReunions());
            Assert.Throws<InvalidOperationException>(() => game.CompareStandVisits(seen));
            Assert.Equal(history,world.History.Count);
            SavePriorities(world,"unwilling");
            game.SetRelationship(new(seen.Peer,CopyEditor,20,0,true));
            game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,CopyGroup,seen.Peer);
            Assert.Empty(game.StandReunions());
            Assert.Throws<InvalidOperationException>(() => game.CompareStandVisits(seen));
            game.AdvanceTo(new DateOnly(2031,7,16));
            var last = Assert.Single(game.StandReunions());
            SavePriorities(world,"last");
            game.AdvanceTo(new DateOnly(2031,7,17));
            Assert.Empty(game.StandReunions());
            Assert.Throws<InvalidOperationException>(() => game.CompareStandVisits(last));
            Assert.DoesNotContain(ReopenMotion(world).Career!.Commitments, c => c.Reunion != null);
        }
    }

    [Fact]
    public void StandReunion_the_next_decade_needs_a_new_real_match_after_the_first_meeting()
    {
        var world = StandReunionStart();
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2031,7,11));
        var visit = game.CompareStandVisits(Assert.Single(game.StandReunions()));
        Assert.Contains(game.PersonalHistory(CopyEditor),h => h.Id == visit.RecordId);
        Assert.DoesNotContain(game.PersonalHistory(visit.Counterpart!.Value),h => h.Id == visit.RecordId);
        var first = StandReunion.Opening(world,world.Career!)!;
        var tenth = new DateOnly(2036,7,11);
        Assert.Null(StandReunion.From(world,world.Career!,first,CopyGroup,visit.Counterpart.Value,tenth));
        game.AdvanceTo(tenth);
        var repeat = Assert.Single(game.StandReunions());
        Assert.Equal(visit.Reunion!.First,repeat.Proof.First);
        Assert.NotEqual(visit.Reunion.Later,repeat.Proof.Later);
        Assert.Contains(world.PassportStamps,s=>s.HistoryId==repeat.Proof.Later && s.Date>visit.On);
        SavePriorities(world,"decade");
        game.CompareStandVisits(repeat);
        Assert.Equal(2,ReopenMotion(world).Career!.Commitments.Count(c=>c.Reunion!=null));
    }

    [Theory]
    [InlineData(2028,2,29,2033,2,27,false)]
    [InlineData(2028,2,29,2033,2,28,true)]
    [InlineData(2028,2,29,2033,3,6,true)]
    [InlineData(2028,2,29,2033,3,7,false)]
    [InlineData(2026,12,31,2032,1,6,true)]
    [InlineData(2026,12,31,2032,1,7,false)]
    [InlineData(2026,12,31,2030,12,31,false)]
    public void StandReunion_calendar_years_and_seven_days(int year,int month,int day,int y,int m,int d,bool inside) =>
        Assert.Equal(inside,StandReunion.Window(new(year,month,day),new(y,m,d))!=null);

    [Fact]
    public void StandReunion_only_shared_party_and_known_companion_can_compare_two_real_visits()
    {
        var world = StandReunionStart();
        var game = CampaignSimulator.ForLivePilot(world);
        var first = StandReunion.Opening(world,world.Career!);
        Assert.NotNull(first);
        Assert.Equal(new DateOnly(2026,7,10),first.Date);
        SavePriorities(world,"eve");
        game.AdvanceTo(first.Date.AddYears(5));
        Assert.Empty(game.StandReunions()); // Current match has priority.
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var option = Assert.Single(game.StandReunions());
        Assert.NotEqual(option.Proof.First,option.Proof.Later);
        Assert.Equal(first.HistoryId,option.Proof.First);
        var hours = game.PersonalFreeHours(world.CurrentDate);
        var ledger = world.Transactions.Count;
        var stamps = world.PassportStamps.Count;
        var contact = game.ReadContactBook(CopyEditor,option.Peer)!;
        var log = world.History.Count;
        Assert.Throws<InvalidOperationException>(() => game.CompareStandVisits(option with {
            Proof = option.Proof with { Later = option.Proof.First } }));
        Assert.Equal(log,world.History.Count);
        SavePriorities(world,"together");
        var action = game.CompareStandVisits(option);
        Assert.Equal(option.Proof,action.Reunion);
        Assert.Equal(hours-2,game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(ledger,world.Transactions.Count);
        Assert.Equal(stamps,world.PassportStamps.Count);
        Assert.Equal(log+1,world.History.Count);
        Assert.Equal(contact.Familiarity+1,game.ReadContactBook(CopyEditor,option.Peer)!.Familiarity);
        Assert.Empty(world.History[^1].RestrictedTo!);
        Assert.Throws<InvalidOperationException>(() => game.CompareStandVisits(option));
        Assert.Empty(game.StandReunions());
        var loaded = ReopenMotion(world);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        resumed.AdvanceTo(loaded.CurrentDate.AddDays(1));
        Assert.Empty(resumed.StandReunions());
        Assert.Equal(option.Proof,ReopenMotion(loaded).Career!.Commitments.Last(c=>c.Reunion!=null).Reunion);
        foreach (var key in new[] {"First","Later","Contact"})
            Assert.Throws<InvalidDataException>(() => ReopenMotion(world,j =>
                j["PersonalCareer"]!["Commitments"]!.AsArray().Last()!["Reunion"]![key]!["Value"] = Guid.Empty,308));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(world,j => j["FormatVersion"] = 307,308));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(world,j =>
            j["PersonalCareer"]!["Commitments"]!.AsArray().Last()!["Reunion"] = null,308));
    }
}
