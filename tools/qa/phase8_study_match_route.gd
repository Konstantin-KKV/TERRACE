extends "phase8_run_route.gd"

# Inherits the random, guarded user:// sandbox and Godot display/input helpers.
const MATCH_BANK := "user://practice-v1/match/"
const SLOT := "user://campaign-save.json"
var protected_sha: String
var attempt: String

func wait_node(key: String) -> bool:
    for frame in 500:
        await process_frame
        if current_scene and named(key) and named(key).is_visible_in_tree() and named("campaign-loading") == null:
            return true
    return need(false,"Never reached "+key)

func progress(step: int, done := false) -> bool:
    var hint: Label
    for frame in 200:
        await process_frame
        hint = named("study-hint") as Label
        if hint and hint.get_meta("step",-1)==step and hint.get_meta("complete",false)==done:
            for i in 3: await process_frame
            print("Lesson ",step," ",hint.text)
            return need(hint.is_visible_in_tree() and root.get_visible_rect().encloses(hint.get_global_rect()) and
                hint.get_line_count()==hint.get_visible_line_count(),"Clipped practice text")
    return need(false,"Step %d (%s) unavailable: %s" % [step,done,hint.text if hint else "missing hint"])

func start_match(resume: bool, at_step: int, complete := false) -> bool:
    if not await use("study-open"): return false
    var launch := "study-resume-match" if resume else "study-start-match"
    if not await activate(named(launch) as Button) or not await wait_node("study-hint"): return false
    return await progress(at_step,complete)

func exit_match(step: int, complete := false) -> Dictionary:
    if not await activate(named("study-return") as Button) or not await wait_node("study-open"): return {}
    if not need(FileAccess.get_sha256(SLOT)==protected_sha,"Practice changed the original slot"): return {}
    var mark: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(MATCH_BANK+"bookmark.json"))
    if not need(mark.Step==step and mark.Complete==complete and (attempt.is_empty() or attempt==mark.Attempt),"Wrong resume point"): return {}
    attempt = mark.Attempt
    var raw := FileAccess.get_file_as_bytes(MATCH_BANK+("a.json" if mark.Bank==0 else "b.json"))
    var data: Variant = JSON.parse_string(raw.decompress_dynamic(33554432,FileAccess.COMPRESSION_GZIP).get_string_from_utf8())
    if not need(data is Dictionary and data.RandomSeed==99,"Invalid lesson bank"): return {}
    return data

func check_stock(issued: bool) -> bool:
    var lot := named("order-material-lot") as Label
    var cut := named("matchday-paid-materials") as Label
    var state := local("Used","Израсходовано") if issued else local("Reserved","В резерве")
    return need(lot and cut and lot.is_visible_in_tree() and cut.is_visible_in_tree() and state in lot.text and
        lot.get_meta("material_cells")==36 and local("card × 36","картон × 36") in cut.text,"Ticket stock did not match the print")

func choose_report(id: String) -> bool:
    var entries := named("archive-records") as ItemList
    if not need(entries and entries.is_visible_in_tree(),"Archive index hidden"): return false
    # The archive runs newest first. The later report is above the earlier debit.
    entries.grab_focus()
    await process_frame
    for i in entries.item_count:
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = KEY_UP
            event.pressed = down
            root.push_input(event)
            await process_frame
        print("Archive selection ",entries.get_selected_items())
        if named("archive-open-document").get_meta("history_id")==id: return true
    return need(false,"Missing history row")

