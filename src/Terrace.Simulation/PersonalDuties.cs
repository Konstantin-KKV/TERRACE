using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Personal authority is checked against this supporter and group before showing a group's files or using its cash.</summary>
public sealed partial class CampaignSimulator
{
    public string? PersonalDutyBlock(OrganizationId id, CareerDutyKind duty)
    {
        var career = ActiveCareer();
        var group = GetOrganization(id);
        if (!Enum.IsDefined(duty) || _world.IsDissolved(id) || !SameCareerClub(career, group)
            || !VotingMembers(group).Contains(career.CharacterId) || HasSteppedBack(career))
            return "An active voting member of this group must take the duty.";
        if (duty is CareerDutyKind.TableQuestion or CareerDutyKind.ReviewPayment or CareerDutyKind.CouncilBallot && group.Governance == GovernanceKind.SingleLeader)
            return "The group has no members' council or assembly.";
        if (duty == CareerDutyKind.ArrangeTravel && !GetCharacter(career.CharacterId).Skills.Contains(CharacterSkill.Logistics)
            && !CareerPractice().KnowsAwayRoutine)
            return "Learn logistics or complete two away trips first.";
        if (duty == CareerDutyKind.EditIssue && !GetCharacter(career.CharacterId).Skills.Contains(CharacterSkill.CulturalWork)
            && !CareerPractice().HasWorkshopRoutine)
            return "Gain cultural work experience or volunteer in three different weeks first.";
        return PersonalFreeHours(_world.CurrentDate) < career.DutyHours(_world,id,duty,_world.CurrentDate) ? "There are not enough free hours today." : null;
    }

    private Organization RequireDuty(OrganizationId id, CareerDutyKind kind)
    {
        if (PersonalDutyBlock(id, kind) is { } reason) throw new InvalidOperationException(reason);
        return GetOrganization(id);
    }

    public IReadOnlyList<MatchdayPlanPreview> PersonalGroupTravelOffers(OrganizationId id, FixtureId fixtureId)
    {
        var group = RequireDuty(id, CareerDutyKind.ArrangeTravel);
        var fixture = GetFixture(fixtureId);
        if (VenueOf(group, fixture) != MatchdayVenue.Away) return [];
        // A delegated member can pay without taking over the group. Reuse the group's actual
        // allocation and rota, replacing only the authority check with this duty's permission.
        return PreviewMatchdayOptions(id, fixtureId).Select(offer =>
        {
            var reason = MatchdayPlanBlockedReason(group, fixture, offer.Option, out var gap);
            return offer with { UnavailableReason = reason, FundingGap = gap };
        }).ToList();
    }

    public MatchdayPlan ArrangePersonalGroupTravel(OrganizationId id, FixtureId fixtureId, string optionId)
    {
        var group = RequireDuty(id, CareerDutyKind.ArrangeTravel);
        var fixture = GetFixture(fixtureId);
        var option = QuoteMatchdayOption(group, GetOption(optionId), fixture);
        if (VenueOf(group, fixture) != MatchdayVenue.Away || option.Venue != MatchdayVenue.Away)
            throw new InvalidOperationException("The travel duty is for an away fixture of the member's club.");
        if (MatchdayPlanBlockedReason(group, fixture, option) is { } reason) throw new InvalidOperationException(reason);
        var plan = RecordPaidMatchdayPlan(group, fixture, option);
        RecordDuty(group, CareerDutyKind.ArrangeTravel, plan.Id.Value, $"Arranged {option.Label} for {FixtureLabel(fixture)}.");
        return plan;
    }

