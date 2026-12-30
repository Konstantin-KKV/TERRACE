extends "matchday_pointer_route.gd"

# Native pointer and keyboard route with a fresh slot. Use --language=ru or --language=en.
func node(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func step(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event)
        await process_frame

func career_open(name: String) -> bool:
    name=pilot_spelling(name)
    if not await click(choose("New campaign", "Новая кампания")) or not await click("campaign-career-mode", true):
        return false
    var candidates := node("career-candidate") as OptionButton
    for index in candidates.item_count:
        if candidates.get_item_text(index).begins_with(name):
            candidates.select(index)
            candidates.item_selected.emit(index)
            await process_frame
            return await click(choose("Begin as ", "Начать за: ") + name)
    return check(false, "Missing candidate " + name)

func current_record() -> String:
    var detail := node("career-path-detail")
    if detail == null or not detail.is_visible_in_tree(): return ""
    return str(detail.get_meta("history_id", ""))

func return_to_entry(record: String) -> bool:
    if not await click("career-source-return", true): return false
    return check(current_record() == record and root.gui_get_focus_owner() == node("career-path-events"),
        "Source jump did not restore the selected event and keyboard focus")

func source_payment(record: String, transaction: String, file: String) -> bool:
    if not await click("career-source-personal-money", true): return false
    var target := node("career-cash-highlight")
    if not check(target != null and target.is_visible_in_tree() and str(target.get_meta("transaction_id")) == transaction,
        "Expected the selected person's exact transaction"): return false
    if not check(node("career-cashbook-lines").get_child_count() <= 10, "Unbounded personal receipt list"): return false
    if not await capture(file + ".png"): return false
    if file == "old-payment":
        if not await click("career-cash-newer", true) or not await click("career-cash-older", true): return false
    return await return_to_entry(record)

func reload_career() -> bool:
    if not await click("campaign-load-command", true): return false
    var expected := choose("Campaign loaded.", "Кампания загружена.")
    var deadline := Time.get_ticks_msec() + 20000
    while Time.get_ticks_msec() < deadline:
        var status := node("campaign-status") as Label
        var turn := node("paper-curl")
        if status != null and status.text == expected and (turn == null or not turn.visible):
            await process_frame
            return true
        await process_frame
    return check(false, "Career reload did not finish before opening the journal")

func signed_issue() -> void:
    if not await career_open("Elena Sokolova") or not await click("read-duties", true): return
    var selector := node("career-duty-kind") as OptionButton
    selector.select(1)
    selector.item_selected.emit(1)
    await process_frame
    var title := node("career-duty-title") as LineEdit
    var copy := node("career-duty-copy") as TextEdit
    if not check(title != null and copy != null, "Missing duty editor"): return
    var headline := choose("First day on the terrace", "Первый день на трибуне")
    title.text = headline
    title.text_changed.emit(title.text)
    copy.text = choose("Our opening issue.", "Наш первый номер.")
    copy.text_changed.emit()
    if not await click("read-career-path", true) or not await click("read-duties", true): return
    if not check(is_instance_valid(title) and title.text == headline, "Browsing lost the draft"): return
    if not await click("career-duty-print", true) or not await click("campaign-save-command", true): return
    if not await reload_career() or not await click("read-career-path", true): return
    if not await click("career-path-Groups", true): return
    var detail := node("career-path-detail")
    var issue := detail.find_child("career-action-title", true, false) as Label
    if not check(issue != null and issue.text == headline and detail.find_child("career-action-payment", true, false) != null,
        "Missing signed issue or group receipt after reload"): return
    if not check(node("career-source-personal-money") == null, "Group cost was linked to personal cash"): return
    var record := current_record()
    if not check((node("career-path-events") as ItemList).item_count == 1, "Publication counted twice"): return
    if not await capture("issue.png") or not await click("career-read-issue", true): return
    if not check((node("career-issue-title") as Label).text == headline and
        (node("career-issue-signature") as Label).text.contains("Elena Sokolova"), "Wrong issue or byline"): return
    if not await capture("issue-text.png") or not await click("career-issue-cover", true): return
    if not check(node("career-issue-jacket").is_visible_in_tree(), "Missing publication cover"): return
    if not await capture("issue-cover.png") or not await click("career-issue-cover", true): return
    if not await click("career-issue-return", true): return
    if not check(current_record() == record and root.gui_get_focus_owner() == node("career-read-issue"),
        "Issue did not return to its own evidence"): return
    if not await click("career-source-duties", true): return
    if not check((node("career-duty-kind") as OptionButton).selected == 1, "Source did not restore the matching task"): return
    if not await return_to_entry(record): return
    print("GODOT CAREER ISSUE PASS ", choose("EN", "RU"), " signed duty, separate group receipt, return")
    root.close_requested.emit()

func run() -> void:
    var dir := "terrace-career-path-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe career slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing main menu"): return
    await scene_changed
    await process_frame
    if OS.get_cmdline_user_args().has("--issue"):
        await signed_issue()
        return
    if not await career_open("Aida Karimova"): return
    if not await capture("home.png"): return
    if not await click("jump-career-path", true): return
    if not check(not current_record().is_empty(), "No opening entry"): return
    if not await capture("opening.png"): return
    if not await click("career-path-Matches", true): return
    if not check(current_record().is_empty() and node("career-path-waiting") != null, "Empty filter leaked an earlier entry"): return
    if not await capture("no-matches.png"): return
    if not await click("journal-back", true): return
    if not await click("act-Study", true) or not await click("trip-HomeTicket", true): return
    var snapshot: Dictionary = (await read_pointer_save()).get("PersonalCareer", {})
    if not check(snapshot.get("Trips", []).size() == 1, "Missing booked fixture"): return
    var transaction := str(snapshot.Trips[0].TransactionId)
    var fixture := str(snapshot.Trips[0].FixtureId.Value)
    if not await reload_career(): return
    if not await click("read-career-path", true) or not await click("career-path-Matches", true): return
    var booked := current_record()
    if not check(not booked.is_empty() and node("career-source-travel-book") == null, "Booking counted as attendance"): return
    if not await capture("booking.png"): return
    if not await source_payment(booked, transaction, "ticket-payment"): return
    if not await click("career-source-day", true): return
    if not check(node("career-fixture-page").is_visible_in_tree(), "Missing booked fixture"): return
    if not await return_to_entry(booked): return
    if not await click("career-path-Life", true): return
    var rows := node("career-path-events") as ItemList
    if not check(rows.item_count == 2, "Expected course and opening entry"): return
    rows.grab_focus()
    await step(KEY_HOME)
    if node("career-source-personal-money") == null: await step(KEY_DOWN)
    if not await capture("study.png"): return
    if not await source_payment(current_record(), str(snapshot.Activities[0].TransactionId), "study-payment"): return
    if not await click("journal-back", true): return
    var scroll := node("campaign-scroll") as ScrollContainer
    var y := node("journal-binding").global_position.y
    node("career-biography").grab_focus()
    await process_frame
    await process_frame
    if not check(scroll.scroll_vertical > 0 and is_equal_approx(y, node("journal-binding").global_position.y), "Journal tabs lost on scroll"): return
    if not await click("read-personal-profile", true) or not await capture("profile.png"): return
    if not await click("journal-back", true): return
    for week in 12:
        if not await click("campaign-advance-week", true): return
    var season:=await read_pointer_save()
    var holder:Dictionary=season.PersonalCareer
    var visits:Array=season.PassportStamps.filter(func(s):return s.CharacterId==holder.CharacterId.Value)
    var extended:=OS.get_cmdline_user_args().has("--second-page")
    var weeks_played:=12
    if extended:
        # Attendance is simulated. Play far enough to really turn a page.
        while visits.size()<6 and weeks_played<120:
            for week in 6:
                if not await click("campaign-advance-week",true):return
            weeks_played+=6
            season=await read_pointer_save()
            holder=season.PersonalCareer
            visits=season.PassportStamps.filter(func(s):return s.CharacterId==holder.CharacterId.Value)
    var later:Array=visits.filter(func(s):return s.FixtureId!=fixture)
    if not check(visits.size()==later.size()+1 and holder.Trips.size()==1 and holder.Trips[0].get("OutcomeId")!=null,
        "Expected exactly one visit on the ticket"):return
    if not await reload_career(): return
    if not await click("read-career-path", true) or not await click("career-path-Matches", true): return
    rows = node("career-path-events") as ItemList
    var expected:Array=[booked,holder.Trips[0].OutcomeId.Value]
    for v in later: expected.append(v.HistoryId)
    var actual:Array=[]
    for i in rows.item_count:actual.append(rows.get_item_metadata(i))
    print("PATH VISITS ",visits.size()," ticket IDs ",expected.size()," actual rows ",rows.item_count)
    if not check(actual.size()==expected.size() and expected.all(func(id):return actual.count(id)==1),
        "Diary and passport disagree about the booking, its result or group visits"):return
    if not check(later.size()>=(5 if extended else 2),"Missing group visits for the original booking"):return
    if not await click("biography-toggle",true):return
    var ledger:=node("biography-year") as OptionButton
    if not check(ledger!=null and ledger.item_count>=2 and rows.get_item_metadata(0)==booked,
        "Expected ascending biography and a year selector"):return
    if extended:
        if not check(ledger.item_count>=3,"Expected multiple calendar years"):return
        ledger.grab_focus()
        await step(KEY_SPACE)
        await step(KEY_DOWN)
        await step(KEY_ENTER)
        if not check(ledger.selected>0 and rows.item_count>0 and rows.item_count<expected.size(),
            "Year selection did not narrow the history"):return
        var yr:=str(ledger.get_selected_id()).right(2)
        for k in rows.item_count:
            if not check(rows.get_item_text(k).substr(6,2)==yr,"Year filter returned another year"):return
        if not await capture("year.png"):return
    if not await click("biography-toggle",true):return
    rows.grab_focus()
    await step(KEY_HOME)
    if not check(rows.item_count==expected.size() and rows.get_selected_items()[0]==0,"Normal chronology lost"):return
    var latest := current_record()
    if not await capture("group-visit.png") or not await click("career-source-travel-book", true): return
    if not check(root.gui_get_focus_owner() == node("career-passport-stamp-0"), "Group visit did not open the latest stamp"): return
    if not await return_to_entry(latest): return
    rows = node("career-path-events") as ItemList
    for index in later.size(): await step(KEY_DOWN)
    if not check(rows.get_selected_items()[0]==later.size() and current_record()==holder.Trips[0].OutcomeId.Value,
        "Keyboard failed to reach the original outcome"): return
    var played := current_record()
    if not check(played != booked and not played.is_empty(), "Outcome replaced the booking"): return
    if not await capture("outcome.png") or not await click("career-source-travel-book", true): return
    var stamp := root.gui_get_focus_owner()
    if not check(stamp != null and stamp.get_meta("fixture_id", "") == fixture and (node("career-passport-older") as Button).disabled,
        "Jump did not find the matching stamp on the older page"): return
    if not await capture("stamp.png") or not await return_to_entry(played): return
    await step(KEY_DOWN)
    if not check(current_record() == booked, "Booking ID changed on reload"): return
    if not await source_payment(booked, transaction, "old-payment"): return
    if not await click("journal-back", true) or not await click("campaign-career-mode", true): return
    if not check(not node("journal-binding").is_visible_in_tree(), "Personal navigation leaked into group mode"): return
    if not await click("campaign-career-mode", true) or not await click("read-career-path", true): return
    if not check(current_scene.find_children("journal-binding", "", true, false).size() == 1, "Duplicate navigation after mode change"): return
    print("GODOT CAREER PATH PASS ", choose("EN", "RU"), " booking, study, ",weeks_played," weeks, payment, outcome, ",visits.size()," stamps, save/load, mode switch")
    root.close_requested.emit()

