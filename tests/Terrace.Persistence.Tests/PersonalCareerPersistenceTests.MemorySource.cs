using System.Text.Json;
using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(MatchMemoryKind.Welcome)]
    [InlineData(MatchMemoryKind.Interval)]
    [InlineData(MatchMemoryKind.Display)]
    [InlineData(MatchMemoryKind.Voices)]
    public void Match_memory_uses_one_real_event_and_one_hour_even_after_reload(MatchMemoryKind kind)
    {
        var (world,play,game,group)=HomeDesk();
        play.SetPersonalMode(false);
        play.PrepareChant(group,game.Id,ChantCatalog.NorthBankPulse);
        play.SetPersonalMode(true);
        var personal=kind is MatchMemoryKind.Welcome or MatchMemoryKind.Interval;
        if(personal) play.ChooseWelcome(play.WelcomeDesk(game.Id)!);
        var peer=play.IntervalOffers(game.Id).First();
        play.ArrangeInterval(peer);
        Assert.Empty(MatchMemorySource.Available(world,Mikhail,game.Id));
        play.AdvanceTo(game.Date.AddDays(1));
        var choices=MatchMemorySource.Available(world,Mikhail,game.Id);
        if(personal)
        {
            Assert.Contains(choices,c=>c.Kind==MatchMemoryKind.Welcome);
            Assert.Contains(choices,c=>c.Kind==MatchMemoryKind.Interval);
        }
        var source=Assert.Single(choices,c=>c.Kind==kind);
        var beat = kind switch
        {
            MatchMemoryKind.Welcome => StandMoment.Arrival,
            MatchMemoryKind.Interval => StandMoment.Interval,
            MatchMemoryKind.Display => StandMoment.Display,
            _ => StandMoment.Play
        };
        Assert.Equal(source,play.RememberedBeat(Mikhail,peer.Ticket,beat));
        Assert.Null(play.RememberedBeat(peer.Peer,peer.Ticket,beat));
        var record=kind switch
        {
            MatchMemoryKind.Welcome=>world.History.Single(e=>e.Type==WelcomeShift.Settlement).Id,
            MatchMemoryKind.Interval=>world.History.Single(e=>e.Type==IntervalMeeting.Settlement).Id,
            MatchMemoryKind.Display=>play.ChoreographyFor(group,game.Id)!.Outcome!.HistoryId,
            _=>world.ChantPlans.Single(c=>c.FixtureId==game.Id && c.OrganizationId==group).Outcome!.HistoryId
        };
        var stamp=world.PassportStamps.Single(s=>s.CharacterId==Mikhail && s.FixtureId==game.Id);
        Assert.Equal(game.Id,source.Fixture);
        Assert.Equal(record,source.Record);
        Assert.Equal(stamp.HistoryId,source.Stamp);
        Assert.Single(world.History,h=>h.Type=="FixtureResult" && h.Id==source.Score &&
            h.RelatedEntityIds.Contains(game.Id.Value));
        Assert.DoesNotContain(MatchMemorySource.Available(world,peer.Peer,game.Id),
            c=>c.Kind is MatchMemoryKind.Interval or MatchMemoryKind.Welcome);

        var hours=play.PersonalHoursBalance(world.CurrentDate);
        var count=world.History.Count;
        const string caption="Помню тот вечер на трибуне.";
        const PassportKeepsakeKind memory=PassportKeepsakeKind.MatchMemory;
        foreach(var wrong in new[]{source with {Stamp=default}, source with {Score=source.Record},
            source with {Record=source.Score}, source with {Fixture=default}})
            Assert.Throws<InvalidOperationException>(()=>play.FilePassportKeepsake(game.Id,memory,caption,wrong));
        Assert.Throws<InvalidOperationException>(()=>play.FilePassportKeepsake(game.Id,PassportKeepsakeKind.TicketCollection,caption,source));
        Assert.Equal(count,world.History.Count);
        Assert.Equal(hours,play.PersonalHoursBalance(world.CurrentDate));
        play.FilePassportKeepsake(game.Id,memory,caption,source);
        Assert.Throws<InvalidOperationException>(()=>play.FilePassportKeepsake(game.Id,memory,caption,source));
        Assert.Throws<InvalidOperationException>(()=>play.FilePassportKeepsake(game.Id,memory,"Another memory"));
        Assert.Equal(hours-1,play.PersonalHoursBalance(world.CurrentDate));
        var note=Assert.Single(world.Career!.Keepsakes!);
        Assert.Equal(source,note.Source);
        var proof=Assert.Single(play.PersonalHistory(Mikhail),h=>h.Id==note.HistoryId);
        Assert.Empty(proof.RestrictedTo!);
        Assert.DoesNotContain(play.PersonalHistory(peer.Peer),h=>h.Id==note.HistoryId);
        var resumed=CoastsLoad(world);
        var live=CampaignSimulator.ForLivePilot(resumed);
        Assert.Equal(hours-1,live.PersonalHoursBalance(resumed.CurrentDate));
        live.AdvanceTo(game.Date.AddDays(42));
        var final=CoastsLoad(resumed);
        Assert.Equal(note,Assert.Single(final.Career!.Keepsakes!));
        Assert.Single(final.History,h=>h.Id==proof.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Match_memory_does_not_invent_a_meeting_or_attendance(bool separated)
    {
        var (world,play,game,_)=HomeDesk();
        play.ArrangeInterval(play.IntervalOffers(game.Id).First());
        if(separated) play.ExchangeHome(Section(play,game,HomeSection.Gallery).Option!);
        else
        {
            play.AdvanceTo(game.Date.AddDays(-1));
            world.Career!.Health=1;
        }
        play.AdvanceTo(game.Date.AddDays(1));
        var choices=MatchMemorySource.Available(world,Mikhail,game.Id);
        Assert.DoesNotContain(choices,c=>c.Kind==MatchMemoryKind.Interval);
        const PassportKeepsakeKind memory=PassportKeepsakeKind.MatchMemory;
        const string text="View from the gallery";
        if(!separated)
        {
            Assert.Empty(choices);
            Assert.Throws<InvalidOperationException>(()=>play.FilePassportKeepsake(game.Id,memory,text));
            return;
        }
        Assert.Equal(IntervalResult.Separated,world.Career!.Trips.Single().Interval!.End!.Result);
        play.FilePassportKeepsake(game.Id,memory,text);
        var note=Assert.Single(CoastsLoad(world).Career!.Keepsakes!);
        Assert.Null(note.Source);
        Assert.Equal(text,note.Caption);
    }

    [Fact]
    public void Match_memory_rejects_receipt_swaps_forged_private_text_and_reordered_history()
    {
        var (world,play,game,_) = HomeDesk();
        play.ChooseWelcome(play.WelcomeDesk(game.Id)!);
        play.ArrangeInterval(play.IntervalOffers(game.Id).First());
        play.AdvanceTo(game.Date.AddDays(2));
        var facts=MatchMemorySource.Available(world,Mikhail,game.Id);
        var moment=facts.Single(t=>t.Kind==MatchMemoryKind.Interval);
        var other=facts.Single(t=>t.Kind==MatchMemoryKind.Welcome);
        const string privateText="Under the stand, out of the rain.";
        play.FilePassportKeepsake(game.Id,PassportKeepsakeKind.MatchMemory,privateText,moment);
        var proof=Assert.Single(world.History,h=>h.Type==MatchMemorySource.Evidence);
        Assert.Empty(proof.RestrictedTo!);
        Assert.DoesNotContain(world.History,h=>h.Description.Contains(privateText));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Page(JsonNode j)=>j["PersonalCareer"]!["Keepsakes"]![0]!;
            JsonNode Record(JsonNode j)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==MatchMemorySource.Evidence)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=163,
                j=>Page(j)["Source"]=null,
                j=>Page(j)["Caption"]="Somebody else wrote this",
                j=>Page(j)["Kind"]=(int)PassportKeepsakeKind.TravelNotes,
                j=>Page(j)["Source"]!["Stamp"]!["Value"]=Guid.Empty,
                j=>Page(j)["Source"]!["Score"]!["Value"]=Guid.Empty,
                j=>Page(j)["Source"]=JsonSerializer.SerializeToNode(other),
                j=>Record(j)["RestrictedTo"]=null,
                j=>Record(j)["RelatedEntityIds"]![4]=Guid.Empty,
                j=>{var a=j["History"]!.AsArray();var row=Record(j);a.Remove(row);a.Insert(0,row);}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(164,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
        play.AdvanceTo(game.Date.AddYears(5));
        var later=CoastsLoad(world);
        Assert.Equal(moment,Assert.Single(later.Career!.Keepsakes!).Source);
        Assert.Equal(proof.Id,Assert.Single(later.History,e=>e.Type==MatchMemorySource.Evidence).Id);
    }
}
