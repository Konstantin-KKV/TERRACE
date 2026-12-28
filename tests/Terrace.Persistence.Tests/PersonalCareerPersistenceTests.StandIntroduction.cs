using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void Stand_intro_marks_the_last_action_day_before_review(int offset, bool canAsk)
    {
        var (world, group, home) = AdmissionMeeting(false, true);
        var live = CampaignSimulator.ForLivePilot(world);
        live.BeginPersonalCareer(Nikita);
        live.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        live.AdvanceTo(home.Date.AddDays(1));
        Assert.Equal(home.Date.AddDays(14), live.HomeWitnesses(group)[Mikhail].AskBy);
        live.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, Mikhail);
        live.DoCareerChoice(CareerCommitmentKind.Apply, group);
        var contact = live.HomeWitnesses(group)[Mikhail];
        Assert.Equal(home.Date.AddDays(7), contact.AskBy);
        Assert.True(contact.Spoke);
        live.AdvanceTo(home.Date.AddDays(1 + offset));
        if (canAsk)
        {
            live.DoCareerChoice(CareerCommitmentKind.SeekSponsor, group, Mikhail);
            live.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        else
        {
            Assert.Empty(live.HomeWitnesses(group));
            Assert.Throws<InvalidOperationException>(() => live.DoCareerChoice(CareerCommitmentKind.SeekSponsor, group, Mikhail));
        }
        var result = CivicSave(world).MembershipCandidacies.Single(b => b.CharacterId == Nikita);
        Assert.Equal(canAsk ? CandidacyStatus.Admitted : CandidacyStatus.Declined, result.Status);
    }

    [Fact]
    public void Stand_intro_separates_charters_work_and_undated_origins()
    {
        var world = CircuitStarts.CreateCountry(CircuitStarts.Belarus, 99,
            CircuitStarts.CountryOptions(CircuitStarts.Belarus).First().Group);
        var persisted = CivicSave(world);
        var game = CampaignSimulator.ForLivePilot(persisted);
        foreach (var (group, charter) in StandCompact.Charters)
        {
            var profile = game.IntroduceStand(group);
            Assert.Equal(charter.Since, profile.Charter);
            Assert.Null(profile.Founded);
            Assert.Equal(charter.Position, profile.Activity);
            Assert.Equal(profile, CampaignSimulator.ForLivePilot(world).IntroduceStand(group));
        }
    }

    [Theory]
    [InlineData(true, 1, false, true)]
    [InlineData(false, 1, false, false)]
    [InlineData(true, 14, false, true)]
    [InlineData(true, 15, false, false)]
    [InlineData(true, 1, true, false)]
    public void Stand_intro_same_home_day_then_meeting_can_change_a_sponsors_answer(bool own, int wait, bool prior, bool accepts)
    {
        var (world, group, home) = AdmissionMeeting(false, true);
        var live = CampaignSimulator.ForLivePilot(world);
        live.BeginPersonalCareer(Nikita);
        if (own) live.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        if (prior) live.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, Mikhail);
        live.AdvanceTo(home.Date.AddDays(wait));
        var profile = live.IntroduceStand(group);
        Assert.Equal(StandForm.Members, profile.Form);
        Assert.Null(profile.Founded);
        Assert.Equal(1, profile.Home);
        var other = live.CareerOrganizations().Single(g => g.Id != group);
        Assert.Equal(StandForm.Council, live.IntroduceStand(other.Id).Form);
        Assert.False(live.HomeWitnesses(other.Id).ContainsKey(Mikhail));
        Assert.Equal(own && wait <= 14, live.HomeWitnesses(group).ContainsKey(Mikhail));
        if (wait == 1 && !prior) SavePriorities(CivicSave(world), own ? "both" : "miss");
        if (!prior) live.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, Mikhail);
        live.DoCareerChoice(CareerCommitmentKind.Apply, group);
        var restored = CivicSave(world);
        var sim = CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(12, restored.Relationships.Single(t => t.From == Mikhail && t.To == Nikita).Trust);
        sim.DoCareerChoice(CareerCommitmentKind.SeekSponsor, group, Mikhail);
        var bid = sim.OpenCandidacy(group, Nikita)!;
        Assert.Equal(accepts, bid.Recommendation?.Home != null);
        Assert.Equal(accepts ? 0 : 1, bid.Refusals.Count);
        Assert.Equal(accepts ? 20 : 12, restored.Relationships.Single(t => t.From == Mikhail && t.To == Nikita).Trust);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.SeekSponsor, group, Mikhail));
        var end = CivicSave(restored);
        CampaignSimulator.ForLivePilot(end).AdvanceTo(end.CurrentDate.AddDays(7));
        var result = CivicSave(end).MembershipCandidacies.Single(b => b.CharacterId == Nikita);
        Assert.Equal(accepts ? CandidacyStatus.Admitted : CandidacyStatus.Declined, result.Status);
        if (!accepts || wait != 1) return;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(end, path, compress:false);
            var original = File.ReadAllText(path);
            foreach (var field in new[] { "Ticket", "Meeting", "Host", "Version" })
            {
                var file = JsonNode.Parse(original)!;
                Assert.Equal(267, file["FormatVersion"]!.GetValue<int>());
                if (field == "Version") file["FormatVersion"] = 266;
                else file["MembershipCandidacies"]![0]!["Home"]![field]!["Value"] = home.Id.Value;
                File.WriteAllText(path, file.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
        CampaignSimulator.ForLivePilot(end).AdvanceTo(end.CurrentDate.AddYears(5));
        Assert.Equal(result.Recommendation, CivicSave(end).MembershipCandidacies.Single(b =>
            b.CharacterId == Nikita && b.OrganizationId == group).Recommendation);
    }
}