# Apply the real presentation dialog before exercising a complete route.
# Keep the same path for normal and enlarged text and check the persisted
# settings separately from the game's own save.
func acceptance_profile()->bool:
    var flags:=OS.get_cmdline_user_args()
    if not flags.has("--access-profile"):return true
    if not await click("presentation-open",true):return false
    var dialog:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    if not check(dialog!=null and dialog.visible,"No presentation settings"):return false
    var scale:=dialog.find_child("presentation-scale",true,false) as OptionButton
    var motion:=dialog.find_child("presentation-reduced-motion",true,false) as CheckButton
    if not check(scale!=null and motion!=null and not motion.button_pressed,"Expected fresh presentation profile"):return false
    var enlarged:=flags.has("--large-ui")
    scale.select(int(enlarged))
    scale.item_selected.emit(int(enlarged))
    for control in [motion,dialog.get_ok_button()]:
        control.grab_focus()
        for frame in 3:await process_frame
        if not check(dialog.gui_get_focus_owner()==control,"Presentation control did not receive focus"):return false
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.keycode=KEY_SPACE
            event.pressed=down
            dialog.push_input(event,true)
            await process_frame
        for frame in 4:await process_frame
    var config:=ConfigFile.new()
    if not check(config.load("user://presentation.cfg")==OK and
        config.get_value("presentation","reduced_motion")==1 and
        config.get_value("presentation","interface_scale")==("larger" if enlarged else "normal") and
        is_equal_approx(root.content_scale_factor,1.25 if enlarged else 1.0),"Scale or motion preference lost"):return false
    print("GODOT PROFILE ",root.size," ",choose("EN","RU")," scale=",125 if enlarged else 100,
        " reduced=1 input=","keys" if flags.has("--keyboard") else "pointer")
    return true

func acceptance_bounds(control:Control)->bool:
    if not OS.get_cmdline_user_args().has("--access-profile"):return true
    if not check(control!=null and control.is_visible_in_tree() and control.size.x>30 and control.size.y>8,
        "No readable content"):return false
    var bounds:=control.get_global_rect()
    var visible:=root.get_visible_rect()
    var parent:=control.get_parent()
    while parent!=null:
        if parent is Control and parent.clip_contents:
            visible=visible.intersection(parent.get_global_rect())
        parent=parent.get_parent()
    if not check(visible.grow(2).encloses(bounds),"Clipped "+str(control.name)+" "+str(bounds)+" inside "+str(visible)):return false
    if not check(is_equal_approx(root.content_scale_factor,1.25 if OS.get_cmdline_user_args().has("--large-ui") else 1.0),
        "Scale changed while playing"):return false
    print("GODOT VISIBLE ",control.name)
    return true
