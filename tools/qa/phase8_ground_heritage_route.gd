extends "career_path_route.gd"

# Opt into the North Bank move only after a real paid design and home visit.
# The --gate variant deliberately submits no second design, so the external vote fails.
func desk() -> bool:
    for key in ["end-open","end-filed"]:
        if node(key) != null and node(key).is_visible_in_tree(): return true
    if not await click("nav-world",true) or not await click("world-open-rules",true): return false
    return check(node("end-open") != null or node("end-filed") != null,"No eligible sector source")

func run() -> void:
    var dir := "terrace-oldend-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe heritage slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var gate := OS.get_cmdline_user_args().has("--gate")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Startup failed"): return
    await scene_changed
    await process_frame
    if not await click("start-new",true) or not await click("nav-culture",true): return
    var field := node("design-name-input") as LineEdit
    field.text = choose("Our first end","Наша первая трибуна")
    field.text_changed.emit(field.text)
    if not await click("design-cut-cards",true) or not await click("design-save",true): return
    if not await click("workshop-review-saved-design",true) or not await click("matchday-choreography-commit",true): return
    if not await click("matchday-book-on-ticket-home-banner",true): return
    if not await click("campaign-advance-fixture",true): return
    var source := await read_pointer_save()
    if not check(not source.has("OldEnd") and source.Choreographies[0].Outcome.OrganizerParticipantIds.size()>0,"Missing paid display"): return
    if not await desk() or not await capture("01-invitation.png"): return
    if gate and not await click("end-goal-PreserveGate",true): return
    if not await click("end-guarantee",true) or not await click("end-review",true): return
    if not await capture("02-review.png") or not await click("end-cancel",true): return
    var check_only := await read_pointer_save()
    if not check(not check_only.has("OldEnd") and source.Transactions == check_only.Transactions,"Cancelled plan charged or moved the ground"): return
    if not await click("end-review",true) or not await click("end-submit",true): return
    if not await capture("03-filed.png"): return
    var filed := await read_pointer_save()
    if not check(filed.FormatVersion>=81 and filed.OldEnd.First.Report.Value==source.Choreographies[0].Outcome.HistoryId and
        filed.Transactions.back().Amount == -12 and filed.OldEnd.Guarantee and filed.OldEnd.LastMatch == "2026-08-07",
        "Incorrect handover date, source or budget"): return
    if not await reload_career() or not await desk(): return
    if not await click("end-last",true) or not await click("matchday-book-on-ticket-home-banner",true): return
    for i in 2:
        if not await click("campaign-advance-fixture",true): return
    if not await click("campaign-advance-day",true) or not await desk(): return
    if not await capture("04-decision.png"): return
    var end := await read_pointer_save()
    if not check(end.OldEnd.Settlement != null and end.OldEnd.FarewellRecord != null, "Missing dated farewell and decision"): return
    var close: Dictionary = end.OldEnd.Settlement
    if not check(close.Review.Returned and close.Review.Collected>0 and close.Review.Decision == (1 if gate else 4) and
        end.PassportStamps[0].Ground == "North Bank Ground" and end.OldEnd.First == filed.OldEnd.First,
        "Expected an independent decision and an intact old stamp"): return
    if gate:
        if not check(close.Debit == null and node("end-plate")==null,"Refused proposal was paid out"): return
    else:
        if not check(end.Transactions.filter(func(t): return t.Id == close.Debit and t.Amount == -32).size()==1,"Invalid deed payment"): return
        if not await click("end-plate",true) or not await capture("05-plate.png"): return
        if not check(node("museum-ground-plate") != null and node("museum-ground-plate").is_visible_in_tree(),"Plate absent"): return
        var plate := str(node("museum-record").get_meta("object_id",""))
        if not check(not plate.is_empty() and node("museum-recent-paper").get_meta("history_id","") ==
            str(close.Record.Value).replace("-",""),"Wrong transfer receipt"): return
        if not await click("museum-recent-paper",true) or not await capture("05b-deed.png"): return
        if not await click("archive-return-to-source",true): return
        if not await click("museum-tab-exhibitions",true) or not await click("museum-exhibition-pick",true): return
        if not await click("museum-exhibition-open",true) or not await capture("05c-exhibit.png"): return
        if not check(node("exhibition-open-"+plate)!=null,"Plate was not exhibited"): return
        var opened := await read_pointer_save()
        if not check(opened.Transactions==end.Transactions,"An exhibition rebilled the plate"): return
    if not await reload_career() or not await desk() or not await capture("06-reload.png"): return
    var restored := await read_pointer_save()
    if not check(restored.OldEnd==end.OldEnd and restored.Transactions==end.Transactions,"Handover replayed or payment changed"): return
    print("GODOT GROUND HERITAGE PASS ",choose("EN","RU")," ",root.size," ", "refused" if gate else "acquired",
        " dues=",close.Review.Collected," handover=",close.On)
    root.close_requested.emit()
