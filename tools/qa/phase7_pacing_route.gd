extends "matchday_pointer_route.gd"

# Deliberately book the second fixture before playing the first. Opening the
# workshop on its default date would miss the intended ticket in this case.
var actions: Array[String] = []

func step(id: String) -> bool:
    if not await click(id, true): return false
    actions.append(id)
    return true

func run() -> void:
    var isolated := "terrace-pacing-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Startup failed"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")): return
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        for i in 3: await process_frame
    if not await click("nav-matchday", true): return
    # Let the first stadium build and the fixture strip finish layout before
    # resolving the button. Never retry a charge or an input after mouse-down.
    for frame in 5: await process_frame
    if not await click(choose("24 Jul", "24 июля"), false, true): return
    var initial := await read_pointer_save()
    if not check(initial.get("CurrentDate") == "2026-07-01" and find_button("travel-pay-", true, true) == null,
        "A default quote should not arm payment"): return
    if not await step("travel-preview-away-charter"): return
    if not check(find_button("travel-pay-away-charter", true) != null and find_button("travel-pay-away-rail", true) == null,
        "Only the selected fare should be payable"): return
    if not await step("travel-preview-away-rail"): return
    var charge := find_button("travel-pay-away-rail", true)
    if not check(charge != null and "90" in charge.text and choose("24 July", "24 июля") in charge.text
        and find_button("travel-pay-away-charter", true) == null and find_button("travel-focus-fare", true) != null,
        "Missing dated rail payment, wrong selection or detailed review link"): return
    var quoted := await read_pointer_save()
    if not check(quoted.Transactions == initial.Transactions and quoted.MatchdayPlans == initial.MatchdayPlans,
        "Comparing fares spent money"): return
    if not await page_print("01-rail"): return
    if not await step("travel-pay-away-rail"): return
    var before := find_button("matchday-cancel-travel", true)
    if not check(before != null and not before.disabled and find_button("travel-pay-", true, true) == null,
        "Paid trip should be cancellable, not payable again"): return
    if not await step("matchday-open-rehearsal"): return
    var paid := await read_pointer_save()
    if not check(paid.Transactions.size() == initial.Transactions.size() + 1 and paid.Transactions.back().Amount == -90
        and paid.MatchdayPlans.size() == initial.MatchdayPlans.size() + 1, "Expected a single rail payment"): return
    var plan: Dictionary = paid.MatchdayPlans.back()
    var day := current_scene.find_child("chant-fixture", true, false) as OptionButton
    if not check(day != null and day.is_visible_in_tree() and day.selected > 0 and day.get_item_metadata(day.selected) == plan.FixtureId
        and plan.TransactionId == paid.Transactions.back().Id, "Rehearsal missed the booked fixture"): return
    # Same non-pointer motif selection as the recording. Keep it separate from
    # clicks on named buttons and from QA-only snapshots.
    var motif := current_scene.find_child("chant-motif", true, false) as OptionButton
    motif.select(1)
    motif.item_selected.emit(1)
    await process_frame
    if not await step("chant-pairs"): return
    var quote := current_scene.find_child("chant-quote", true, false) as Label
    var confirm := find_button("chant-prepare", true)
    if not check(confirm != null and "60" in confirm.text and "45" in quote.text
        and choose("locks the trip", "нельзя отменить") in quote.text, "Missing price, cancellation lock or refund"): return
    if not await page_print("02-rehearsal"): return
    if not await step("chant-prepare"): return
    if not check(confirm.disabled, "A second rehearsal was offered"): return
    if not await step("chant-open-match"): return
    var ticket := current_scene.find_child("matchday-fixture-date", true, false) as Label
    var total := current_scene.find_child("matchday-net-paid", true, false) as Label
    if not await page_print("03-ticket"): return
    if not check(ticket != null and ticket.is_visible_in_tree() and ticket.get_meta("fixture_date","") == "2026-07-24",
        "Wrong return date"): return
    if not check(total != null and total.text == "150", "Wrong total " + str(total.text if total else "missing")): return
    var after := find_button("matchday-cancel-travel", true)
    if not check(find_button("matchday-open-rehearsal", true) == null
        and after != null and after.disabled and not after.tooltip_text.is_empty(), "Missing cancellation lock or reason"): return
    var rehearsed := await read_pointer_save()
    if not check(rehearsed.Transactions.size() == paid.Transactions.size() + 1 and rehearsed.Transactions.back().Amount == -60
        and rehearsed.ChantPlans.size() == 1 and rehearsed.ChantPlans[0].AttendancePlanId == plan.Id
        and rehearsed.ChantPlans[0].TransactionId == rehearsed.Transactions.back().Id, "Rehearsal ledger mismatch"): return
    if not await click("campaign-load-command", true): return
    var status := current_scene.find_child("campaign-status", true, false) as Label
    var ready := choose("Campaign loaded.", "Кампания загружена.")
    for frame in 600:
        if status.text == ready: break
        await process_frame
    if not check(status.text == ready, "Reload failed"): return
    var restored := await read_pointer_save()
    if not check(restored.ChantPlans == rehearsed.ChantPlans and restored.MatchdayPlans == rehearsed.MatchdayPlans
        and restored.Transactions == rehearsed.Transactions, "Saved commitments drifted"): return
    for i in 2:
        if not await click("campaign-advance-fixture", true): return
    var played := await read_pointer_save()
    var songs: Array = played.ChantPlans.filter(func(c): return c.Id == rehearsed.ChantPlans[0].Id)
    if not check(played.CurrentDate == "2026-07-24" and songs.size() == 1 and songs[0].get("Outcome") != null
        and songs[0].Outcome.PerformedOn == played.CurrentDate and songs[0].Outcome.Voices.size() == 2,
        "Wrong performance after reload"): return
    print("GODOT PHASE7 PACING PASS ", choose("EN", "RU"), " buttons=", actions.size(), " motif=1 debits=90+60 voices=2 ", actions)
    root.close_requested.emit()
