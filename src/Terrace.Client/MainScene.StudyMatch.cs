using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One free, editable cut in this practice copy. All dates, cash, participant counts,
    // terms, custody and the result still come from the normal campaign.
    private void PrepareStudyMatch()
    {
        var stripes = Enumerable.Range(0, 3).Select(row =>
            new DesignElement(DesignElementKind.Cards, row, 0, 1, 12,
                row == 1 ? DesignColour.White : DesignColour.Red, DesignMaterial.Card)
            { LayerId = _world.NextDeterministicGuid() }).ToArray();
        _simulator.SaveStandDesign(GetSelectedOrganization().Id, null,
            _launchRussian == true ? "Три полосы" : "Three stripes", StandDesignCatalog.LowerBlock, stripes);
    }

    private void StudyMatch(ref StudyCue cue)
    {
        StudyCue Hint(string en, string ru, bool met = false, string target = null) => new(BiographyText(en, ru), met, Target: target);
        // The first saved design belongs to this lesson even after the player changes
        // language, adds a revision or creates a second design.
        var design = _world.StandDesigns.FirstOrDefault();
        if (design == null) return;
        var owner = _world.Organizations[design.OwnerId];
        if (_world.SelectedOrganizationId != owner.Id)
        {
            cue = Hint($"Switch back to {owner.Name} to follow this order.",
                $"Чтобы проследить за заказом, вернитесь к группе {owner.Name}.");
            return;
        }
        var fixture = _world.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club && f.HomeClubId == owner.ClubId)
            .MinBy(f => f.Date);
        if (fixture == null) return;
        var order = _simulator.ChoreographyFor(owner.Id, fixture.Id);
        var lot = order == null ? null : _simulator.PrintMaterialsFor(owner.Id, fixture.Id);
        const int revision = 1;
        if (order == null && fixture.Result != null)
            _observation?.Record(StudyObservation.Action.MissedPrint, _studyStep);
        if ((order != null && (order.Cancellation != null || order.Partner != null ||
                lot?.DesignId != design.Id || lot.Revision != revision)) ||
            (order == null && (design.Latest.Number != revision || fixture.Result != null)) ||
            (order?.Outcome is { Result: not ChoreographyResult.Partial }))
        {
            cue = Hint("The plan changed. Save & exit practice, then start this lesson over to try a short crew.",
                "План изменился. Сохраните и выйдите, затем начните занятие сначала для показа с неполным составом.");
            return;
        }

        if (order == null)
        {
            var estimate = _simulator.EstimateStandDesign(design.Id, revision);
            if (fixture.Date.DayNumber - _world.CurrentDate.DayNumber < estimate.PreparationDays)
            {
                _observation?.Record(StudyObservation.Action.MissedPrint, _studyStep);
                cue = Hint("The print deadline has passed. Save & exit practice and start the lesson over.",
                    "Печать уже не успеют закончить. Сохраните и выйдите, затем начните занятие сначала.");
                return;
            }
            var reviewing = _homeOrderFixtureId == fixture.Id && _choreoPartnerId == null &&
                _choreoLayoutId == StandDesignCatalog.LayoutIdFor(design.Id, revision) &&
                StudyVisible("matchday-choreography-commit");
            var editing = _designPicker.IsVisibleInTree();
            var selected = editing && _editedDesign == design.Id && SavedStandMatchesDraft(design);
            if (_studyStep == 0 || !editing && !reviewing)
                cue = Hint("Open Workshop to find the artwork for our first home match.",
                    "Откройте мастерскую. Там хранится эскиз к первому домашнему матчу.", editing || reviewing, "nav-culture");
            else if (editing && _editedDesign == design.Id && !selected)
                cue = Hint("Undo your changes to try the original print. Saving a revision changes this exercise.",
                    "Отмените правки, чтобы попробовать исходный рисунок. Новая версия изменит задание.");
            else if (_studyStep == 1 || editing && !selected)
                cue = Hint($"Under Layers, choose “{design.Name}” from the design list. Printing is still unpaid.",
                    $"В разделе «Слои» выберите в списке эскизов «{design.Name}». Печать ещё не оплачена.", selected || reviewing, "saved-study-design");
            else if (_studyStep == 2 || !reviewing)
                cue = Hint($"Choose Review revision 1. Check today's crew against the {estimate.MinimumParticipants} holders needed.",
                    $"Нажмите «К матчу» у эскиза. Проверьте, хватит ли людей. Нужно держателей — {estimate.MinimumParticipants}.", reviewing, "workshop-review-saved-design");
            else
                cue = Hint($"Pay {Money(estimate.Budget)} for “{design.Name}”. Payment is final, even if the crew falls short.",
                    $"Оплатите «{design.Name}» за {Money(estimate.Budget)}. Деньги не вернутся даже при нехватке людей.",
                    target: "matchday-choreography-commit");
            return;
        }

        // A paid batch has passed PrintMaterialsFor's transaction, approved revision
        // and original confirmation checks. A forecast alone is never a deployment.
        if (_studyStep <= 3)
        {
            cue = Hint("Paid order recorded.", "Заказ оплачен.", true);
            return;
        }
        var date = OverviewDate(fixture.Date);
        if (order.Outcome == null)
        {
            if (_studyStep == 4)
            {
                var source = FindChild("run-source", true, false) as Label;
                var inspected = lot.Custody == PrintCustody.Reserved && StudyVisible("matchday-paid-materials") &&
                    source != null && source.IsVisibleInTree() && source.GetMeta("order", "").AsString() == order.Id.Value.ToString();
                // The ordinary centred sheet straddles the practice line at 16:9.
                // Keep both the next instruction and the bottom of the sheet legible.
                if (inspected && source.GetWindow() is { } sheet && sheet.IsEmbedded())
                {
                    var top = Mathf.CeilToInt(_studyHint.GetGlobalRect().End.Y) + 4;
                    if (sheet.Position.Y < top && top + sheet.Size.Y <= GetViewport().GetVisibleRect().End.Y)
                        sheet.Position = new Vector2I(sheet.Position.X, top);
                }
                cue = Hint($"Matchday · {date}. Find the {lot.Total} reserved cells on the ticket and open Forecast this print.",
                    $"День матча · {date}. Найдите резерв на билете ({lot.Total} яч.) и нажмите «Прогноз показа».", inspected,
                    StudyVisible("matchday-paid-materials") ? "matchday-run-study" : "nav-matchday");
            }
            else
                cue = Hint("Turnout can change. Choose To next fixture to see who actually takes part.",
                    "Прогноз может измениться. Нажмите «К матчу», чтобы проверить явку.",
                    target: "campaign-advance-fixture");
            return;
        }

        var actual = order.Outcome;
        // The player can advance the clock before studying the forecast. At that
        // point the paid order is still inspectable, but a forecast would be false.
        if (_studyStep == 4)
        {
            cue = Hint($"Matchday · {date}. The {lot.Total} cells are used. Open the paid order below the stand.",
                $"День матча · {date}. Израсходовано {lot.Total} яч. Под трибуной откройте оплаченный заказ.",
                _archiveShownId == order.ConfirmationHistoryId && _archiveFile.IsVisibleInTree(), "home-display-original-order");
            return;
        }
        if (_studyStep <= 6)
        {
            var onStand = lot.Custody == PrintCustody.Issued &&
                FindChild("home-display-result", true, false) is Control spread && spread.IsVisibleInTree() &&
                spread.GetMeta("display_id", "").AsString() == order.Id.Value.ToString("N");
            if (!onStand || _studyStep == 5 || PresentationSettingsDialog.ReducedMotion)
                cue = Hint($"Matchday · {date}. Compare the used batch with the stand. Some cards stayed down.",
                    $"День матча · {date}. Сверьте расход с трибуной. Подняли только часть карточек.", onStand);
            else
                cue = Hint("Choose Replay display below the stand. Watch for gaps in the stripes.",
                    "Нажмите «Повтор показа» под трибуной. Посмотрите, где остались пробелы.",
                    StudyTapped("matchday-replay") && FindChild("matchday-stand-stage", true, false) is StandSectionProof stage &&
                    stage.GetMeta("playing", false).AsBool(), "matchday-replay");
            return;
        }
        // The direct report link and an explicit selection of this exact record
        // in the archive both count. Its payment is a different history entry.
        var filed = _archiveEntryId == actual.HistoryId && _archiveShownId == actual.HistoryId &&
            _archiveFile.IsVisibleInTree();
        cue = new StudyCue(BiographyText(
            $"Matchday · {date}. Only {actual.Participants} of {order.MinimumParticipants} holders came. Under the stand, open the match report.",
            $"День матча · {date}. Пришли {actual.Participants} из {order.MinimumParticipants} держателей. Под трибуной нажмите «Открыть запись матча»."),
            filed, Last: true, Target: "home-display-outcome-record");
    }
}
