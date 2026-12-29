extends "phase73_matchday_route.gd"

# Same two-revision workshop and programme purchase as the full/partial rig.
# Both branches start from New campaign. No edited or pre-resolved input slot.
func before_fixture() -> bool:
    if not need(wave and not shortfall and folder.is_absolute_path() and
        not FileAccess.file_exists(folder.path_join("creative.json")),
        "Use --wave-eight with a fresh TERRACE_CAPTURE_DIR and no --shortfall"): return false
    if not await super.before_fixture(): return false
    if not await project_outcome(OS.get_cmdline_user_args().has("--withdrawal")):
        failed = true
    # This route has played and reloaded the match itself. The ordinary rig
    # would now advance to another date and require a positive holder count.
    return false

func project_receipt(state: Dictionary, paid: Dictionary) -> bool:
    var order: Dictionary = state.Choreographies[0]
    var original: Dictionary = paid.Choreographies[0]
    var owner: String = paid.SelectedOrganizationId
    var group: Array = state.Organizations.filter(func(o): return o.Id == owner)
    if not need(state.StandDesigns == paid.StandDesigns and state.Choreographies.size() == 1 and
        order.OrganizationId == owner and order.Design == original.Design and order.Pattern == original.Pattern and
        order.Id == original.Id and order.FixtureId == original.FixtureId and order.Cost == 40 and
        order.Edition.Cost == 48 and order.Edition.Programme == 4 and group.size() == 1 and group[0].Cash == 912,
        "Artwork, programme or cash diverged from the paid project"): return false
    var ledger: Array = state.Transactions.filter(func(t): return t.Source == owner or t.Destination == owner)
    if not need(ledger.size() == 2 and ledger == paid.Transactions.filter(func(t):
        return t.Source == owner or t.Destination == owner), "Repeated debit or unexpected reimbursement"): return false
    for row in [[order.TransactionId, "Choreography", -40, order.ConfirmationHistoryId, "ChoreographyConfirmed"],
        [order.Edition.Payment, "StandEdition", -48, order.Edition.Receipt, "StandEditionOrdered"]]:
        var debits := ledger.filter(func(t): return t.Id == row[0] and t.Source == owner and t.Category == row[1] and t.Amount == row[2] and t.Date == order.ConfirmedOn)
        var marks: Array = state.History.filter(func(h): return h.Id == row[3] and h.Type == row[4])
        if not need(debits.size() == 1 and marks.size() == 1 and marks[0].Date == order.ConfirmedOn and
            row[0] in marks[0].RelatedEntityIds and order.Id in marks[0].RelatedEntityIds and
            order.FixtureId in marks[0].RelatedEntityIds, "Ledger receipt lost its source " + row[1]): return false
    return true

func project_archive(order: Dictionary, withdrawn: bool) -> bool:
    var source := gid(order.Cancellation.HistoryId if withdrawn else order.Outcome.HistoryId)
    var link := named("stand-withdrawal-source" if withdrawn else "home-display-outcome-record") as Button
    if not await activate(link): return false
    for i in 5: await process_frame
    var record := named("archive-open-document")
    var detail := named("archive-selected-detail") as Label
    if not need(record != null and gid(record.get_meta("history_id", "")) == source and
        detail != null and detail.is_visible_in_tree() and (not withdrawn or
        ("40" in detail.text and "48" in detail.text and "88" in detail.text)),
        "Wrong outcome source or incomplete withdrawal cost"): return false
    if not await shot("08-archive", detail): return false
    for pair in [[order.TransactionId, "40", "09-print"], [order.Edition.Payment, "48", "10-programme"]]:
        var id := gid(pair[0])
        var payment := named("archive-payment-" + id) as Button
        if not need(payment != null and gid(payment.get_meta("transaction_id", "")) == id and
            pair[1] in payment.text, "Wrong archive debit " + pair[1]): return false
        if not await activate(payment): return false
        var receipt := named("cashbook-receipt")
        if not need(receipt != null and receipt.is_visible_in_tree() and
            gid(receipt.get_meta("transaction_id", "")) == id, "Wrong cashbook receipt"): return false
        if not await shot(pair[2], receipt, 0.04): return false
        if not await activate(named("ledger-return-to-index") as Button): return false
        for i in 5: await process_frame
        if not need(gid(named("archive-open-document").get_meta("history_id", "")) == source,
            "Returning from the ledger lost the performance record"): return false
    return true

