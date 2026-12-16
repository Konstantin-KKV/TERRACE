using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(ReaderReaction.Thanks)]
    [InlineData(ReaderReaction.OtherVoices)]
    public void Reactions_bind_to_the_exact_version_and_exclude_other_uses_of_the_same_letter(ReaderReaction reaction)
    {
        var (world,sim,game,letter)=SharedLetter();
        var old=sim.ReaderChoices(game.Id)!;
        var edited=sim.ClarifyDispatch(game.Id,"The singing began much earlier.");
        Assert.Throws<InvalidOperationException>(()=>sim.ReactToReader(old,reaction));
        var offer=sim.ReaderChoices(game.Id)!;
        Assert.Throws<InvalidOperationException>(()=>sim.ReactToReader(offer,(ReaderReaction)100));
        sim.MuteReader(letter.Reader,true);
        Assert.Throws<InvalidOperationException>(()=>sim.ReactToReader(offer,reaction));
        sim.MuteReader(letter.Reader,false);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var authority=world.Organizations[world.SelectedOrganizationId!.Value];
        var prior=world.Transactions.ToArray();
        var relations=world.Relationships.ToArray();
        var result=sim.ReactToReader(offer,reaction);
        Assert.Null(result.Copy);
        Assert.Null(result.Meeting);
        Assert.Equal(edited.Correction!.Id,result.Correction);
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(relations,world.Relationships);
        Assert.Equal(prior,world.Transactions);
        Assert.Equal(authority,world.Organizations[authority.Id]);
        Assert.Null(sim.ReaderChoices(game.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.ReactToReader(offer,reaction));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReader(offer,"One more answer."));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReader(offer,null));
        var restored=CivicSave(world);
        var replay=new CampaignSimulator(restored);
        Assert.Equal(reaction,replay.PublishedResponse(letter.Id)!.Reaction);
        var witness=Assert.Single(PublicIndex(restored).Read(new(AccountKind.Reader,letter.Reader.Value),0));
        Assert.Equal(reaction,witness.Answer!.Reaction);
        Assert.Null(witness.Answer.Copy);
        Assert.Equal(result,restored.Career!.ResponseTo(letter.Id));
        Assert.True(result.Applies(result.Day.AddDays(28)));
        Assert.False(result.Applies(result.Day.AddDays(29)));
        Assert.False(result.Applies(result.Day));
    }

    [Theory]
    [InlineData(ReaderReaction.Thanks,true)]
    [InlineData(ReaderReaction.OtherVoices,false)]
    public void Reactions_next_paid_trip_changes_available_witness_after_reload(ReaderReaction reaction,bool returns)
    {
        var (world,sim,game,letter)=SharedLetter();
        var next=sim.UpcomingPersonalFixtures().First();
        var group=world.SelectedOrganizationId!.Value;
        sim.ReactToReader(sim.ReaderChoices(game.Id)!,reaction);
        sim.SetPersonalMode(false);
        sim.ConfirmMatchdayPlan(group,next.Id,MatchdayPlanCatalog.AwayRail);
        sim.SetPersonalMode(true);
        var offer=sim.PersonalTripOffers(next.Id).First(o=>o.UnavailableReason==null);
        sim.BookPersonalTrip(next.Id,offer.Travel);
        var loaded=CivicSave(world);
        var play=new CampaignSimulator(loaded);
        play.AdvanceTo(next.Date.AddDays(1));
        Assert.Contains(loaded.PassportStamps,s=>s.FixtureId==next.Id && s.CharacterId==letter.Reader);
        play.DraftDispatch(next.Id,PressDesk.InTheEnd,"An away report from the second match.");
        play.PublishDispatch(next.Id);
        play.ShareDispatch(next.Id);
        play.AdvanceTo(loaded.CurrentDate.AddDays(1));
        var final=CivicSave(loaded);
        var copy=final.Career!.Press!.Reports.Single(r=>r.Fixture==next.Id);
        Assert.Equal(returns,copy.Post!.Reply?.Reader==letter.Reader);
        Assert.Equal(2,final.Transactions.Count(t=>t.Category=="Personal: Match report"));
        if (returns)
        {
            // Even a forged matching caption must not make a contradictory later letter legal.
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(final,path);
                var j=JsonNode.Parse(File.ReadAllText(path))!;
                var old=Assert.Single(final.Career.Responses!);
                var fake=old with {Reaction=ReaderReaction.OtherVoices};
                j["PersonalCareer"]!["Responses"]![0]!["Reaction"]=(int)ReaderReaction.OtherVoices;
                j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<Guid>()==old.Record.Value)!["Description"]=fake.Caption();
                File.WriteAllText(path,j.ToJsonString());
                var error=Assert.Throws<InvalidDataException>(()=>store.Load(path));
                Assert.Contains("giving other readers",error.Message);
            });
        }
        Console.WriteLine($"BOARD_ROTATION {reaction} returning={returns} letters={final.Career.Press.Reports.Count(r=>r.Post?.Reply!=null)} away={copy.Score}");
    }

    [Fact]
    public void Reactions_expire_and_reject_a_forged_action_date_or_extra_text()
    {
        var (world,sim,game,letter)=SharedLetter();
        var before=sim.ReaderChoices(game.Id)!;
        sim.AdvanceTo(letter.Day.AddDays(7));
        Assert.Throws<InvalidOperationException>(()=>sim.ReactToReader(before,ReaderReaction.Thanks));
        sim.ReactToReader(sim.ReaderChoices(game.Id)!,ReaderReaction.OtherVoices);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            string original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Copy","Missing","Action","Unknown","Future","Meeting"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(107,j["FormatVersion"]!.GetValue<int>());
                var choice=j["PersonalCareer"]!["Responses"]![0]!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=106;break;
                    case "Copy":choice["Copy"]="Another answer.";break;
                    case "Missing":choice["Reaction"]=null;break;
                    case "Action":choice["Reaction"]=0;break;
                    case "Unknown":choice["Reaction"]=999;break;
                    case "Future":choice["Day"]=world.CurrentDate.AddDays(1).ToString("yyyy-MM-dd");break;
                    default:choice["Meeting"]=choice["Post"]!.DeepClone();break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(ReaderReaction.Thanks)]
    [InlineData(ReaderReaction.OtherVoices)]
    public void Reactions_only_reorder_real_witnesses_in_an_expanded_party(ReaderReaction reaction)
    {
        var (world,sim,game,first)=SharedLetter();
        var group=world.SelectedOrganizationId!.Value;
        var away=sim.UpcomingPersonalFixtures().First();
        sim.ReactToReader(sim.ReaderChoices(game.Id)!,reaction);
        sim.SetPersonalMode(false);
        var extra=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"));
        sim.RecruitMember(group,extra);
        sim.ConfirmMatchdayPlan(group,away.Id,MatchdayPlanCatalog.AwayRail);
        sim.SetPersonalMode(true);
        var trip=sim.PersonalTripOffers(away.Id).First(o=>o.UnavailableReason==null);
        sim.BookPersonalTrip(away.Id,trip.Travel);
        sim.AdvanceTo(away.Date.AddDays(1));
        sim.DraftDispatch(away.Id,PressDesk.InTheEnd,"Behind the away goal.");
        sim.PublishDispatch(away.Id);
        sim.ShareDispatch(away.Id);
        sim.AdvanceTo(away.Date.AddDays(2));
        var active=CivicSave(world);
        var second=active.Career!.Press!.Reports.Single(r=>r.Fixture==away.Id).Post!.Reply;
        Assert.NotNull(second);
        Assert.Equal(reaction==ReaderReaction.Thanks ? first.Reader : extra,second.Reader);
        Assert.Contains(active.PassportStamps,s=>s.FixtureId==away.Id && s.CharacterId==second.Reader);
        var next=new CampaignSimulator(active);
        var estimate=next.QuotePublication(away.Id,8,3);
        Assert.Equal(reaction==ReaderReaction.Thanks ? 1 : 2,estimate.Readers);
        Console.WriteLine($"BOARD_EXPANDED {reaction} readers={estimate.Readers} low={estimate.Low} high={estimate.High}");
    }

    [Theory]
    [InlineData(28,false)]
    [InlineData(29,true)]
    public void Reactions_turn_expires_on_the_morning_after_four_weeks(int offset,bool returns)
    {
        var (world,sim,game,witness)=SharedLetter();
        var mark=sim.ReactToReader(sim.ReaderChoices(game.Id)!,ReaderReaction.OtherVoices);
        var group=world.SelectedOrganizationId!.Value;
        var next=sim.UpcomingPersonalFixtures().First(f=>f.HomeClubId==world.Organizations[group].ClubId);
        sim.SetPersonalMode(false);
        sim.ConfirmMatchdayPlan(group,next.Id,MatchdayPlanCatalog.HomeBanner);
        sim.SetPersonalMode(true);
        sim.BookPersonalTrip(next.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(mark.Day.AddDays(offset-1));
        sim.DraftDispatch(next.Id,PressDesk.InTheEnd,"The stand at home in August.");
        sim.PublishDispatch(next.Id);
        sim.ShareDispatch(next.Id);
        sim.AdvanceTo(mark.Day.AddDays(offset));
        var active=CivicSave(world);
        Assert.Contains(active.PassportStamps,s=>s.FixtureId==next.Id && s.CharacterId==witness.Reader);
        var post=active.Career!.Press!.Reports.Single(r=>r.Fixture==next.Id).Post!;
        Assert.Equal(returns,post.Reply?.Reader==witness.Reader);
    }
}
