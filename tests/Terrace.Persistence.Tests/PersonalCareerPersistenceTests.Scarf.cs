using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, Fixture Home, GoodsSale Sale) ScarfStart(int seed=99)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var home=sim.UpcomingMatchdays(group).First();
        var stripe=new DesignElement(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
            { SecondaryColour=DesignColour.White };
        var first=sim.SaveStandDesign(group,null,"North",StandSurface.LowerId,[stripe],Mikhail);
        var cut=new GoodsProof(first.Id,1,GoodsKind.Scarf,true,DesignColour.Red,DesignColour.White,"Край трибуны",Mikhail);
        var job=sim.CommissionGoods(sim.QuoteGoods(group,cut,3),true);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var stop = Assert.IsType<GoodsStopQuote>(Assert.Single(world.GoodsRuns).StopQuote);
        Assert.Equal(job.Rate.Unit*2,stop.Refund);
        sim.StopGoods(stop);
        sim.BeginPersonalCareer(Mikhail);
        var sale=sim.BuyCounterCopy(sim.QuoteCounter(job.Id)!);
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        return (world,sim,home,sale);
    }

    [Theory]
    [InlineData(11,false)]
    [InlineData(160,true)]
    public void Scarf_stays_with_its_owner_and_wears_only_once_per_actual_match(int seed,bool rain)
    {
        var (world,sim,f,sale)=ScarfStart(seed);
        Assert.Equal(rain,StandConditions.For(world,f).Sky==StandSky.Rain);
        // An autonomous plan can admit the buyer with the group. Reserve a
        // separate end for the first wear to exercise the personal stamp.
        sim.ExchangeHome(Section(sim,f,HomeSection.Public).Option!);
        var before=world.Transactions.ToArray();
        var offer=Assert.Single(sim.ScarfOffers(f.Id));
        Assert.Equal(sale.Item,offer.Item);
        Assert.Equal(100,offer.Condition);
        Assert.Throws<InvalidOperationException>(()=>sim.PackScarf(offer with { Scarf=offer.Scarf with { Item=Guid.Empty } }));
        sim.PackScarf(offer);
        Assert.Throws<InvalidOperationException>(()=>sim.PackScarf(offer));
        Assert.Equal(before,world.Transactions);
        var next=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(next);
        Assert.Empty(play.ScarfOffers(f.Id));
        var later=play.UpcomingPersonalFixtures().First(g=>g.Date>f.Date && g.HomeClubId==f.HomeClubId);
        play.BookPersonalTrip(later.Id,PersonalTravel.HomeTicket);
        Assert.Empty(play.ScarfOffers(later.Id));
        play.AdvanceTo(f.Date);
        var worn=CoastsLoad(next);
        var live=CampaignSimulator.ForLivePilot(worn);
        var scarf=worn.Career!.Trips[0].Scarf!;
        Assert.Equal(ScarfResult.Worn,scarf.End!.Result);
        Assert.Equal(rain ? 85 : 90,scarf.End.After);
        Assert.Equal(PersonalTripResult.Attended,worn.Career.Trips[0].Result);
        Assert.Equal(worn.Career.Trips[0].OutcomeId,scarf.End.Stamp);
        Assert.Equal(worn.Career.Trips[0].OutcomeId,scarf.End.Source);
        var again=Assert.Single(live.ScarfOffers(later.Id));
        Assert.Equal(sale.Item,again.Item);
        Assert.Equal(scarf.End.After,again.Condition);
        live.PackScarf(again);
        live.SetPersonalMode(false);
        live.AdvanceTo(later.Date.AddDays(2));
        var twice=CoastsLoad(worn);
        var total=scarf.End.After-(MatchWeather.For(twice,later).Rain ? 15 : 10);
        Assert.Equal(total,ScarfTrip.Condition(twice.Career!,sale.Item));
        Assert.Equal(2,twice.History.Count(e=>e.Type==ScarfTrip.Settlement && e.RestrictedTo is {Count:0}));
        var run=Assert.Single(twice.GoodsRuns);
        Assert.Equal(sale,run.Sale);
        Assert.Equal(0,run.Stock);
        Assert.Equal(sale.Item,Assert.Single(Assert.Single(run.Lots).Items));
        Assert.Single(twice.Transactions,t=>t.Id==sale.PersonalDebit);
        Assert.Single(twice.Transactions,t=>t.Id==sale.GroupCredit);
        Assert.Equal(1,run.Proof.Revision);
        CampaignSimulator.ForLivePilot(twice).AdvanceTo(later.Date.AddYears(5));
        Assert.Equal(total,ScarfTrip.Condition(CoastsLoad(twice).Career!,sale.Item));
    }

    [Theory]
    [InlineData(ScarfResult.Missed)]
    [InlineData(ScarfResult.Worn)]
    [InlineData(ScarfResult.Returned)]
    public void Scarf_requires_a_real_entry_even_if_the_group_books_a_place(ScarfResult expected)
    {
        var (w,sim,f,sale)=ScarfStart();
        var group=w.SelectedOrganizationId!.Value;
        sim.PackScarf(sim.ScarfOffers(f.Id).Single());
        sim.SetPersonalMode(false);
        sim.ConfirmMatchdayPlan(group,f.Id,MatchdayPlanCatalog.HomeBanner);
        if (expected==ScarfResult.Returned)
        {
            var policy=sim.FollowClubTransition(group);
            sim.AdvanceTo(policy.TransferOn);
            sim.SetPersonalMode(true);
            sim.ReturnPersonalTicket(f.Id,sim.PreviewTicketReturn(f.Id)!);
        }
        else if (expected==ScarfResult.Missed)
        {
            sim.AdvanceTo(f.Date.AddDays(-1));
            w.Career!.Health=1;
        }
        sim.AdvanceTo(f.Date.AddDays(1));
        var saved=CoastsLoad(w);
        var ticket=saved.Career!.Trips[0];
        var end=ticket.Scarf!.End!;
        Assert.Equal(expected,end.Result);
        Assert.Single(saved.History,h=>h.Type==ScarfTrip.Settlement);
        if (expected==ScarfResult.Worn)
        {
            var stamp=saved.PassportStamps.Single(s=>s.FixtureId==f.Id && s.CharacterId==Mikhail);
            Assert.Equal(stamp.HistoryId,end.Stamp);
            Assert.NotNull(stamp.PlanId);
            Assert.True(end.After<100);
        }
        else
        {
            Assert.Null(end.Stamp);
            Assert.Equal(100,ScarfTrip.Condition(saved.Career,sale.Item));
        }
    }

    [Fact]
    public void Scarf_ledger_rejects_forged_condition_and_substitution_after_transfer()
    {
        var (w,sim,f,_)=ScarfStart();
        sim.PackScarf(sim.ScarfOffers(f.Id).Single());
        sim.AdvanceTo(f.Date);
        WithSave(path=>
        {
            var file=new JsonCampaignStore();
            file.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Stub(JsonNode j)=>j["PersonalCareer"]!["Trips"]![0]!["Scarf"]!;
            JsonNode Note(JsonNode j)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==ScarfTrip.Settlement)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=164,
                j=>Stub(j)["Item"]=Guid.Empty,
                j=>Stub(j)["Sale"]!["Value"]=Guid.Empty,
                j=>Stub(j)["Revision"]=2,
                j=>Stub(j)["Before"]=40,
                j=>Stub(j)["End"]!["After"]=100,
                j=>Stub(j)["End"]!["Stamp"]=null,
                j=>Note(j)["RestrictedTo"]=null,
                j=>{
                    var a=j["History"]!.AsArray();
                    var sale=a.First(h=>h!["Type"]!.GetValue<string>()==GoodsRun.Sold);
                    var batch=a.First(h=>h!["Type"]!.GetValue<string>()==GoodsRun.Delivered);
                    a.Remove(sale);
                    a.Insert(a.IndexOf(batch),sale);
                },
                j=>{var a=j["History"]!.AsArray();var row=Note(j);a.Remove(row);a.Insert(0,row);}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(165,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>file.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scarf_boycott_reply_survives_reload_before_match_and_only_actual_entry_wears_the_copy(bool alone)
    {
        var (world,play,game,sale)=ScarfStart();
        var group=world.SelectedOrganizationId!.Value;
        play.PackScarf(Assert.Single(play.ScarfOffers(game.Id)));
        play.SetPersonalMode(false);
        var change=play.FollowClubTransition(group);
        play.AdvanceTo(change.TransferOn);
        play.RecruitMember(group,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007")));
        play.RequestSupporterCredentials(group);
        Assert.True(play.ProposeBoycott(group).Approved);
        play.SetPersonalMode(true);
        var reply=play.ReplyToBoycott(play.PreviewBoycottReply(game.Id)!,alone);
        var pending=CoastsLoad(world);
        var packed=Assert.Single(pending.Career!.Trips).Scarf!;
        Assert.Equal(alone,packed.End==null);
        CampaignSimulator.ForLivePilot(pending).AdvanceTo(game.Date);
        var final=CoastsLoad(pending);
        var ticket=Assert.Single(final.Career!.Trips);
        var end=ticket.Scarf!.End!;
        Assert.Single(final.History,h=>h.Type==ScarfTrip.Settlement);
        Assert.Equal(alone ? ScarfResult.Worn : ScarfResult.StayedAway,end.Result);
        Assert.Equal(alone ? game.Date : reply.On,end.Day);
        Assert.Equal(alone ? ticket.OutcomeId!.Value : reply.Evidence(Mikhail,ticket).Id,end.Source);
        Assert.Equal(alone,end.Stamp!=null);
        Assert.Equal(alone ? (MatchWeather.For(final,game).Rain ? 85 : 90) : 100,end.After);
        Assert.Equal(sale,Assert.Single(final.GoodsRuns).Sale);
        Assert.DoesNotContain(final.Transactions,t=>t.Category==PersonalRefund.Category);
    }

    [Fact]
    public void Scarf_out_of_order_bookings_can_return_the_later_trip_then_pack_the_earlier_one_on_the_same_day()
    {
        var (world,play,home,sale)=ScarfStart();
        var away=play.UpcomingPersonalFixtures().First(f=>f.AwayClubId==home.HomeClubId);
        play.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        var unreviewed=play.PreviewTicketReturn(away.Id)!;
        play.PackScarf(Assert.Single(play.ScarfOffers(away.Id)));
        Assert.Empty(play.ScarfOffers(home.Id));
        Assert.Throws<InvalidOperationException>(()=>play.ReturnPersonalTicket(away.Id,unreviewed));
        var refund=play.PreviewTicketReturn(away.Id)!;
        play.ReturnPersonalTicket(away.Id,refund);
        var receipt=Assert.Single(refund.Tickets);
        var reloaded=CoastsLoad(world);
        var resumed=CampaignSimulator.ForLivePilot(reloaded);
        var next=Assert.Single(resumed.ScarfOffers(home.Id));
        Assert.Equal(sale.Item,next.Item);
        Assert.Equal(100,next.Condition);
        resumed.PackScarf(next);
        var pending=CoastsLoad(reloaded);
        CampaignSimulator.ForLivePilot(pending).AdvanceTo(away.Date.AddDays(1));
        var final=CoastsLoad(pending);
        var trips=final.Career!.Trips;
        var used=trips.Single(t=>t.FixtureId==home.Id).Scarf!;
        var returned=trips.Single(t=>t.FixtureId==away.Id).Scarf!;
        Assert.Equal(new ScarfEnd(used.Packed,ScarfResult.Returned,receipt.Receipt,null,100),returned.End);
        Assert.Equal(ScarfResult.Worn,used.End!.Result);
        Assert.Equal(used.End.After,ScarfTrip.Condition(final.Career,sale.Item));
        Assert.Equal(2,final.History.Count(e=>e.Type==ScarfTrip.Settlement));
        Assert.Single(final.Transactions,t=>t.Id==receipt.Credit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Scarf_away_rail_wear_requires_a_stamp_after_a_work_schedule_change(bool conflict)
    {
        var (world,play,home,sale)=ScarfStart();
        var away=play.UpcomingPersonalFixtures().First(f=>f.AwayClubId==home.HomeClubId);
        play.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        play.PackScarf(Assert.Single(play.ScarfOffers(away.Id)));
        if(conflict) play.ChangePersonalEmployment(PersonalEmployment.FullTime);
        var pending=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(pending).AdvanceTo(away.Date);
        var final=CoastsLoad(pending);
        var ticket=final.Career!.Trips.Single(t=>t.FixtureId==away.Id);
        var stamp=final.PassportStamps.SingleOrDefault(s=>s.FixtureId==away.Id && s.CharacterId==Mikhail);
        var end=ticket.Scarf!.End!;
        Assert.Equal(conflict,stamp==null);
        Assert.Equal(conflict ? ScarfResult.Missed : ScarfResult.Worn,end.Result);
        Assert.Equal(stamp?.HistoryId,end.Stamp);
        Assert.Equal(conflict ? 100 : MatchWeather.For(final,away).Rain ? 85 : 90,ScarfTrip.Condition(final.Career,sale.Item));
        Assert.Single(final.History,h=>h.Type==ScarfTrip.Settlement);
    }
}
