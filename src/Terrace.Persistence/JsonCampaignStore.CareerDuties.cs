using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCareerDuties(CampaignSnapshot snapshot, WorldState world)
    {
        var lapses = world.PolicyDisputes.Where(q => q.Status == PolicyDisputeStatus.Lapsed).ToArray();
        var minutes = world.History.Where(r => r.Type == "PolicyLapsed").ToArray();
        if (lapses.Length != minutes.Length || (lapses.Length == 0 && snapshot.FormatVersion == LapsedMotionFormatVersion)
            || (lapses.Length > 0 && world.Career?.Duties is null))
            throw new InvalidDataException("A lapsed motion needs an associated council record and personal ballots.");
        if (world.Career?.Duties is not { } duties) return;
        var actor = world.Career.CharacterId;
        if (snapshot.FormatVersion < CareerDutyFormatVersion || duties.Count == 0)
            throw new InvalidDataException("This version cannot contain personal duty receipts.");
        var history = world.History.Where(r => r.Type is "PersonalGroupDuty" or "PolicySettled").ToDictionary(r => r.Id);
        var trips = world.MatchdayPlans.ToDictionary(p => p.Id.Value);
        var issues = world.FanzineIssues.ToDictionary(i => i.Id.Value);
        var questions = world.PolicyDisputes.ToDictionary(q => q.Id.Value);
        var payments = world.Transactions.Where(t => t.Amount < 0).ToDictionary(t => t.Id);
        var ids = new HashSet<EventId>();
        var subjects = new HashSet<(CareerDutyKind, Guid)>();
        var ballots = new Dictionary<Guid, DateOnly>();
        foreach (var duty in duties)
        {
            if (duty is null || duty.Day < world.Career.StartedOn || duty.Day > world.CurrentDate || !world.Organizations.ContainsKey(duty.Group)
                || !ids.Add(duty.Record) || (duty.Kind != CareerDutyKind.CouncilBallot && !subjects.Add((duty.Kind, duty.Subject)))
                || (duty.Ballot is not null) != (duty.Kind == CareerDutyKind.CouncilBallot) || duty.Hours != PersonalCareer.StandardHours(duty.Kind)
                    && duty.Hours != world.Career.DutyHours(world,duty.Group,duty.Kind,duty.Day)
                || !history.TryGetValue(duty.Record, out var record) || record.Type != "PersonalGroupDuty" || record.Date != duty.Day
                || record.RestrictedTo is not { Count: 1 } access || !access.Contains(duty.Group)
                || !record.RelatedEntityIds.Contains(duty.Subject) || !record.RelatedEntityIds.Contains(duty.Group.Value) || !record.RelatedEntityIds.Contains(actor.Value))
                throw new InvalidDataException("A personal duty has an invalid actor, group, receipt or date.");
            var exists = duty.Kind switch
            {
                CareerDutyKind.ArrangeTravel => trips.TryGetValue(duty.Subject, out var plan) && plan.OrganizationId == duty.Group && plan.ConfirmedOn == duty.Day && plan.Venue == MatchdayVenue.Away,
                CareerDutyKind.EditIssue => issues.TryGetValue(duty.Subject, out var issue) && issue.OrganizationId == duty.Group && issue.EditorId == actor && issue.PublishedOn == duty.Day,
                CareerDutyKind.TableQuestion => questions.TryGetValue(duty.Subject, out var question) && question.OrganizationId == duty.Group && question.RaisedOn == duty.Day,
                CareerDutyKind.ReviewPayment => payments.TryGetValue(duty.Subject, out var item) && item.Source == duty.Group.Value.ToString() && item.Date <= duty.Day,
                CareerDutyKind.CouncilBallot => duty.Ballot is { } result && questions.TryGetValue(duty.Subject, out var q)
                    && (result.Vote is PolicyPosition.For or PolicyPosition.Against ||
                        result.Vote == PolicyPosition.Uncommitted && TerraceMandate.IsPolicy(q) && result.Abstentions > 0)
                    && result.For >= (result.Vote == PolicyPosition.For ? 1 : 0) && result.Against >= (result.Vote == PolicyPosition.Against ? 1 : 0)
                    && result.Governance is GovernanceKind.CollectiveCouncil or GovernanceKind.Democratic && result.Abstentions >= 0 && (long)result.For + result.Against + result.Abstentions >= 2
                    && q.OrganizationId == duty.Group && duty.Day.DayNumber - q.RaisedOn.DayNumber >= 7
                    && (result.Decision is null ? q.SettledOn is null || q.SettledOn > duty.Day
                        || q.Status == PolicyDisputeStatus.Lapsed && q.SettledOn == duty.Day :
                        q.SettledOn == duty.Day && q.SettledPosition == result.Decision
                        && q.SettledHistoryId is { } settled && history.TryGetValue(settled, out var decision) && decision.Type == "PolicySettled"
                        && decision.Date == duty.Day && decision.RelatedEntityIds.Contains(duty.Subject))
                    && (!ballots.TryGetValue(duty.Subject, out var previous) || duty.Day.DayNumber - previous.DayNumber >= 7),
                _ => false
            };
            if (duty.Kind == CareerDutyKind.CouncilBallot) ballots[duty.Subject] = duty.Day;
            if (!exists) throw new InvalidDataException("A personal duty does not match its originating group record.");
        }
        foreach (var question in lapses)
        {
            var rounds = duties.Where(d => d.Kind == CareerDutyKind.CouncilBallot && d.Subject == question.Id.Value).ToArray();
            if (rounds.Length < PolicyDispute.MaximumInconclusiveBallots || rounds[^1].Day != question.SettledOn
                || rounds.Any(d => d.Ballot!.Decision != null)
                || !minutes.Any(m => m.Id == question.SettledHistoryId && m.Date == question.SettledOn
                    && m.RestrictedTo is { Count: 1 } access && access.Contains(question.OrganizationId)
                    && m.RelatedEntityIds.Contains(question.Id.Value) && m.RelatedEntityIds.Contains(question.OrganizationId.Value)
                    && m.RelatedEntityIds.Contains(rounds[^1].Record.Value)))
                throw new InvalidDataException("A lapsed motion has incompatible minutes, ballot count or result.");
        }
    }
}
