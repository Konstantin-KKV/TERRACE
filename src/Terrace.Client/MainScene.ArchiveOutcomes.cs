using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private FoldableContainer _archiveOriginal;
    private Label _archiveOriginalText;

    private void BuildOriginalWording(Container record)
    {
        _archiveOriginal = new FoldableContainer
        {
            Name = "archive-original", Title = BiographyText("Original wording", "Исходная формулировка"),
            Folded = true, Visible = false
        };
        record.AddChild(_archiveOriginal);
        _archiveOriginalText = OverviewLabel(_archiveOriginal, string.Empty, 19, Ink);
    }

    private void RefreshOriginalWording(VisibleHistoryEntry entry)
    {
        _archiveOriginal.Visible = entry is not null && _archiveDetail.Text != entry.Text;
        // A refresh of the same selected record should not close an open disclosure.
        var text = _archiveOriginal.Visible ? entry.Text : string.Empty;
        if (_archiveOriginalText.Text == text) return;
        _archiveOriginal.Folded = true;
        _archiveOriginalText.Text = text;
    }

    // Public season results may be read by any observer. For group records, reconstruct only
    // the observer's own dated facts; otherwise retain the existing visibility-filtered wording.
    private string RussianOutcomeText(VisibleHistoryEntry entry)
    {
        var group = GetSelectedOrganization().Id;
        switch (entry.Type)
        {
            case "StandDesignCreated":
            case "StandDesignRevised":
                foreach (var design in _simulator.StandDesignsOf(group))
                {
                    if (design.Revisions.FirstOrDefault(r => r.HistoryId == entry.Id) is not { } revision) continue;
                    var section = StandDesignCatalog.FindSector(revision.SectorId);
                    var name = section is null ? revision.SectorLabel : WorkshopSector(section);
                    return $"«{design.Name}» · версия {revision.Number}. {name}. Слоёв: {revision.Layers.Count}. "
                        + $"Сетка {revision.Rows} × {revision.Columns}. Мест для держателей в эскизе: {revision.Capacity}.";
                }
                break;
            case "PersonalGroupDuty":
                var duty = _world.Career?.Duties?.FirstOrDefault(d => d.Record == entry.Id && d.Group == group);
                if (duty?.Kind is not (CareerDutyKind.CouncilBallot or CareerDutyKind.TableQuestion)) break;
                var question = _world.PolicyDisputes.FirstOrDefault(q => q.Id.Value == duty.Subject && q.OrganizationId == group);
                if (question is null) break;
                var title = PolicyTitle(question.PolicyId, question.Title);
                if (duty.Kind == CareerDutyKind.TableQuestion) return $"На рассмотрение группы внесён вопрос «{title}».";
                if (duty.Ballot is { } ballot)
                    return $"Голосование по вопросу «{title}». За — {ballot.For}, против — {ballot.Against}, воздержались — {ballot.Abstentions}.";
                break;

            case "ChoreographyOutcome":
                var display = _world.Choreographies.FirstOrDefault(d => d.Involves(group) && d.Outcome?.HistoryId == entry.Id);
                if (display?.Outcome is not { } result) break;
                var home = _world.Fixtures.FirstOrDefault(f => f.Id == display.FixtureId);
                if (home is null) break;
                return $"{FixtureLabel(home)} · {MatchDate(result.ResolvedOn)}. «{LayoutName(display.LayoutId, display.LayoutLabel)}». "
                    + $"{ResultLabel(result.Result)}. Участвовали: {result.Participants}, требовалось: {display.MinimumParticipants}.";

            case "MatchdayOutcome":
                var plan = _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == group && p.Outcome?.HistoryId == entry.Id);
                if (plan?.Outcome is not { } match) break;
                var fixture = _world.Fixtures.FirstOrDefault(f => f.Id == plan.FixtureId);
                if (fixture is null) break;
                var verb = plan.Venue == MatchdayVenue.Away ? "На выезд приехали" : "На матче присутствовали";
                return $"{FixtureLabel(fixture)} · {MatchDate(match.ResolvedOn)}. {OptionLabel(plan.OptionId)}. "
                    + $"{verb}: {match.Attendance} из {match.EligibleRoster}.";

            case HeadquartersCatalog.RentPaidHistoryType:
                var rent = _world.HeadquartersCharges.Where(c => c.OrganizationId == group && c.HistoryId == entry.Id
                    && c.Kind == HeadquartersChargeKind.WeeklyRent).OrderBy(c => c.DueOn).ToArray();
                if (rent.Length == 0) break;
                var period = rent.Length == 1 ? $"за неделю с {MatchDate(rent[0].DueOn)}"
                    : $"за {rent.Length} нед. с {MatchDate(rent[0].DueOn)}";
                return $"Группа «{OrganizationName(group)}» оплатила аренду {period}. Из кассы списано {Money(rent.Sum(c => c.Amount))}.";

            case HeadquartersCatalog.RoomLostHistoryType:
                var loss = _world.HeadquartersDecisions.FirstOrDefault(d => d.OrganizationId == group && d.HistoryId == entry.Id);
                if (loss is null) break;
                return $"Аренда прекращена. К {MatchDate(loss.EffectiveOn)} группа не внесла {Money(loss.WeeklyRent)}. "
                    + $"Владелец помещения удержал залог {Money(loss.Deposit)}.";

            case WorldState.SeasonCompletedHistoryType:
                var season = _world.Seasons.FirstOrDefault(s => s.CompletionHistoryId == entry.Id);
                if (season is null) break;
                var leaders = _simulator.SeasonStatus(season.Id).Standings.Where(row => row.Position == 1).ToArray();
                if (leaders.Length == 0) break;
                var clubs = string.Join(", ", leaders.Select(row => _world.Clubs[row.ClubId].Name));
                return $"{season.DisplayName} · сезон завершён {MatchDate(entry.Date)}. "
                    + $"{(leaders.Length == 1 ? "Первое место" : "Первое место разделили")}: {clubs}. Очки: {leaders[0].Points}.";
        }
        return null;
    }
}