    public FanzineQuote PersonalPrintQuote(OrganizationId id, string title, string body, int copies)
    {
        var group = GetOrganization(id);
        var cost = FanzineCatalog.IsCopyChoice(copies) ? FanzineCatalog.CostOf(copies) : 0m;
        var block = PersonalDutyBlock(id, CareerDutyKind.EditIssue) ?? FanzineUnavailableReason(group, title, body, copies, cost);
        if (block != null || !PersonalGroupRetirement(group) || PreparedSuccessor(group, _world.CurrentDate) != null)
            return new FanzineQuote(cost, block);

        // A delegated print run cannot empty the budget needed for the retiring
        // leader to introduce and train a replacement. No booking or debit here.
        // Full group control retains authority over this trade-off.
        var next = _world.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club && f.Date > _world.CurrentDate
            && f.HomeClubId == group.ClubId && f.Result == null && MatchdayPlanFor(group.Id, f.Id) == null)
            .MinBy(f => f.Date);
        var reserve = _world.MonthlyDues(group, _world.CurrentDate)
            + QuoteMatchdayOption(group, GetOption(MatchdayPlanCatalog.HomeBanner), next).Cost;
        if (group.Cash - cost < reserve)
            block = "The retiring leader needs a home match to train a successor.";
        return new FanzineQuote(cost, block) { ProtectedHomeBudget = reserve };
    }

    public PrintedByline? PersonalIssueSignature() =>
        _world.Career is { IsPersonalMode: true, CurrentName: { Public: true } card } holder &&
        card.From <= _world.CurrentDate ? new(card.Nickname, card.Entry(holder).Id) : null;

    public FanzineIssue EditPersonalIssue(OrganizationId id, string title, string body, int copies,
        FixtureId? handout = null, PrintedByline? byline = null)
    {
        if (byline != null && byline != PersonalIssueSignature())
            throw new InvalidOperationException("This signature is no longer available for a new issue.");
        var quote = PersonalPrintQuote(id, title, body, copies);
        if (quote.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var group = GetOrganization(id);
        var issue = RecordFanzine(group, title, body, copies, ActiveCareer().CharacterId, quote.Cost, handout, byline);
        RecordDuty(group, CareerDutyKind.EditIssue, issue.Id.Value, $"Edited {issue.Title}, {copies} copies.");
        return issue;
    }

    public string? PersonalAgendaBlock(OrganizationId id, string policyId) =>
        PersonalDutyBlock(id, CareerDutyKind.TableQuestion) ?? PolicyQuestionBlocked(GetOrganization(id), policyId, annualReview: true);

    public PolicyDispute TablePersonalQuestion(OrganizationId id, string policyId)
    {
        if (PersonalAgendaBlock(id, policyId) is { } reason) throw new InvalidOperationException(reason);
        var group = GetOrganization(id);
        var dispute = RecordPolicyQuestion(group, policyId);
        RecordDuty(group, CareerDutyKind.TableQuestion, dispute.Id.Value, $"Tabled {dispute.Title} for the members.");
        return dispute;
    }

    public const string CouncilDiscussionNeeded =
        "Changing your vote alone cannot settle the last tally. Make a public case or allow two extra weeks for discussion.";

    public string? PersonalBallotBlock(OrganizationId id)
    {
        if (PersonalDutyBlock(id, CareerDutyKind.CouncilBallot) is { } block) return block;
        if (OpenDispute(id) is not { } question) return "There is no open council question.";
        if (OpenLeadershipDecision(id)?.DisputeId == question.Id) return "This question is before an open leadership decision.";
        var electorate = Electorate(Politics(GetOrganization(id)));
        if (electorate.Count < 2) return "At least two voting members must attend.";
        if (!electorate.Any(seat => seat.Id == ActiveCareer().CharacterId)) return "A seat on the council is required for a ballot.";
        var last = (ActiveCareer().Duties ?? []).LastOrDefault(duty => duty.Kind == CareerDutyKind.CouncilBallot && duty.Subject == question.Id.Value);
        if (_world.CurrentDate.DayNumber - (last?.Day ?? question.RaisedOn).DayNumber < GovernancePolicy.ConsultationCooldownDays)
            return "The members need seven days to discuss the question before a ballot.";
        // Use the published tally only. A member can keep their position private by waiting.
        // A two-person split can still be resolved by changing a vote after the normal week.
        if (last?.Ballot is { Decision: null } poll && poll.Governance == GetOrganization(id).Governance
            && poll.For + poll.Against + poll.Abstentions == electorate.Count
            && DeclaredStanceOf(question, ActiveCareer().CharacterId) == null
            && _world.CurrentDate.DayNumber - last.Day.DayNumber < 3 * GovernancePolicy.ConsultationCooldownDays
            && Math.Max(poll.For - (poll.Vote == PolicyPosition.For ? 1 : 0),
                        poll.Against - (poll.Vote == PolicyPosition.Against ? 1 : 0)) + 1 < poll.Required)
            return CouncilDiscussionNeeded;
        return null;
    }

    public CareerBallot VoteInPersonalCouncil(OrganizationId id, PolicyPosition vote)
    {
        if (vote is not (PolicyPosition.For or PolicyPosition.Against) &&
            (vote != PolicyPosition.Uncommitted || OpenDispute(id)?.PolicyId != TerraceMandate.Id))
            throw new ArgumentOutOfRangeException(nameof(vote));
        if (PersonalBallotBlock(id) is { } reason) throw new InvalidOperationException(reason);
        var group = GetOrganization(id);
        var question = OpenDispute(id)!;
        var actor = ActiveCareer().CharacterId;
        // Only the aggregate is recorded; other members cast their own ballots without revealing private individual beliefs.
        var electorate = Electorate(Politics(group));
        var statement = DeclaredStanceOf(question, actor);
        var voters=question.Petition==null ? null : electorate.Select(s=>s.Id).ToHashSet();
        var votes = electorate.Select(seat =>
        {
            if (seat.Id == actor) return vote;
            var spoken=DeclaredStanceOf(question,seat.Id);
            if (spoken==null && question.Petition is { } pair && SupportsDelegation(pair,seat.Id,vote,voters!))
                return pair.Side;
            var stance = spoken ?? TrueStance(question, seat.Id);
            // An undecided peer can support a statement made openly by a member they already trust.
            return stance == PolicyPosition.Uncommitted && statement is PolicyPosition.For or PolicyPosition.Against &&
                _world.Relationships.Any(tie => tie.From == seat.Id && tie.To == actor && tie.IsKnown && tie.Trust >= 50)
                ? statement.Value : stance;
        }).ToArray();
        var result = new CareerBallot(vote, votes.Count(x => x == PolicyPosition.For), votes.Count(x => x == PolicyPosition.Against),
            votes.Count(x => x == PolicyPosition.Uncommitted), group.Governance);
        if (result.Decision is { } decision)
        {
            var principle = decision == PolicyPosition.For ? question.ForPrinciple : question.AgainstPrinciple;
            var prior = _world.PolicyDisputes.LastOrDefault(q => q.Id != question.Id && q.OrganizationId == id && q.PolicyId == question.PolicyId && q.SettledPosition.HasValue);
            if (prior?.SettledPosition is { } preceding && preceding != decision)
                group.Principles.Remove(preceding == PolicyPosition.For ? question.ForPrinciple : question.AgainstPrinciple);
            if (TerraceMandate.IsPolicy(question)) TerraceMandate.Adopt(group, decision);
            else if (!group.Principles.Contains(principle)) group.Principles.Add(principle);
            var settled = RecordInternal(group, "PolicySettled", $"{group.Name} adopted {principle} by members' ballot ({result.For} for, {result.Against} against, {result.Abstentions} abstentions).",
                null, question.Id.Value, id.Value);
            _world.PolicyDisputes[_world.PolicyDisputes.IndexOf(question)] = question with
                { Status = PolicyDisputeStatus.Settled, SettledPosition = decision, SettledOn = _world.CurrentDate, SettledHistoryId = settled.Id };
        }
        RecordDuty(group, CareerDutyKind.CouncilBallot, question.Id.Value,
            $"Council ballot on {question.Title}: {result.For} for, {result.Against} against, {result.Abstentions} abstentions.", result);
        if (result.Decision == null)
        {
            var votesCast = ActiveCareer().Duties!.Where(d => d.Kind == CareerDutyKind.CouncilBallot
                && d.Subject == question.Id.Value).ToList();
            // Legacy saves may already hold more rounds. Close only after the next actual vote.
            if (votesCast.Count >= PolicyDispute.MaximumInconclusiveBallots)
            {
                var lapse = RecordInternal(group, "PolicyLapsed",
                    $"{group.Name} closed \"{question.Title}\" after {votesCast.Count} inconclusive ballots. Existing policy stands.",
                    null, question.Id.Value, id.Value, votesCast[^1].Record.Value);
                _world.PolicyDisputes[_world.PolicyDisputes.IndexOf(question)] = question with
                {
                    Status = PolicyDisputeStatus.Lapsed, SettledOn = _world.CurrentDate,
                    SettledPosition = null, SettledHistoryId = lapse.Id
                };
            }
        }
        return result;
    }

    public IReadOnlyList<FinancialTransaction> PersonalCouncilPayments(OrganizationId id)
    {
        if (PersonalDutyBlock(id, CareerDutyKind.ReviewPayment) is not null) return [];
        var filed = (ActiveCareer().Duties ?? []).Where(duty => duty.Kind == CareerDutyKind.ReviewPayment)
            .Select(duty => duty.Subject).ToHashSet();
        return _world.Transactions.Where(item => item.Source == id.Value.ToString() && item.Amount < 0 && !filed.Contains(item.Id))
            .Reverse().Take(12).ToList();
    }

    public void ReviewPersonalCouncilPayment(OrganizationId id, Guid paymentId)
    {
        var group = RequireDuty(id, CareerDutyKind.ReviewPayment);
        var entry = PersonalCouncilPayments(id).FirstOrDefault(item => item.Id == paymentId)
            ?? throw new InvalidOperationException("Choose an unreviewed payment from this group's current register.");
        RecordDuty(group, CareerDutyKind.ReviewPayment, entry.Id, $"Reviewed {Math.Abs(entry.Amount):0.00} paid to {entry.Destination}.");
    }

    private void RecordDuty(Organization group, CareerDutyKind kind, Guid subject, string wording, CareerBallot? ballot = null)
    {
        var career = ActiveCareer();
        var history = RecordInternal(group, "PersonalGroupDuty", wording, null, career.CharacterId.Value, group.Id.Value, subject);
        (career.Duties ??= []).Add(new(kind, group.Id, subject, history.Id, _world.CurrentDate, career.DutyHours(_world,group.Id,kind,_world.CurrentDate)) { Ballot = ballot });
        UpdateRecognition(career);
    }
}
