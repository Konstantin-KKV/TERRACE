using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState BackAtBorough(bool paid,bool skipFirst=false)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var club = world.Organizations[owner].ClubId;
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Mikhail);
        for (int year=2026; year<=2027; year++)
        {
            var match = world.Fixtures.Single(f=>f.Date.Year==year && f.AwayClubId==club &&
                world.VenueOf(f).Ground=="White Borough Oval");
            game.AdvanceTo(match.Date.AddDays(-4));
            if (!skipFirst || year!=2026)
            {
                if (paid) game.BookPersonalTrip(match.Id,PersonalTravel.AwayRail);
                else game.CommitPersonalAwayDay(match.Id,AwayDayChoice.WithGroup,owner);
            }
            Assert.DoesNotContain(world.PassportStamps,s=>s.FixtureId==match.Id);
            Assert.Empty(MatchMemorySource.Available(world,Mikhail,match.Id));
            game.AdvanceTo(match.Date);
            if (year==2026) game.AdvanceTo(new DateOnly(2026,10,5));
        }
        return ReopenMotion(world);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnStamp_a_new_away_journey_links_the_earlier_visit_in_a_private_one_hour_note(bool paid)
    {
        var w = BackAtBorough(paid);
        var game = CampaignSimulator.ForLivePilot(w);
        var visits = w.PassportStamps.Where(s=>s.CharacterId==Mikhail && s.Ground=="White Borough Oval")
            .OrderBy(s=>s.Date).ToArray();
        Assert.Equal(2,visits.Length);
        var first = visits[0];
        var last = visits[1];
        var entries = game.PersonalJourneys()!.Stamps;
        Assert.Null(entries[first.FixtureId].EarlierVisit);
        Assert.Equal(first,entries[last.FixtureId].EarlierVisit);
        Assert.Equal(paid ? 1 : 0,entries[last.FixtureId].Receipts.Count);
        Assert.DoesNotContain(MatchMemorySource.Available(w,Mikhail,first.FixtureId),p=>p.Kind==MatchMemoryKind.ReturnVisit);
        var fact = Assert.Single(MatchMemorySource.Available(w,Mikhail,last.FixtureId),p=>p.Kind==MatchMemoryKind.ReturnVisit);
        Assert.Equal((first.HistoryId,last.HistoryId),(fact.Record,fact.Stamp));
        var arrival = paid ? game.RememberedBeat(Mikhail,w.Career!.Trips.Last().Id,StandMoment.Arrival)
            : game.RememberedPartyBeat(Mikhail,w.Career!.AwayDays!.Last().Outcome!.Value,StandMoment.Arrival);
        Assert.Equal(fact,arrival);
        SavePriorities(w,paid ? "paid" : "party");
        var cash = w.Transactions.Count;
        var count = w.History.Count;
        var hours = game.PersonalFreeHours(w.CurrentDate);
        var caption = "The gate where we met.";
        const PassportKeepsakeKind kind = PassportKeepsakeKind.MatchMemory;
        Assert.Throws<InvalidOperationException>(()=>game.FilePassportKeepsake(last.FixtureId,kind,caption,
            fact with {Record=last.HistoryId}));
        Assert.Equal(hours,game.PersonalFreeHours(w.CurrentDate));
        game.FilePassportKeepsake(last.FixtureId,kind,caption,fact);
        Assert.Equal(hours-1,game.PersonalFreeHours(w.CurrentDate));
        Assert.Throws<InvalidOperationException>(()=>game.FilePassportKeepsake(last.FixtureId,kind,caption,fact));
        Assert.Equal(count+2,w.History.Count);
        Assert.Equal(cash,w.Transactions.Count);
        Assert.All(w.History.TakeLast(2),r=>Assert.Empty(r.RestrictedTo!));
        game.SetPersonalMode(false);
        var dormant = ReopenMotion(w);
        var again = CampaignSimulator.ForLivePilot(dormant);
        Assert.Null(again.PersonalJourneys());
        again.SetPersonalMode(true);
        var page = Assert.Single(dormant.Career!.Keepsakes!);
        Assert.Equal(fact,page.Source);
        Assert.Equal(first,again.PersonalJourneys()!.Stamps[last.FixtureId].EarlierVisit);
        if (!paid) return;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(dormant,path,compress:false);
            var contents = File.ReadAllText(path);
            foreach (var field in new[]{"Record","Stamp","Score","Kind","Format"})
            {
                var root = JsonNode.Parse(contents)!;
                Assert.Equal(322,root["FormatVersion"]!.GetValue<int>());
                var source = root["PersonalCareer"]!["Keepsakes"]![0]!["Source"]!;
                if (field=="Format") root["FormatVersion"] = 321;
                else if (field=="Kind") source[field] = (int)MatchMemoryKind.Voices;
                else source[field]!["Value"] = field=="Record" ? last.HistoryId.Value : first.HistoryId.Value;
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void ReturnStamp_other_travellers_cannot_supply_a_missing_visit()
    {
        var w = BackAtBorough(true,true);
        var game = CampaignSimulator.ForLivePilot(w);
        var last = w.Career!.Trips.Last().FixtureId;
        Assert.Null(game.PersonalJourneys()!.Stamps[last].EarlierVisit);
        Assert.DoesNotContain(MatchMemorySource.Available(w,Mikhail,last),s=>s.Kind==MatchMemoryKind.ReturnVisit);
        SavePriorities(w,"new");
    }
}

public sealed partial class ItineraryTests
{
    [Fact]
    public void ReturnStamp_two_admissions_during_one_stay_are_not_two_journeys()
    {
        var (world, sim, _, first, last) = SetUp(second:0);
        sim.BookItinerary(first.Id,last.Id);
        sim.AdvanceTo(last.Date);
        var after = RoundTrip(world);
        var lastEntry = CampaignSimulator.ForLivePilot(after).PersonalJourneys()!.Stamps[last.Id];
        Assert.Equal(first.Id,lastEntry.LinkedVisit);
        Assert.Null(lastEntry.EarlierVisit);
        Assert.DoesNotContain(MatchMemorySource.Available(after,after.Career!.CharacterId,last.Id),
            s=>s.Kind==MatchMemoryKind.ReturnVisit);
    }
}
