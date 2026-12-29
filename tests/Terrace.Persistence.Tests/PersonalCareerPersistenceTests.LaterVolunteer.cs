using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // Accelerate the same senior-chair route as the paired 301 run. Party
    // attendance, private declarations and the two earlier calls are untouched.
    private static WorldState AfterReturnVote()
    {
        var charter = Charter(301);
        var world = CircuitStarts.CreateCountry(CircuitStarts.Belarus, 2026, charter.Group);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(charter.Founder(1));
        foreach (var i in new[]{0, 2})
            world.Characters[charter.Founder(i)] = world.Characters[charter.Founder(i)] with
                { BirthDate = world.CurrentDate.AddYears(i == 0 ? -65 : -64) };
        game.AdvanceTo(new DateOnly(2028, 3, 26));
        var admission = Assert.Single(world.MembershipCandidacies, b => b.OrganizationId == charter.Group);
        Assert.True(admission.NominatedByNpc);
        Assert.Equal(AdmissionRoute.Recommendation, admission.AdmittedBy);
        Assert.Equal(world.CurrentDate.AddDays(-1), admission.ResolvedOn);
        return world;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LaterVolunteer_has_a_separate_signature_after_a_paid_evening(bool accepts)
    {
        var world = AfterReturnVote();
        var c = Charter(301);
        var group = c.Group;
        var sim = CampaignSimulator.ForLivePilot(world);
        var minute = world.Compact(group)!;
        sim.SetPersonalMode(false);
        Assert.True(world.Organizations[group].Cash < 95);
        Assert.Null(sim.PreviewVolunteerEvening(group));
        sim.AdvanceTo(new DateOnly(2028, 4, 1));
        var offer = Assert.IsType<VolunteerOffer>(sim.PreviewVolunteerEvening(group));
        Assert.Equal(c.Founder(2), offer.Sponsor);
        Assert.Throws<InvalidOperationException>(() => sim.InviteVolunteer(offer with { Cost = 0 }));
        Assert.Equal(offer.Cash, world.Organizations[group].Cash);
        if (accepts) SavePriorities(world, "ask");
        var invitation = sim.InviteVolunteer(offer);
        var remaining = offer.Cash - offer.Cost;
        Assert.Equal(remaining, world.Organizations[group].Cash);
        Assert.False(world.TakesGroupPlace(group, offer.Member));
        Assert.Null(sim.PreviewVolunteerEvening(group));
        Assert.Throws<InvalidOperationException>(() => sim.InviteVolunteer(offer));
        Assert.Equal(remaining, world.Organizations[group].Cash);
        var copy = ReopenMotion(world);
        Assert.Equal(invitation, Assert.Single(copy.VolunteerEvenings));
        var game = CampaignSimulator.ForLivePilot(copy);
        if (!accepts) game.SetRelationship(new(offer.Member, offer.Sponsor, -12, 0, true));
        SavePriorities(copy, accepts ? "accepted" : "refused");
        game.AdvanceTo(offer.Date);
        var final = ReopenMotion(copy);
        var filed = Assert.Single(final.VolunteerEvenings);
        Assert.Equal(accepts, filed.Reply!.Accepted);
        Assert.Equal(accepts, final.TakesGroupPlace(group, offer.Member));
        Assert.False(final.TakesGroupPlace(group, offer.Member, offer.Date.AddDays(-1)));
        Assert.False(final.TakesGroupPlace(group, c.Founder(0)));
        Assert.Equal(minute, final.Compact(group));
        Assert.Equal(1, final.CommunityEvents.Count(e => e.Id == invitation.Meeting && e.Outcome != null));
        Assert.Null(CampaignSimulator.ForLivePilot(final).PreviewVolunteerEvening(group));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(final,
            j => j["VolunteerEvenings"]![0]!["Reply"]!["Accepted"] = !accepts, 312));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(final,
            j => j["VolunteerEvenings"]![0]!["Member"]!["Value"] = c.Founder(0).Value.ToString(), 312));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(final,
            j => j["VolunteerEvenings"]![0]!["Reply"]!["On"] = "2026-07-01", 312));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(final, j => j["FormatVersion"] = 311, 312));
        Console.WriteLine($"VOLUNTEER {offer.Member.Value} {offer.Date} {offer.Cash}-{offer.Cost} signed={accepts}");
    }

    [Fact]
    public void LaterVolunteer_has_no_place_from_nomination_alone()
    {
        var w = AfterReturnVote();
        var c = Charter(301);
        var bid = Assert.Single(w.MembershipCandidacies, b => b.OrganizationId == c.Group);
        Assert.True(w.Compact(c.Group)!.Permits());
        Assert.False(w.TakesGroupPlace(c.Group, bid.CharacterId));
        Assert.False(w.TakesGroupPlace(c.Group, c.Founder(0)));
        Assert.True(w.TakesGroupPlace(c.Group, c.Founder(2)));
        Assert.Equal(c.Founder(2), bid.Recommendation!.RecommenderId);
        Console.WriteLine($"LATE {w.CurrentDate} on={bid.ResolvedOn} cash={w.Organizations[c.Group].Cash} active={w.Compact(c.Group)!.On}");
        SavePriorities(ReopenMotion(w), "early");
    }
}
