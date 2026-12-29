using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Stand_gate_uses_real_signature_ratio_and_keeps_health_out_of_the_mandate()
    {
        MatchdaySequence Show(bool alone,bool sick)
        {
            var (w,sim,f,id)=PaidPledge();
            var before=sim.StandSequence(id,f.Id);
            Assert.Null(before.Gate);
            sim.ReplyToBoycott(sim.PreviewBoycottReply(f.Id)!,alone);
            Assert.Null(sim.StandSequence(id,f.Id).Gate);
            sim.AdvanceTo(f.Date.AddDays(-1));
            if(sick) w.Career!.Health=1;
            sim.AdvanceTo(f.Date);
            int debits=w.Transactions.Count;
            int events=w.History.Count;
            var day=sim.StandSequence(id,f.Id);
            Assert.Equal(FixturePressure.Boycott,day.Pressure);
            Assert.Equal(new StandGate(1,alone && !sick ? 1 : 0,!alone || sick ? 1 : 0,0,alone ? 1 : 2,2),day.Gate);
            Assert.Equal(debits,w.Transactions.Count);
            Assert.Equal(events,w.History.Count);
            sim.AdvanceTo(f.Date.AddYears(5));
            var later=CampaignSimulator.ForLivePilot(CoastsLoad(w)).StandSequence(id,f.Id);
            Assert.Equal(day.Gate,later.Gate);
            Assert.Equal(day.Register,later.Register);
            Assert.NotNull(day.Register);
            Assert.Equal(1 + (alone && !sick ? 1 : 0),day.Register.Home);
            Assert.Equal(!alone || sick ? 1 : 0,day.Register.HeldEmpty);
            Assert.Equal(day.PublicStudy,later.PublicStudy);
            Assert.Equal(day.Beats,later.Beats);
            return day;
        }

        var stayed=Show(false,false);
        var separate=Show(true,false);
        var ill=Show(true,true);
        Assert.True(separate.PublicStudy>stayed.PublicStudy);
        Assert.True(separate.Beats[0].Strength>stayed.Beats[0].Strength);
        Assert.Equal(ill.PublicStudy,separate.PublicStudy);
        Assert.Equal(0,ill.Gate!.Value.Independent);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void Stand_gate_releases_a_returned_place_but_keeps_an_unused_one(bool returned,bool withGroup)
    {
        var (w,sim,f,id)=AtHomeAccess(2);
        sim.AdvanceTo(w.ClubTransitions.Single().TransferOn);
        if(returned) sim.ReturnPersonalTicket(f.Id,sim.PreviewTicketReturn(f.Id)!);
        sim.SetPersonalMode(false);
        if(withGroup)
        {
            sim.RequestSupporterCredentials(id);
            sim.ConfirmMatchdayPlan(id,f.Id,MatchdayPlanCatalog.HomeBanner);
        }
        sim.AdvanceTo(f.Date);
        var sequence=CampaignSimulator.ForLivePilot(CoastsLoad(w)).StandSequence(id,f.Id);
        var reading=sequence.Gate!.Value;
        var roll=sequence.Register!;
        Assert.Equal(reading.Unused,roll.HeldEmpty);
        Assert.Equal(w.PassportStamps.Count(s=>s.FixtureId==f.Id),roll.Recorded);
        Assert.Equal(reading.Group ?? 0,roll.Home);
        Assert.True(roll.EndSeats > 0);
        Assert.Equal(reading.Unused==0, roll.Background(.5f,roll.Home)==.5f);
        Assert.Equal(0,reading.Independent);
        Assert.Equal(returned ? 1 : 0,reading.Returned);
        Assert.Equal(!returned && !withGroup ? 1 : 0,reading.Unused);
        Assert.Equal(0,reading.Protest);
        Assert.Equal(!withGroup,reading.HasTicket);
        if(withGroup) Assert.Equal(w.PassportStamps.Count(s=>s.FixtureId==f.Id),reading.Group);
        else Assert.Null(reading.Group);
    }
}
