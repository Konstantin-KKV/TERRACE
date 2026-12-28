extends "phase73_balance_route.gd"

# Use --capacity to enter the inherited isolated-slot and unchanged-input checks.
func rules() -> bool:
    if node("access-inquiry") != null and node("access-inquiry").is_visible_in_tree(): return true
    if not await click("nav-world", true): return false
    return await click("world-open-rules", true)

func capacity(before: Dictionary) -> bool:
    if not check(before.CurrentDate == "2031-07-24" and not before.has("ClubTransitions"), "Expected the actual pre-announcement save"): return false
    if not await rules() or not check(node("regional-watch") != null and node("ownership-follow") == null, "Manual takeover is not a regional option"): return false
    if not await capture("01-watch.png") or not await click("campaign-advance-day", true): return false
    if not await rules() or not check(node("regional-evidence") != null and node("regional-club") != null, "Missing league evidence"): return false
    var source := node("regional-evidence") as Label
    if not check(choose("Relegations","Вылеты") in source.text and "15" in source.text, "Wrong attendance or language"): return false
    if not await capture("02-review.png") or not await click("regional-file", true): return false
    if not await capture("03-file.png") or not await click("campaign-save-command", true): return false
    var slot := read_slot()
    var letters:Array=before.History.filter(func(h):return h.Type.begins_with("ClubInvit"))
    if not check(letters.is_empty() or (letters.size()==1 and letters[0].Type=="ClubInvitationsDeferred"),
        "Unexpected invitation in this regional fixture"):return false
    var required:=64 if letters.is_empty() else 252
    if not check(slot.FormatVersion==required and slot.ClubTransitions.size()==1 and
        slot.History.filter(func(h):return h.Type.begins_with("ClubInvit"))==letters,
        "Expected the regional file and the original invitation record"):return false
    var change: Dictionary = slot.ClubTransitions[0]
    if not check(change.Regional.HomeBookings == 3 and change.Regional.Relegations == 2 and
        node("archive-open-document").get_meta("history_id","") == change.AnnouncementId.Value.replace("-",""), "Unrelated archive record"): return false
    if not await reload_career(): return false
    for week in 3:
        if not await click("campaign-advance-week", true): return false
    if not await rules(): return false
    var verdict := find_button("access-ruling", true)
    if not check(verdict != null and not verdict.get_meta("effective"), "Ruling applied before notice expired"): return false
    if not await capture("04-notice.png"): return false
    for week in 2:
        if not await click("campaign-advance-week", true): return false
    if not await click("campaign-save-command", true) or not await reload_career() or not await rules(): return false
    verdict = find_button("access-ruling", true)
    if not check(verdict != null and verdict.get_meta("effective"), "Missing binding decision"): return false
    var final := read_slot()
    var record: Dictionary = final.ClubTransitions[0]
    if not check(record.TransferId != null and record.Regional == change.Regional and
        record.AccessReviews[0].Decision.Implemented != null, "Ownership or prior table lost"): return false
    if not await capture("05-applied.png"): return false
    print("GODOT REGIONAL PASS ",choose("EN","RU"), " ",root.size, " ",final.CurrentDate," · takeover, consultation, ruling and implementation")
    return true
