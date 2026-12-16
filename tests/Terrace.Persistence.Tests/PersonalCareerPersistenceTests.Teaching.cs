using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,OrganizationId Group) ReferralStart(bool introduce = false,int issues = 3)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.Organizations.Values.Single(o => o.Name == "Railway Terrace Group").Id;
        world.SelectOrganization(owner);
        var game = CampaignSimulator.ForLivePilot(world);
        var editor = world.Characters.Values.Single(c => c.Name == "Elena Sokolova").Id;
        game.BeginPersonalCareer(editor);
        game.AdvanceTo(new DateOnly(2028,6,1));
        for (int i = 0; i < issues; ++i)
        {
            game.EditPersonalIssue(owner,$"Station letters {i}","The first home ticket.",20);
            game.AdvanceTo(world.CurrentDate.AddDays(7));
        }
        var home = game.UpcomingPersonalFixtures().First(f => f.HomeClubId == world.Organizations[owner].ClubId);
        game.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        game.AdvanceTo(home.Date);
        Assert.Null(game.PendingTeachingInvitation());
        if (introduce)
        {
            var choice = game.PersonalProgressionChoices(owner).Single(c => c.Outreach != null);
            game.DoCareerChoice(choice.Kind,owner,choice.Counterpart);
        }
        game.AdvanceTo(home.Date.AddDays(1));
        return (world,game,owner);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Teaching_referral_is_private_once_only_and_replays_both_answers(bool teach)
    {
        var (world,game,owner) = ReferralStart();
        var note = Assert.Single(world.History,h => h.Type == TeachingReferral.Offered);
        var count = world.History.Count;
        var request = Assert.IsType<TeachingInvitation>(game.PendingTeachingInvitation());
        var letter = request.Letter;
        Assert.Equal(ContributionKind.Edition,letter.Topic);
        Assert.False(request.Lesson.Requested);
        Assert.Equal(world.Organizations[owner].LeaderId,letter.Sender);
        Assert.Null(game.PublishedNewsItem(owner,note.Id));
        Assert.Equal(count,world.History.Count);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var sim = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(request,sim.PendingTeachingInvitation());
            var hours = sim.PersonalFreeHours(active.CurrentDate);
            var transfers = active.Transactions.ToArray();
            var memories = active.Memories.Count;
            sim.AnswerTeachingInvitation(request,teach);
            Assert.Null(sim.PendingTeachingInvitation());
            Assert.Throws<InvalidOperationException>(() => sim.AnswerTeachingInvitation(request,!teach));
            Assert.Equal(hours - (teach ? 2 : 0),sim.PersonalFreeHours(active.CurrentDate));
            Assert.Equal(transfers,active.Transactions);
            Assert.Equal(memories + (teach ? 2 : 0),active.Memories.Count);
            Assert.Equal(teach,active.Characters[letter.Learner].Skills.Contains(CharacterSkill.CulturalWork));
            Assert.DoesNotContain(letter.Learner,active.Organizations[owner].Members.Keys);
            if (!teach) Assert.NotEmpty(sim.PersonalContributions(owner));
            store.Save(active,path,false,true);
            var result = store.Load(path);
            Assert.Null(CampaignSimulator.ForLivePilot(result).PendingTeachingInvitation());
            var receipt = Assert.Single(result.History,h => h.Type == (teach ? TeachingReferral.Taken : TeachingReferral.Passed));
            Assert.Contains(note.Id.Value,receipt.RelatedEntityIds);
            Assert.Empty(receipt.RestrictedTo!);
        });
    }

    [Fact]
    public void Teaching_referral_requires_experience_and_defers_to_a_direct_request()
    {
        Assert.Null(ReferralStart(issues:2).Play.PendingTeachingInvitation());
        var (_,game,group) = ReferralStart(true);
        Assert.Null(game.PendingTeachingInvitation());
        Assert.True(Assert.Single(game.PersonalContributions(group)).Requested);
    }

    [Fact]
    public void Teaching_referrals_expire_and_cannot_rely_on_an_absent_sender_or_lost_trust()
    {
        var (world,game,owner) = ReferralStart();
        var request = Assert.IsType<TeachingInvitation>(game.PendingTeachingInvitation());
        var letter = request.Letter;
        var sender = world.Characters[letter.Sender];
        world.Characters[letter.Sender] = sender with { SteppedBackOn = world.CurrentDate };
        Assert.Null(game.PendingTeachingInvitation());
        Assert.Throws<InvalidOperationException>(() => game.AnswerTeachingInvitation(request,true));
        world.Characters[letter.Sender] = sender;
        game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,owner,letter.Sender);
        var index = world.Relationships.FindIndex(r => r.From == letter.Sender && r.To == letter.Mentor);
        var tie = world.Relationships[index];
        world.Relationships[index] = tie with { Trust = -1 };
        Assert.Null(game.PendingTeachingInvitation());
        Assert.Throws<InvalidOperationException>(() => game.AnswerTeachingInvitation(request,true));
        world.Relationships[index] = tie;
        Assert.Equal(request,game.PendingTeachingInvitation());
        game.AdvanceTo(letter.Until.AddDays(1));
        Assert.Null(game.PendingTeachingInvitation());
        Assert.Throws<InvalidOperationException>(() => game.AnswerTeachingInvitation(request,true));
        Assert.NotEmpty(game.PersonalContributions(owner));
    }

    [Fact]
    public void Teaching_referrals_never_override_spent_hours_and_passing_is_free()
    {
        var (world,game,_) = ReferralStart();
        var offer = Assert.IsType<TeachingInvitation>(game.PendingTeachingInvitation());
        foreach (var task in new[]{PersonalActionKind.Study,PersonalActionKind.Volunteer,PersonalActionKind.Family,PersonalActionKind.Rest})
            if (game.PersonalActivityUnavailableReason(task) == null) game.DoPersonalActivity(task);
        var remaining = game.PersonalFreeHours(world.CurrentDate);
        Assert.True(remaining < PersonalCareer.StoryHours);
        var busy = Assert.IsType<TeachingInvitation>(game.PendingTeachingInvitation());
        Assert.Equal(ContributionBlock.Time,busy.Lesson.Block);
        var funds = world.PersonalBalance(offer.Letter.Mentor);
        var memories = world.Memories.Count;
        Assert.Throws<InvalidOperationException>(() => game.AnswerTeachingInvitation(offer,true));
        Assert.Throws<InvalidOperationException>(() => game.AnswerTeachingInvitation(busy,true));
        game.AnswerTeachingInvitation(busy,false);
        Assert.Equal(remaining,game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(memories,world.Memories.Count);
        Assert.Equal(funds,world.PersonalBalance(offer.Letter.Mentor));
        Assert.Null(game.PendingTeachingInvitation());
    }

    [Fact]
    public void Teaching_referral_rejects_damaged_links_and_orphaned_replies()
    {
        var (world,game,_) = ReferralStart();
        game.AnswerTeachingInvitation(game.PendingTeachingInvitation()!,true);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var source = File.ReadAllText(path);
            void Damage(Action<JsonArray,JsonNode,JsonNode> change)
            {
                var history = JsonNode.Parse(source)!;
                var items = history["History"]!.AsArray();
                var offer = items.Single(row => row!["Type"]!.ToString() == TeachingReferral.Offered)!;
                var reply = items.Single(row => row!["Type"]!.ToString() == TeachingReferral.Taken)!;
                change(items,offer,reply);
                File.WriteAllText(path,history.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Damage((_,offer,_) => offer["RestrictedTo"] = null);
            Damage((_,offer,_) => offer["RelatedEntityIds"]![2] = Nikita.Value);
            Damage((_,offer,_) => offer["Description"] = "Journey");
            Damage((rows,offer,_) => rows.Remove(offer));
            Damage((_,_,reply) => reply["RelatedEntityIds"]![2] = Nikita.Value);
            Damage((_,_,reply) => reply["Type"] = TeachingReferral.Passed);
        });
    }
}
