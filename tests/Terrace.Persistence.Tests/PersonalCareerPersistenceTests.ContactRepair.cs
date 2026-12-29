using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Contact_repair_also_applies_to_a_veterans_practical_lesson_and_later_return()
    {
        var (world, sim, request) = AccountStart();
        var group = world.SelectedOrganizationId!.Value;
        var me = world.Career!.CharacterId;
        var match = world.Career.Trips.First().FixtureId;
        sim.ReplyToAccountRequest(request, true);
        sim.FilePassportKeepsake(match, PassportKeepsakeKind.TicketCollection, "Private ticket 61");
        sim.DoCareerChoice(CareerCommitmentKind.Retire, group);
        for (int i = 0; i < PersonalCareer.EducationTarget; i++)
        {
            sim.DoPersonalActivity(PersonalActionKind.Study);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        var original = Assert.Single(sim.PortfolioLessons(group));
        Assert.Equal(request.Reader, original.Pupil);
        sim.AdvanceTo(request.Due.AddDays(2));

        void CheckBoundary(ContactStance stance)
        {
            Assert.Equal(stance, sim.ContactAfterBreach(request.Reader)!.Stance);
            var prior = world.History.Count;
            var free = sim.PersonalFreeHours(world.CurrentDate);
            var skills = world.Characters[request.Reader].Skills.ToArray();
            Assert.Empty(sim.PortfolioLessons(group));
            var choices = sim.PersonalProgressionChoices(group).Where(c => c.Counterpart == request.Reader &&
                c.Kind is CareerCommitmentKind.Mentor or CareerCommitmentKind.MeetSupporter).ToArray();
            Assert.Equal(2, choices.Length);
            Assert.All(choices, c => Assert.NotNull(c.UnavailableReason));
            Assert.Throws<InvalidOperationException>(() => sim.TeachFromPortfolio(original with { Day = world.CurrentDate }));
            Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.Mentor, group, request.Reader));
            Assert.Equal(skills, world.Characters[request.Reader].Skills);
            Assert.Equal(free, sim.PersonalFreeHours(world.CurrentDate));
            Assert.Equal(prior, world.History.Count);
        }

        SavePriorities(world, "waiting");
        CheckBoundary(ContactStance.WaitingForReply);
        sim.SendPrivateAccount(world.Career.LettersHome!.Single(), "The promised report arrived late.");
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        CheckBoundary(ContactStance.WillTalk);
        SavePriorities(world, "talk");
        sim.DiscussBrokenPromise(sim.ContactAfterBreach(request.Reader)!.Conversation);
        world = CoastsLoad(world);
        sim = CampaignSimulator.ForLivePilot(world);
        CheckBoundary(ContactStance.Rebuilding);
        var game = sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(game.Id, PersonalTravel.HomeTicket);
        sim.AdvanceTo(game.Date.AddDays(1));
        Assert.Equal(ContactStance.Reconnected, sim.ContactAfterBreach(request.Reader)!.Stance);
        SavePriorities(world, "reconnected");
        var lesson = sim.TeachFromPortfolio(Assert.Single(sim.PortfolioLessons(group)));
        Assert.Equal(original.Work.Source.Value, lesson.Subject);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, group);
        sim.WorkWithPupil(Assert.IsType<ReturnOffer>(sim.SharedReturn(group)));
        var final = CoastsLoad(world);
        Assert.Equal(request.Reader, final.Career!.Commitments.Last().Partner!.Pupil);
        Assert.NotEqual(me, final.Organizations[group].LeaderId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Contact_repair_needs_a_late_account_or_another_real_ground_and_blocks_repeated_calls(bool late)
    {
        var (world,sim,q)=AccountStart();
        var group=world.SelectedOrganizationId!.Value;
        var me=world.Career!.CharacterId;
        int trust()=>world.Relationships.Single(e=>e.From==q.Reader && e.To==me).Trust;
        var previous=trust();
        sim.ReplyToAccountRequest(q,true);
        sim.AdvanceTo(q.Due.AddDays(1));
        Assert.Equal(ContactStance.WaitingForReply,sim.ContactAfterBreach(q.Reader)!.Stance);
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,q.Reader));
        if(late)
        {
            sim.SendPrivateAccount(world.Career.LettersHome!.Single(),"I misunderstood the deadline.");
            Assert.Equal(ContactStance.Busy,sim.ContactAfterBreach(q.Reader)!.Stance);
            sim.AdvanceTo(q.Due.AddDays(2));
        }
        else
        {
            sim.AdvanceTo(q.Due.AddDays(8));
            var paused=sim.ContactAfterBreach(q.Reader)!;
            Assert.Equal(ContactStance.NeedsReunion,paused.Stance);
            Assert.Throws<InvalidOperationException>(()=>sim.DiscussBrokenPromise(paused.Conversation));
            var home=sim.UpcomingPersonalFixtures().First();
            sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
            sim.AdvanceTo(home.Date.AddDays(1));
        }
        var offer=sim.ContactAfterBreach(q.Reader)!;
        Assert.Equal(ContactStance.WillTalk,offer.Stance);
        Assert.True(offer.HasTime);
        Assert.Equal(late,offer.Conversation.Reunion==null);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var before=trust();
        var ledger=world.Transactions.ToArray();
        var diplomacy=world.OrganizationRelationships.ToArray();
        var talk=sim.DiscussBrokenPromise(offer.Conversation);
        Assert.Equal(before+(late?2:3),trust());
        Assert.True(trust()<previous);
        Assert.Equal(hours-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(ledger,world.Transactions);
        Assert.Equal(diplomacy,world.OrganizationRelationships);
        Assert.Null(sim.PublishedNewsItem(group,talk.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.DiscussBrokenPromise(offer.Conversation));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal(ContactStance.Rebuilding,sim.ContactAfterBreach(q.Reader)!.Stance);
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,q.Reader));
        if(late)
        {
            var match=sim.UpcomingPersonalFixtures().First();
            sim.BookPersonalTrip(match.Id,PersonalTravel.HomeTicket);
            sim.AdvanceTo(match.Date.AddDays(1));
            Assert.Equal(ContactStance.Reconnected,sim.ContactAfterBreach(q.Reader)!.Stance);
            sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,q.Reader);
        }
        sim.AdvanceTo(world.CurrentDate.AddYears(5));
        world=CoastsLoad(world);
        Assert.Single(world.Career!.ContactRepairs!);
        Assert.NotNull(world.Career.LettersHome!.Single().Missed);
        Assert.Single(world.History.Where(h=>h.Type==ContactRepair.Evidence));
    }

    [Fact]
    public void Contact_repair_after_departure_checks_history_and_preserves_a_private_breach()
    {
        var (w,sim,q)=AccountStart();
        sim.ReplyToAccountRequest(q,true);
        sim.DoCareerChoice(CareerCommitmentKind.Resign,w.SelectedOrganizationId!.Value);
        sim.AdvanceTo(q.Due.AddDays(1));
        sim.SendPrivateAccount(w.Career!.LettersHome!.Single(),"I missed the deadline.");
        sim.AdvanceTo(q.Due.AddDays(2));
        var choice=sim.ContactAfterBreach(q.Reader)!.Conversation;
        sim.DiscussBrokenPromise(choice);
        Assert.Equal(MembershipStatus.FormerMember,CoastsLoad(w).Organizations[w.SelectedOrganizationId.Value].Members[Mikhail]);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["ContactRepairs"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=129);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("ContactRepairs"));
            Reject((_,p)=>p["Day"]="2026-07-24");
            Reject((_,p)=>p["Breach"]!["Value"]=Guid.NewGuid());
            Reject((_,p)=>p["Reader"]!["Value"]=Guid.NewGuid());
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==ContactRepair.Evidence)!["RestrictedTo"]=null);
        });
    }
}
