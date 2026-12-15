using System.Text.Json;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class TraditionProjectTests
{
    private static readonly DateOnly Launch = new(2026, 7, 5);
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Sofia = new(Guid.Parse("30000000-0000-0000-0000-000000000006"));
    private static readonly JsonCampaignStore Store = new();

    private static WorldState Stories(bool live = true, bool staffed = true)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = live ? CampaignSimulator.ForLivePilot(world) : new CampaignSimulator(world);
        var group = world.SelectedOrganizationId!.Value;
        if (staffed)
        {
            sim.RecruitMember(group,Nikita);
            sim.RecruitMember(group,Sofia);
        }
        foreach (var date in new[] { Launch.AddDays(-2), Launch })
        {
            Assert.DoesNotContain(world.TriggeredEvents,e => e.DefinitionId == TraditionProject.Key);
            sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture, CommunityEventScale.Local,date,null);
            sim.AdvanceTo(date);
        }
        return world;
    }

    private static TriggeredEvent Offer(WorldState world) => Assert.Single(world.TriggeredEvents,e => e.DefinitionId == TraditionProject.Key);
    private static WorldState Reload(WorldState world, Action<JsonObject>? tamper = null)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-tradition-");
        try
        {
            var path = Path.Combine(directory.FullName,"case.json");
            Store.Save(world,path);
            if (tamper != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                tamper(json);
                File.WriteAllText(path,json.ToJsonString());
            }
            return Store.Load(path);
        }
        finally { directory.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("five-a-side",CommunityEventKind.Tournament,65)]
    [InlineData("depot-drive",CommunityEventKind.Charity,60)]
    public void Actual_volunteers_book_once_and_a_real_outcome_follows_reload(string choice, CommunityEventKind kind, int cost)
    {
        var start = Stories();
        var world = Reload(start);
        var invitation = Offer(world);
        var group = invitation.OrganizationId;
        var sim = CampaignSimulator.ForLivePilot(world);
        var before = world.Organizations[group].Cash;
        var preview = sim.PreviewTraditionProject(invitation.Id,choice);
        Assert.Null(preview.Reason);
        Assert.Contains(preview.Host!.Value,invitation.EligibleCharacters);
        sim.ResolveEvent(invitation.Id,choice);
        Assert.Equal(before-cost,world.Organizations[group].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(invitation.Id,choice));
        var paid = Reload(world);
        var booked = Assert.Single(paid.CommunityEvents,e => e.Kind == kind);
        Assert.Equal(Launch.AddDays(14),booked.EventDate);
        Assert.Null(booked.Outcome);
        Assert.Single(paid.Transactions,t => t.Id == booked.TransactionId && t.Amount == -cost);
        Assert.All(paid.History.Where(h => h.RelatedEntityIds.Contains(invitation.Id.Value)),
            h => Assert.Equal([group],h.RestrictedTo));
        var resumed = CampaignSimulator.ForLivePilot(paid);
        resumed.AdvanceTo(Launch.AddDays(13));
        Assert.Null(paid.CommunityEvents.Single(e => e.Kind == kind).Outcome);
        resumed.AdvanceTo(Launch.AddDays(14));
        var final = Reload(paid);
        var result = final.CommunityEvents.Single(e => e.Kind == kind).Outcome!;
        Assert.Equal(CommunityEventResult.Completed,result.Result);
        Assert.Contains(preview.Host.Value,result.Participants);
        Assert.Contains(final.Collectibles,m => m.SourceEventId == booked.Id);
        Assert.Equal(choice,Offer(final).SelectedChoiceId);
        Assert.Equal(3,final.Transactions.Count(t => t.Category == CommunityEventCatalog.LedgerCategory));
    }

    [Fact]
    public void Late_absence_costs_the_booking_without_inventing_a_collectible()
    {
        var world = Stories();
        var invitation = Offer(world);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.ResolveEvent(invitation.Id,"five-a-side");
        sim.ChangeMembershipStatus(invitation.OrganizationId,Nikita,MembershipStatus.FormerMember);
        sim.AdvanceTo(Launch.AddDays(14));
        var final = Reload(world);
        var booked = Assert.Single(final.CommunityEvents,e => e.Kind == CommunityEventKind.Tournament);
        Assert.Equal(CommunityEventResult.Understaffed,booked.Outcome!.Result);
        Assert.Null(booked.Outcome.CollectibleId);
        Assert.Single(final.Transactions,t => t.Id == booked.TransactionId && t.Amount == -65);
    }

    [Fact]
    public void Silence_expires_without_a_vote_and_stops_before_the_deadline()
    {
        var world = Stories();
        var invitation = Offer(world);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(Launch.AddDays(6));
        Assert.Contains(sim.DecisionJournal(),e => e.Event == invitation.Id && e.On == world.CurrentDate);
        Assert.NotNull(sim.DecisionStop());
        Assert.Null(Offer(Reload(world)).ResolvedOn);
        sim.AdvanceTo(Launch.AddDays(7));
        var closed = Offer(Reload(world));
        Assert.Null(closed.SelectedChoiceId);
        Assert.Equal(world.CurrentDate,closed.ResolvedOn);
        Assert.Throws<InvalidOperationException>(()=> sim.ResolveEvent(invitation.Id,"depot-drive"));
        Assert.Equal(2,world.CommunityEvents.Count);
        sim.ScheduleCommunityEvent(invitation.OrganizationId,CommunityEventKind.Culture,CommunityEventScale.Local,
            world.CurrentDate.AddDays(2),null);
        sim.AdvanceTo(world.CurrentDate.AddDays(2));
        Assert.Equal(closed.Id,Offer(world).Id);
    }

    [Theory]
    [InlineData(false, "depot-drive", CommunityEventKind.Charity)]
    [InlineData(true, "five-a-side", CommunityEventKind.Tournament)]
    public void A_previous_delivery_changes_the_autonomous_choice_with_the_same_cash_and_people(
        bool delivered, string decision, CommunityEventKind kind)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        sim.RecruitMember(group, Nikita);
        sim.RecruitMember(group, Sofia);
        if (delivered)
            sim.ScheduleCommunityEvent(group, CommunityEventKind.Charity, CommunityEventScale.Local, Launch.AddDays(-1), null);
        else
            sim.Spend(group, 60m, "Room repairs");
        foreach (var date in new[] { Launch.AddDays(-2), Launch })
        {
            sim.ScheduleCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, date, null);
            sim.AdvanceTo(date);
        }
        var offer = Offer(world);
        Assert.Null(offer.ResolvedOn);
        var before = world.Organizations[group].Cash;
        world.SelectOrganization(world.Organizations.Keys.Single(id => id != group));
        var active = Reload(world);
        var live = CampaignSimulator.ForLivePilot(active);
        live.AdvanceTo(Launch.AddDays(1));
        Assert.Equal(decision, Offer(active).SelectedChoiceId);
        var project = active.CommunityEvents.Last(e => e.OrganizationId == group);
        Assert.Equal(kind, project.Kind);
        Assert.Equal(before - project.Cost, active.Organizations[group].Cash);
        live.AdvanceTo(project.EventDate);
        var final = Reload(active);
        Assert.Equal(CommunityEventResult.Completed, final.CommunityEvents.Single(e => e.Id == project.Id).Outcome!.Result);
        Assert.Single(final.Transactions.Where(t => t.Id == project.TransactionId));
    }

    [Fact]
    public void Controller_change_reserves_transport_and_funds_only_affordable_projects()
    {
        foreach (var budget in new[] { 70m, 500m })
        {
            var world = Stories();
            var invitation = Offer(world);
            var sim = CampaignSimulator.ForLivePilot(world);
            var group = invitation.OrganizationId;
            sim.Spend(group,world.Organizations[group].Cash-budget,"Room repairs");
            world.SelectOrganization(world.Organizations.Keys.Single(id => id != group));
            Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(invitation.Id,"depot-drive"));
            sim.AdvanceTo(Launch.AddDays(1));
            var acted = Offer(Reload(world));
            Assert.Equal(budget == 70 ? TraditionProject.Reserve : "depot-drive",acted.SelectedChoiceId);
            Assert.Equal(budget == 70 ? 2 : 3, world.CommunityEvents.Count);
        }
    }

    [Fact]
    public void Stale_staffing_calendar_and_funds_are_rechecked_before_payment()
    {
        var world = Stories();
        var sim = CampaignSimulator.ForLivePilot(world);
        var invitation = Offer(world);
        var group = invitation.OrganizationId;
        sim.ChangeMembershipStatus(group,Nikita,MembershipStatus.FormerMember);
        Assert.NotNull(sim.ChoiceUnavailableReason(invitation.Id,"five-a-side"));
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,Launch.AddDays(14),null);
        Assert.NotNull(sim.ChoiceUnavailableReason(invitation.Id,"depot-drive"));
        sim.AdvanceTo(Launch.AddDays(1));
        Assert.Null(sim.ChoiceUnavailableReason(invitation.Id,"depot-drive"));
        sim.Spend(group,world.Organizations[group].Cash-59,"Rent");
        var before = (world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        Assert.Throws<InvalidOperationException>(() => sim.ResolveEvent(invitation.Id,"depot-drive"));
        Assert.Equal(before,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        sim.ResolveEvent(invitation.Id,TraditionProject.Reserve);
        Assert.Equal(TraditionProject.Reserve,Offer(Reload(world)).SelectedChoiceId);
    }

    [Fact]
    public void No_backfill_and_no_unstaffed_invitation()
    {
        foreach (var world in new[] { Stories(live:false), Stories(staffed:false) })
        {
            var resumed = Reload(world);
            CampaignSimulator.ForLivePilot(resumed).AdvanceTo(Launch.AddDays(2));
            Assert.DoesNotContain(TraditionProject.Key,resumed.EventDefinitions.Keys);
        }
    }

    [Fact]
    public void Saved_prices_sources_participants_and_paid_receipts_are_bound()
    {
        var world = Stories();
        var invitation = Offer(world);
        JsonNode Project(JsonObject s) => s["TriggeredEvents"]!.AsArray().Single(e => e!["DefinitionId"]!.ToString() == TraditionProject.Key.Value)!;
        Assert.Throws<InvalidDataException>(()=>Reload(world,json=>Project(json)["TriggeringHistoryId"]=Guid.Empty));
        Assert.Throws<InvalidDataException>(()=>Reload(world,json=>Project(json)["EligibleCharacterIds"]![0]=Guid.Empty));
        Assert.Throws<InvalidDataException>(()=>Reload(world,json=>json["EventDefinitions"]!.AsArray().Last()!["Choices"]![1]!["Effects"]!.AsArray()
            .Add(JsonNode.Parse("{\"Kind\":2,\"FinancialDelta\":200}"))));
        Assert.Throws<InvalidDataException>(()=>Reload(world,json=>json["EventDefinitions"]!.AsArray().Add(json["EventDefinitions"]!.AsArray().Last()!.DeepClone())));
        CampaignSimulator.ForLivePilot(world).ResolveEvent(invitation.Id,"depot-drive");
        Assert.Throws<InvalidDataException>(()=>Reload(world,json=>Project(json)["SelectedChoiceId"]="five-a-side"));
        Assert.Throws<InvalidDataException>(()=>Reload(world,json=>json["CommunityEvents"]!.AsArray().Last()!["EventDate"]="2026-07-20"));
    }

    [Fact]
    public void Repeated_agenda_is_spaced_while_real_dues_and_fixtures_continue()
    {
        var current = CampaignFactory.CreateNewCampaign();
        var original = CampaignFactory.CreateNewCampaign();
        var other = current.Organizations.Keys.Single(id => id != current.SelectedOrganizationId);
        var date = new DateOnly(2026,11,1);
        var dated = new CampaignSimulator(current,contextualEvents:true);
        dated.AdvanceTo(new DateOnly(2026,8,2));
        current = Reload(current);
        new CampaignSimulator(current,contextualEvents:true).AdvanceTo(date);
        new CampaignSimulator(original).AdvanceTo(date);
        TriggeredEvent[] Events(WorldState world, string key) =>
            world.TriggeredEvents.Where(e => e.OrganizationId == other && e.DefinitionId.Value == key).ToArray();
        Assert.Equal(4,Events(original,"dues-review").Length);
        Assert.Equal(new[]{ new DateOnly(2026,8,1), date },Events(current,"dues-review").Select(e => e.TriggeredOn));
        Assert.True(Events(current,"fixture-reflection").Length < Events(original,"fixture-reflection").Length);
        Assert.Equal(original.History.Count(h => h.Type == "MembershipIncome"),current.History.Count(h => h.Type == "MembershipIncome"));
        Assert.Equal(original.Fixtures.Select(f => f.Result),current.Fixtures.Select(f => f.Result));
        Assert.Equal(original.Organizations[other].Cash,current.Organizations[other].Cash);
    }

    [Fact]
    public void Versioned_definition_requires_valid_localized_nonduplicate_outcomes()
    {
        using var stream = typeof(TraditionProject).Assembly.GetManifestResourceStream("Terrace.Core.Content.tradition-project.json");
        var source = new StreamReader(stream!).ReadToEnd();
        var good = TraditionProject.Parse(source);
        Assert.Equal(3,good.Choices.Count);
        foreach (var invalid in new[] { source.Replace("\"version\": 1","\"version\": 2"),
            source.Replace("\"deliveryDays\": 14","\"deliveryDays\": 2"),
            source.Replace("depot-drive","five-a-side"),source.Replace("Charity","Other"),
            source.Replace("\"cost\": 60","\"cost\": -5"),source.Replace(good.Ru,""),
            source.Replace("\"version\": 1","\"version\": 1, \"version\": 1") })
            Assert.Throws<InvalidDataException>(() => TraditionProject.Parse(invalid));
    }
}
