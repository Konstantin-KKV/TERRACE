using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly CharacterId Commuter=CampaignFactory.PilotVeraId;

    private static WorldState AddressOpening(bool visit=true,bool near=true,bool closed=false)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Commuter);
        if (visit) sim.BookPersonalTrip(sim.UpcomingPersonalFixtures().First().Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(new DateOnly(2026,8,5));
        if (closed)
        {
            sim.SetPersonalMode(false);
            sim.FollowRegionalCrisis(world.SelectedOrganizationId!.Value);
            sim.SetPersonalMode(true);
        }
        sim.SignLease(near ? LivingArrangement.NearWork : LivingArrangement.SharedRoom);
        Assert.Null(sim.PreviewHouseholdMove());
        sim.AdvanceTo(new DateOnly(2026,8,12));
        return world;
    }

    private static WorldState AddressReload(WorldState world,bool reject=false)
    {
        WorldState? restored=null;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:true);
            if (reject)
            {
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
                return;
            }
            var json=File.ReadAllBytes(path);
            restored=store.Load(path);
            store.Save(restored,path,compress:true);
            Assert.Equal(json,File.ReadAllBytes(path));
        });
        return restored??world;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_real_home_game_and_work_room_offer_a_personal_move_with_a_later_family_return(bool closed)
    {
        var world=AddressReload(AddressOpening(closed:closed));
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var date=world.CurrentDate;
        var hours=sim.PersonalFreeHours(date);
        var money=world.PersonalBalance(Commuter);
        var treasury=world.Organizations[group].Cash;
        var stamp=Assert.Single(world.PassportStamps,s=>s.CharacterId==Commuter);
        var club=world.Characters[Commuter].ClubAffinity;
        Assert.Equal(CityBlock.WrongCity,sim.PreviewCitySession(group,CityActivity.PrintTable,date).Block);
        var offer=sim.PreviewHouseholdMove()!;
        Assert.NotNull(offer);
        Assert.Equal(closed ? 37.5m : 25m,offer.Price);
        Assert.Throws<InvalidOperationException>(()=>sim.MoveHousehold(offer with { Price=0 }));
        var move=sim.MoveHousehold(offer);
        Assert.Equal(stamp.HistoryId,move.Reason);
        Assert.Equal(new DirectionSuggestion(CareerAim.Grounds,DirectionReason.Move,move.On,move.Record),sim.NextDirection());
        Assert.Empty(world.Career!.Aims??[]);
        Assert.Equal(hours-4,sim.PersonalFreeHours(date));
        Assert.Equal(money-move.Price,world.PersonalBalance(Commuter));
        Assert.Equal(treasury,world.Organizations[group].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.MoveHousehold(offer));
        Assert.Null(sim.HistoryTextFor(move.Record,group));
        Assert.Contains(sim.PersonalHistory(Commuter),h=>h.Id==move.Record);
        world=AddressReload(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal("Moscow",world.Characters[Commuter].Locality);
        var gathering=sim.PreviewCitySession(group,CityActivity.PrintTable,date);
        Assert.Null(gathering.Block);
        var paper=sim.AttendCitySession(gathering);
        Assert.Equal("Moscow",paper.City);
        var lease=world.Career!.Leases!.Single();
        sim.AdvanceTo(lease.End.AddDays(-4));
        Assert.Null(sim.PreviewHouseholdMove());
        sim.AdvanceTo(lease.End);
        Assert.Null(sim.PreviewHouseholdMove());
        sim.DoPersonalActivity(PersonalActionKind.Family);
        sim.AdvanceTo(lease.End.AddDays(1));
        var back=sim.MoveHousehold(sim.PreviewHouseholdMove()!);
        Assert.Equal(move.Record,back.Previous);
        world=AddressReload(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal("Kalinovka",world.Characters[Commuter].Locality);
        var diary=sim.BiographyOf(Commuter);
        Assert.Equal("Kalinovka",diary[world.Career!.StartedId].Residence);
        Assert.Equal("Moscow",diary[move.Record].Residence);
        Assert.Equal("Kalinovka",diary[back.Record].Residence);
        Assert.Equal(CityBlock.WrongCity,sim.PreviewCitySession(group,CityActivity.PrintTable,world.CurrentDate.AddDays(1)).Block);
        Assert.Equal(club,world.Characters[Commuter].ClubAffinity);
        Assert.Contains(world.PassportStamps,s=>s.HistoryId==stamp.HistoryId);
        Assert.Equal(paper.Receipt,world.Career!.CityVisits!.Single().Receipt);
        Assert.Equal(2,world.Career.Moves!.Count);
        Assert.Equal(2,world.Transactions.Count(t=>t.Category=="Personal: "+HouseholdMove.Fee));
    }

    [Fact]
    public void A_room_or_attendance_alone_never_changes_residence_and_the_offer_expires()
    {
        foreach (var world in new[]{AddressOpening(visit:false),AddressOpening(near:false)})
        {
            Assert.Null(CampaignSimulator.ForLivePilot(world).PreviewHouseholdMove());
            Assert.Equal("Kalinovka",AddressReload(world).Characters[Commuter].Locality);
        }
        var original=AddressOpening();
        var sim=CampaignSimulator.ForLivePilot(original);
        var old=sim.PreviewHouseholdMove()!;
        sim.AdvanceTo(original.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.MoveHousehold(old));
        Assert.Null(original.Career!.Moves);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_household_move_cannot_spend_tomorrows_hours_or_the_groups_money(bool occupied)
    {
        var world=AddressOpening();
        var sim=CampaignSimulator.ForLivePilot(world);
        if (occupied)
        {
            sim.DoPersonalActivity(PersonalActionKind.Family);
            sim.DoPersonalActivity(PersonalActionKind.Study);
        }
        else
        {
            sim.ChangePersonalEmployment(PersonalEmployment.Unemployed);
            for (int i=0;i<8 && world.PersonalBalance(Commuter)>=HouseholdMove.StandardFare;i++)
                sim.AdvanceTo(world.CurrentDate.AddDays(7));
        }
        var offer=sim.PreviewHouseholdMove()!;
        Assert.NotNull(offer);
        var count=world.Transactions.Count;
        Assert.Equal(occupied ? MovingBlock.Time : MovingBlock.Funds,sim.MoveUnavailable(offer));
        Assert.Throws<InvalidOperationException>(()=>sim.MoveHousehold(offer));
        Assert.Equal(count,world.Transactions.Count);
        Assert.Null(world.Career!.Moves);
        Assert.Equal("Kalinovka",AddressReload(world).Characters[Commuter].Locality);
    }

    [Fact]
    public void A_move_rejects_an_invented_origin_fare_private_source_or_current_address()
    {
        var world=AddressOpening();
        var sim=CampaignSimulator.ForLivePilot(world);
        var move=sim.MoveHousehold(sim.PreviewHouseholdMove()!);
        foreach (var wrong in new[]{move with { From=move.To },move with { Payment=Guid.Empty },
            move with { Reason=move.Lease },move with { Price=1m }})
        {
            world.Career!.Moves![0]=wrong;
            AddressReload(world,true);
        }
        world.Career!.Moves![0]=move;
        var person=world.Characters[Commuter];
        world.Characters[Commuter]=person with { Locality="Kalinovka" };
        AddressReload(world,true);
        world.Characters[Commuter]=person;
        var index=world.History.FindIndex(h=>h.Id==move.Record);
        world.History[index]=world.History[index] with { RestrictedTo=null };
        AddressReload(world,true);
    }
}
