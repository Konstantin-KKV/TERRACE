using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,Fixture Fixture,ReaderLetter Letter) SharedLetter()
    {
        var (world,sim,game)=ReportStart(true);
        sim.AdvanceTo(game.Date);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"The stand sang after the whistle.");
        Assert.Null(sim.ReaderChoices(game.Id));
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id);
        Assert.Null(sim.ReaderChoices(game.Id));
        sim.AdvanceTo(game.Date.AddDays(1));
        var letter=Assert.Single(sim.SignedReports()).Post!.Reply!;
        Assert.NotNull(letter);
        return (world,sim,game,letter);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void One_letter_one_response_public_or_personal_and_correction_order_survives_reload(bool meet,bool before)
    {
        var (world,sim,fixture,letter)=SharedLetter();
        var heard=sim.ReaderChoices(fixture.Id)!;
        Assert.NotNull(heard.Meeting);
        const string corrected="The singing started earlier.";
        const string text="Thank you for checking that moment.";
        if (before)
        {
            sim.ClarifyDispatch(fixture.Id,corrected);
            Assert.Throws<InvalidOperationException>(()=>sim.AnswerReader(heard,text));
        }
        var offer=sim.ReaderChoices(fixture.Id)!;
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var cash=world.PersonalBalance(Mikhail);
        var ties=world.Relationships.ToArray();
        var group=world.Organizations[offer.Meeting!.Value];
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReader(offer," "));
        var answer=sim.AnswerReader(offer,meet ? null : text);
        Assert.Equal(before,answer.Correction!=null);
        Assert.Equal(meet,answer.Meeting!=null);
        Assert.Equal(cash,world.PersonalBalance(Mikhail));
        Assert.Equal(hours-(meet?2:1),sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(group,world.Organizations[group.Id]);
        Assert.Null(sim.ReaderChoices(fixture.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReader(offer,meet ? text : null));
        if (!before) sim.ClarifyDispatch(fixture.Id,corrected);
        if (meet)
        {
            var then=ties.SingleOrDefault(r=>r.From==letter.Reader && r.To==Mikhail)?.Trust??0;
            Assert.True(world.Relationships.Single(r=>r.From==letter.Reader && r.To==Mikhail).Trust>then);
            var held=Assert.Single(world.Career!.Commitments,c=>c.RecordId==answer.Meeting);
            Assert.Equal(2,held.Hours);
            Assert.Empty(world.History.Single(h=>h.Id==answer.Meeting).RestrictedTo!);
        }
        else Assert.Equal(ties,world.Relationships);
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(world,path,compress:true);
            var active=store.Load(path);
            var live=CampaignSimulator.ForLivePilot(active);
            Assert.Equal(answer,active.Career!.ResponseTo(letter.Id));
            Assert.Contains(live.PersonalHistory(Mikhail),h=>h.Id==answer.Record);
            Assert.DoesNotContain(live.PersonalHistory(letter.Reader),h=>h.Id==answer.Record || h.Id==answer.Meeting);
            live.SetPersonalMode(false);
            if (meet) Assert.Null(live.PublishedResponse(letter.Id));
            else
            {
                var post=live.PublishedResponse(letter.Id)!;
                Assert.Equal(text,post.Copy);
                Assert.Equal(answer.Correction,post.Correction);
                Assert.Equal(letter.Id,post.Letter);
            }
            Assert.Equal(letter,Assert.Single(live.SignedReports(true)).Post!.Reply);
        });
    }

    [Fact]
    public void Muting_a_witness_is_local_and_reversible_but_cannot_extend_the_reply_period()
    {
        var (world,sim,fixture,letter)=SharedLetter();
        Assert.Throws<InvalidOperationException>(()=>sim.MuteReader(Mikhail,true));
        var shown=sim.ReaderChoices(fixture.Id)!;
        sim.MuteReader(letter.Reader,true);
        Assert.Null(sim.ReaderChoices(fixture.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReader(shown,"A stale reply."));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var saved=store.Load(path);
            Assert.True(saved.Career!.Muted(letter.Reader));
            var live=CampaignSimulator.ForLivePilot(saved);
            Assert.Equal(letter,Assert.Single(live.SignedReports(true)).Post!.Reply);
            live.MuteReader(letter.Reader,false);
            Assert.Null(saved.Career.MutedReaders);
            Assert.Equal(shown,live.ReaderChoices(fixture.Id));
            live.AdvanceTo(letter.Day.AddDays(ReaderResponse.Days+1));
            Assert.Null(live.ReaderChoices(fixture.Id));
            Assert.Throws<InvalidOperationException>(()=>live.AnswerReader(shown,null));
        });
    }

    [Fact]
    public void Board_proof_rejects_crossed_letters_forged_visibility_and_silent_rewrites()
    {
        var (world,sim,fixture,letter)=SharedLetter();
        var answer=sim.AnswerReader(sim.ReaderChoices(fixture.Id)!,null);
        sim.MuteReader(letter.Reader,true);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            string original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Copy","Post","Letter","Meeting","Day","Visibility","Quiet","Repeat","Reply"})
            {
                var j=JsonNode.Parse(original)!;
                var fan=j["PersonalCareer"]!;
                var response=fan["Responses"]![0]!;
                switch(field)
                {
                    case "Format": j["FormatVersion"]=103;break;
                    case "Copy":response["Copy"]="Publish this meeting";break;
                    case "Day":response["Day"]="2026-07-01";break;
                    case "Reply":fan["Responses"]=null;break;
                    case "Visibility":j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<Guid>()==answer.Meeting!.Value.Value)!["RestrictedTo"]=null;break;
                    case "Quiet":fan["MutedReaders"]![0]!["Value"]=Mikhail.Value;break;
                    case "Repeat":fan["Responses"]!.AsArray().Add(response.DeepClone());break;
                    default:response[field]!["Value"]=Guid.Empty;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