func exercise() -> void:
    var manual_report := OS.get_cmdline_user_args().has("--manual-archive")
    var static_result := OS.get_cmdline_user_args().has("--reduced")
    var missed_forecast := OS.get_cmdline_user_args().has("--past-forecast")
    if static_result:
        for i in 8: await process_frame
        if not await use("presentation-open"): return
        var dialog := current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
        if not need(dialog and dialog.visible,"No presentation settings"): return
        (dialog.find_child("presentation-reduced-motion",true,false) as CheckButton).button_pressed = true
        dialog.get_ok_button().pressed.emit()
        for i in 4: await process_frame
    if not await activate(button("New campaign","Новая кампания")) or not await wait_node("nav-culture"): return
    var initial := await snapshot()
    if not need(not initial.is_empty(),"No user-slot sentinel"): return
    protected_sha = FileAccess.get_sha256(SLOT)
    if not await use("campaign-main-menu"): return
    var confirm := current_scene.find_child("leave-campaign",true,false) as ConfirmationDialog
    if not need(confirm and confirm.visible,"Missing menu confirmation"): return
    confirm.get_ok_button().pressed.emit()
    if not await wait_node("study-open") or not await start_match(false,0): return
    if not await use("nav-records") or not await progress(0): return
    if not await use("nav-culture") or not await progress(1) or not await shot("01-workshop"): return
    if not await select_revision(local("Three stripes","Три полосы")) or not await progress(2): return
    if not await shot("02-art") or not await pointer_action(named("workshop-review-saved-design") as Button): return
    if not await progress(3) or not await shot("03-terms",named("home-order-sheet")): return
    if not await use("matchday-choreography-commit") or not await progress(4): return
    if not await shot("04-ticket",named("order-material-lot"),0.5) or not check_stock(false): return
    var reserved := await exit_match(4)
    if not need(reserved.get("Choreographies",[]).size()==1 and reserved.StandDesigns.size()==1,"Missing paid print"): return
    var paid: Dictionary = reserved.Choreographies[0]
    var ledger: Array = reserved.Transactions.filter(func(t): return t.Id==paid.TransactionId)
    if not need(paid.Cost==72 and paid.MinimumParticipants==3 and paid.get("Outcome")==null and ledger.size()==1 and
        ledger[0].Amount==-72 and paid.Design.DesignId==reserved.StandDesigns[0].Id and paid.Design.Revision==1,"Order price or art changed"): return
    if not await start_match(true,4) or not await use("nav-matchday") or not check_stock(false): return
    if missed_forecast:
        if not await use("campaign-advance-fixture") or not await progress(4) or not check_stock(true):return
        if not await use("home-display-original-order") or not await progress(5):return
        if not await activate(button("Open the fixture record  →","Открыть запись матча  →")):return
    else:
        if not await open_sheet(true) or not await progress(5) or not await check_frame("05-forecast",3,72,24): return
        if not need(named("study-hint").get_global_rect().end.y<=sheet.position.y and
            sheet.position.y+sheet.size.y<=root.get_visible_rect().end.y,"Forecast obscured the practice line"):return
        if not need(named("run-source").get_meta("order")==paid.Id,"Forecast used another order") or not await tap("close",true): return
        if not await use("campaign-advance-fixture"):return
    if not await progress(7 if static_result else 6):return
    var stage := named("matchday-stand-stage")
    if not await shot("06-played",stage,0.12) or not check_stock(true): return
    if not need(is_equal_approx(stage.get_meta("coverage"),2.0/3) and stage.get_meta("rendered_people")==2 and
        stage.get_meta("deployed_cells")==24 and named("home-display-attendance").get_meta("participants")==2,"Incorrect partial deployment"): return
    var replay_display := named("matchday-replay") as Button
    if not need(replay_display and replay_display.disabled==static_result,"Replay did not respect motion settings"):return
    if not static_result:
        if not await activate(replay_display) or not await progress(7):return
        await create_timer(0.7).timeout
        if not await shot("06a-replay",stage,0.12):return
        if not need(stage.get_meta("playing",false) and stage.get_meta("visible_extent")>0 and
            stage.get_meta("visible_extent")<stage.get_meta("coverage"),"Replay did not open the cards"): return
        await create_timer(3.0).timeout
        await present_frame()
        if not need(not stage.get_meta("playing") and stage.get_meta("deployed_cells")==24 and
            is_equal_approx(stage.get_meta("visible_extent"),2.0/3),"Playback changed the result"):return
    var report := str(named("home-display-outcome-record").get_meta("history_id"))
    if not await shot("07-count",named("home-display-result")) or not await use("home-display-original-order"): return
    if not await progress(7) or not need(named("archive-open-document").get_meta("history_id")!=report,"Order was its own match report"):return
    if manual_report:
        if not await choose_report(report):return
    else:
        if not await activate(button("Open the fixture record  →","Открыть запись матча  →")):return
        if not await use("home-display-outcome-record"): return
    if not await progress(7,true):return
    if not need(named("archive-open-document").get_meta("history_id")==report,"Wrong history") or not await shot("08-report",named("archive-desk")):return
    var saved := await exit_match(7,true)
    if not need(saved.get("Choreographies",[]).size()==1,"Missing played order"):return
    var played: Dictionary = saved.Choreographies[0]
    if not need(played.Id==paid.Id and played.TransactionId==paid.TransactionId and played.Outcome.Result==1 and
        gid(played.Outcome.HistoryId)==report and saved.History.filter(func(h):return gid(h.Id)==report).size()==1,"Practice history drift"):return
    if not await start_match(true,7,true) or (await exit_match(7,true)).is_empty(): return
    var previous := attempt
    attempt = ""
    if not await start_match(false,0): return
    var replay := await exit_match(0)
    if not need(replay.get("Choreographies",[]).is_empty() and attempt!=previous and replay.CurrentDate==reserved.CurrentDate and
        replay.StandDesigns==reserved.StandDesigns and FileAccess.get_sha256(SLOT)==protected_sha,"Replay leaked an order or touched a slot"):return
    # Advancing an unprepared copy must never award a tutorial completion.
    if not await start_match(true,0) or not await use("campaign-advance-fixture"):return
    await create_timer(0.35).timeout
    if not await progress(0) or not need(local("plan changed","План изменился") in (named("study-hint") as Label).text,
            "The missed order had no recovery guidance"):return
    var missed := await exit_match(0)
    if not need(missed.CurrentDate==saved.CurrentDate and missed.get("Choreographies",[]).is_empty(),
            "Practice fabricated the missed display"):return
    for suffix in [".week-a",".week-b"]:
        if not need(not FileAccess.file_exists(SLOT+suffix),"Match practice wrote a normal weekly save"):return
    print("GODOT MATCH PRACTICE PASS ",root.size," ",local("EN","RU")," paid=72 crew=2/3 used=36 raised=24 resume+replay slot-protected reduced=",static_result," past-forecast=",missed_forecast," manual-archive=",manual_report)
