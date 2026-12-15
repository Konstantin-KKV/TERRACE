using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class CareerStandingTests
{
    private static readonly CharacterId Elena = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    private static (WorldState World,CampaignSimulator Game) Start(CareerOpening opening = CareerOpening.Regular)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        world.SelectOrganization(Railway);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Elena,opening);
        return (world,game);
    }

    private static WorldState Reload(WorldState world, Action<JsonObject>? change = null)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-standing-");
        try
        {
            var path = Path.Combine(directory.FullName,"slot.json");
            var store = new JsonCampaignStore();
            store.Save(world,path);
            if (change != null)
            {
                var data = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                change(data["PersonalCareer"]!.AsObject());
                File.WriteAllText(path,data.ToJsonString());
            }
            return store.Load(path);
        }
        finally { directory.Delete(recursive:true); }
    }

    [Fact]
    public void Repeated_shifts_do_not_mint_infinite_recognition_or_an_office()
    {
        var (world,game) = Start();
        for (int i=0; i<12; i++)
        {
            game.DoCareerChoice(CareerCommitmentKind.HelpGroup,Railway);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        var c = world.Career!;
        Assert.Equal(10,c.Reputation);
        Assert.NotEqual(Elena,world.Organizations[Railway].LeaderId);
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["Reputation"] = 100));
        game.AdvanceTo(new DateOnly(2029,1,1));
        Assert.Equal(1,Reload(world).Career!.Reputation);
        Assert.Equal(1,c.Recognition(world).Legacy);
    }

    [Fact]
    public void A_third_signed_issue_changes_the_next_deadline_without_assigning_formal_authority()
    {
        var (world,game) = Start();
        for (int i=0; i<4; i++)
        {
            var before = game.PersonalFreeHours(world.CurrentDate);
            game.EditPersonalIssue(Railway,"Common newspaper " + i,"Station notes",20);
            Assert.Equal(i < 3 ? 3 : 2,before - game.PersonalFreeHours(world.CurrentDate));
            game.AdvanceTo(world.CurrentDate.AddDays(7));
        }
        Assert.Equal(10,Reload(world).Career!.Reputation);
        Assert.NotEqual(Elena,world.Organizations[Railway].LeaderId);
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["Duties"]![0]!["Hours"] = 2));
    }

    [Fact]
    public void A_private_aim_does_not_change_public_events_or_award_cash_or_recognition()
    {
        var (world,game) = Start();
        var sequence = world.IdentifierSequence;
        var cash = world.PersonalBalance(Elena);
        game.SetPersonalAim(CareerAim.Grounds);
        Assert.Throws<InvalidOperationException>(() => game.SetPersonalAim(CareerAim.Home));
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Equal(cash,world.PersonalBalance(Elena));
        var reloaded = Reload(world);
        Assert.Equal(CareerAim.Grounds,Assert.Single(reloaded.Career!.Aims!).Aim);
        Assert.Equal(0,reloaded.Career.Reputation);
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["Aims"]![0]!["Aim"] = (int)CareerAim.Home));
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        game.SetPersonalAim(CareerAim.None);
        Assert.Equal(CareerAim.None,Reload(world).Career!.Aims!.Last().Aim);
    }

    [Theory]
    [InlineData(CareerOpening.Trainee)]
    [InlineData(CareerOpening.Carer)]
    public void An_actual_lease_trades_workday_hours_for_ordinary_private_cash_and_ends_on_time(CareerOpening opening)
    {
        var (w,game) = Start(opening);
        Assert.Throws<InvalidOperationException>(() => game.SignLease(LivingArrangement.SharedRoom));
        game.AdvanceTo(new DateOnly(2026,8,11));
        var twin = Reload(w);
        var other = CampaignSimulator.ForLivePilot(twin);
        game.SignLease(LivingArrangement.SharedRoom);
        other.SignLease(LivingArrangement.NearWork);
        Assert.Throws<InvalidOperationException>(() => game.SignLease(LivingArrangement.NearWork));
        var lease = Assert.Single(w.Career!.Leases!);
        Assert.Equal(2,other.PersonalFreeHours(lease.First) - game.PersonalFreeHours(lease.First));
        Assert.Equal(other.PersonalFreeHours(lease.First.AddDays(5)),game.PersonalFreeHours(lease.First.AddDays(5)));
        game.AdvanceTo(lease.First);
        other.AdvanceTo(lease.First);
        Assert.Equal(12m,Reload(w).PersonalBalance(Elena)-Reload(twin).PersonalBalance(Elena));
        Assert.Throws<InvalidDataException>(() => Reload(w,j => j["Leases"]![0]!["Kind"] = 1));
        Assert.Throws<InvalidDataException>(() => Reload(w,j => j["Leases"]!.AsArray().Add(j["Leases"]![0]!.DeepClone())));
        game.AdvanceTo(lease.End);
        Assert.Equal(0m,Reload(w).Career!.RentDelta(lease.End));
    }

    [Fact]
    public void Sharing_a_room_cannot_displace_a_reserved_workday_rail_ticket()
    {
        var (world,game) = Start();
        game.AdvanceTo(new DateOnly(2026,8,11));
        var first = game.PreviewLease(LivingArrangement.SharedRoom).First;
        var away = game.UpcomingPersonalFixtures().First(f => f.Date >= first && f.Date.DayOfWeek == DayOfWeek.Friday
            && game.PersonalTripOffers(f.Id).Any(t => t.Travel == PersonalTravel.AwayRail && t.UnavailableReason == null));
        game.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        var conflict = game.PreviewLease(LivingArrangement.SharedRoom);
        Assert.Equal(LeaseConflict.ReservedTravel,conflict.Block);
        Assert.Equal(away.Date,conflict.ConflictDay);
        Assert.Throws<InvalidOperationException>(() => game.SignLease(LivingArrangement.SharedRoom));
        Assert.Null(game.PreviewLease(LivingArrangement.NearWork).Block);
        Assert.Null(Reload(world).Career!.Leases);
    }

    [Fact]
    public void A_legacy_career_keeps_its_saved_value_until_the_next_advance()
    {
        var (world,game) = Start();
        game.DoCareerChoice(CareerCommitmentKind.HelpGroup,Railway);
        var legacy = Reload(world,slot => { slot.Remove("StandingVersion"); slot["Reputation"] = 90; });
        Assert.Equal(90,legacy.Career!.Reputation);
        CampaignSimulator.ForLivePilot(legacy).AdvanceTo(legacy.CurrentDate.AddDays(1));
        Assert.Equal(5,Reload(legacy).Career!.Reputation);
    }
}