func project_outcome(withdrawn: bool) -> bool:
    var paid := await snapshot()
    var order: Dictionary = paid.Choreographies[0]
    var design: Dictionary = paid.StandDesigns[0]
    var reason := "Cancelled" if withdrawn else "NoHolders"
    if not need(paid.CurrentDate == "2026-07-01" and design.Revisions.size() == 2 and
        design.Revisions[0].Layers.size() == 2 and design.Revisions[1].Layers.size() == 4 and
        order.Design.DesignId == design.Id and order.Design.Revision == 1 and order.MinimumParticipants == 2 and
        order.Outcome == null and order.get("Cancellation") == null and order.Edition.Result == null,
        "Expected the earlier paid revision with two stencils"): return false
    if not project_receipt(paid, paid) or not await check_material_lot(paid, "03-lot-reserved"): return false
    if withdrawn:
        if not await choose_withdrawal(false, 88): return false
        if not need(await snapshot() == paid, "Dismissing the confirmation changed the order"): return false
        if not await choose_withdrawal(true, 88): return false
        if not await withdrawn_stage("04-withdrawn"): return false
    else:
        for action in ["nav-world", "world-open-rules", "ownership-follow"]:
            if not await activate(named(action) as Button): return false
        if not await shot("04-access", named("access-inquiry")): return false
    var committed := await snapshot()
    if not project_receipt(committed, paid): return false
    if withdrawn:
        if not need(committed.Choreographies[0].get("Cancellation") != null and
            committed.Choreographies[0].Cancellation.CancelledOn == paid.CurrentDate,
            "Withdrawal missing before kickoff"): return false
    elif not need(committed.ClubTransitions.size() == 1 and committed.ClubTransitions[0].TransferOn == "2026-07-04"
        and committed.Choreographies == paid.Choreographies, "Expected Fan ID to change after payment"): return false
    if not await activate(named("campaign-advance-fixture") as Button): return false
    var played := await snapshot()
    var final: Dictionary = played.Choreographies[0]
    if not need(played.CurrentDate == "2026-07-10" and played.Fixtures.any(func(f):
        return f.Id == order.FixtureId and f.Result != null), "Wrong game or match not played"): return false
    if not project_receipt(played, paid): return false
    if withdrawn:
        if not need(played.Choreographies == committed.Choreographies and final.Outcome == null and
            final.Edition.Result == null, "A withdrawn design was performed"): return false
    elif not need(final.get("Cancellation") == null and final.Outcome != null and
        final.Outcome.Result == 0 and final.Outcome.Quality == 0 and final.Outcome.ResolvedOn == played.CurrentDate and
        final.Outcome.OrganizerParticipantIds == [] and final.Outcome.PartnerParticipantIds == [] and
        final.Edition.Result == 1, "The failed design gained holders, a quality score or a programme"): return false
    var record: String = final.Cancellation.HistoryId if withdrawn else final.Outcome.HistoryId
    var notices: Array = played.History.filter(func(h): return h.Type in ["ChoreographyOutcome", "ChoreographyCancelled"] and order.Id in h.RelatedEntityIds)
    if not need(notices.size() == 1 and notices[0].Id == record and order.FixtureId in notices[0].RelatedEntityIds
        and notices[0].Date == (paid.CurrentDate if withdrawn else played.CurrentDate),
        "Lost or duplicated the dated outcome"): return false
    var target := OS.get_environment("TERRACE_RECEIPT")
    if not target.is_empty() and not need(target.is_absolute_path() and not FileAccess.file_exists(target) and
        DirAccess.copy_absolute(ProjectSettings.globalize_path("user://campaign-save.json"), target) == OK,
        "A fresh absolute receipt path is required"): return false
    if not await activate(button("+1 day", "+1 день")) or not await activate(button("Load", "Загрузить")): return false
    for i in 900:
        await process_frame
        if named("campaign-loading") == null: break
    if not need(named("campaign-status").text == local("Campaign loaded.", "Кампания загружена."), "Load failed"): return false
    var restored := await snapshot()
    if not need(restored == played, "Reload changed the played campaign"): return false
    if not await activate(named("nav-matchday") as Button): return false
    var dates := named("fixture-binding").find_children("*", "Button", true, false).filter(
        func(b): return gid(b.get_meta("fixture_id", "")) == gid(order.FixtureId))
    if not need(dates.size() == 1, "Missing date in the binding"): return false
    if not dates[0].button_pressed and not await activate(dates[0]): return false
    var stage := named("matchday-stand-stage")
    var reason_line := named("stand-shortfall") as Label
    if not need(stage != null and stage.is_visible_in_tree() and stage.get_meta("coverage", -1.0) == 0.0 and
        stage.get_meta("display_withdrawn") == withdrawn and stage.get_meta("edition_result") == ("" if withdrawn else "Absent")
        and reason_line != null and reason_line.get_meta("issue") == reason and
        (withdrawn or "Fan ID" in reason_line.text), "Missing recorded cause or false deployment"): return false
    if not await shot("05-ground", named("stand-camera-bar"), 0.02): return false
    if not need(stage.get_meta("deployed_cells", 0) == 0 and stage.get_meta("visible_gripping_hands", 0) == 0
        and stage.get_meta("cloth_top_lines",0)==0 and stage.get_meta("cloth_top_eyes",0)==0 and stage.get_meta("cloth_top_sockets",0)==0,
        "The stand shows material or hands after a setback"): return false
    if not await shot("06-reason", reason_line): return false
    if not await check_material_lot(restored, "07-lot-retained"): return false
    if not withdrawn:
        var page := named("home-display-result")
        var count := named("home-display-attendance")
        if not need(page != null and gid(page.get_meta("design_id")) == gid(design.Id) and
            page.get_meta("revision") == 1 and count != null and count.get_meta("participants") == 0 and
            count.get_meta("quality") == 0, "Empty crew not reported against the paid revision"): return false
    if not await project_archive(final, withdrawn): return false
    if not need(await snapshot() == played, "Reading the archive changed the restored campaign"): return false
    print("GODOT PROJECT OUTCOMES PASS ", local("EN", "RU"), " ", root.size, " reason=", reason,
        " revision=1 retained=20 paid=88 participants=0 reload=1")
    return true
