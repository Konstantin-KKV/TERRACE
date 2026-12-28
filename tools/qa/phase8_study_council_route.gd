extends "career_path_route.gd"

# New isolated user directory. All campaign and practice worlds come from the native start menu.
var campaign_hash := ""

func wait_for(name: String) -> bool:
    var stop := Time.get_ticks_msec() + 18000
    while Time.get_ticks_msec() < stop:
        if current_scene != null and node(name) != null and node(name).is_visible_in_tree():
            for i in 4: await process_frame
            return true
        await process_frame
    return check(false, "Missing visible node " + name)

func progress(number: int, complete := false) -> bool:
    var stop := Time.get_ticks_msec() + 4500
    var guide := node("study-hint") as Label
    if not check(guide != null, "Missing practice bar"): return false
    while Time.get_ticks_msec() < stop:
        if guide.get_meta("step",-1) == number and guide.get_meta("complete",false) == complete:
            for i in 5: await process_frame
            print("OBSERVED ", guide.text)
            return true
        await process_frame
    await capture("failure.png")
    return check(false,"Expected step %d, saw %s" % [number,guide.text])

func practice(module: String, resume: bool, number: int) -> bool:
    if not await wait_for("study-open") or not await click("study-open",true): return false
    var start := ("study-resume-" if resume else "study-start-") + module
    if not await click(start,true) or not await wait_for("study-hint"): return false
    return await progress(number)

func leave() -> bool:
    if not await click("study-return",true) or not await wait_for("study-open"): return false
    return check(FileAccess.get_sha256(save_path) == campaign_hash,"Practice touched the main campaign")

func read_practice(module: String, number: int, complete: bool) -> Dictionary:
    var folder := "user://practice-v1/" + module + "/"
    var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(folder + "bookmark.json"))
    if not check(saved.Step == number and saved.Complete == complete,"Practice progress not stored"): return {}
    var path := folder + ("a.json" if saved.Bank == 0 else "b.json")
    var bytes := FileAccess.get_file_as_bytes(path)
    return JSON.parse_string(bytes.decompress_dynamic(16777216,FileAccess.COMPRESSION_GZIP).get_string_from_utf8())

func option(id: String, index: int) -> bool:
    var picker := node(id) as OptionButton
    if not check(picker != null and picker.is_visible_in_tree() and index < picker.item_count, "Missing option " + id): return false
    if picker.selected == index: return true
    picker.grab_focus()
    await step(KEY_SPACE)
    var popup := picker.get_popup()
    if not check(popup.visible,"Cannot open " + id): return false
    for i in picker.item_count:
        if popup.get_focused_item() == index: break
        await step(KEY_DOWN if popup.get_focused_item() < index else KEY_UP)
    if not check(popup.get_focused_item() == index, "Wrong popup item for " + id): return false
    await step(KEY_ENTER)
    for frame in 4: await process_frame
    # Changing a career contract rebuilds its chooser during the signal.
    var active:=node(id) as OptionButton
    return check(active!=null and active.selected==index,"Failed choosing "+id)

func advance_week() -> bool:
    if not await click("campaign-advance-week", true): return false
    for i in 5: await process_frame
    return true

func council() -> bool:
    if not await practice("council",false,0): return false
    if not await click("read-duties",true) or not await progress(1): return false
    if not await capture_folio("01-motion.png", node("career-duty-kind")): return false
    if not await click("career-duty-club-funded-materials",true) or not await progress(2): return false
    if not await leave(): return false
    var open := read_practice("council",2,false)
    if not check(open.RandomSeed == 99 and open.PolicyDisputes.size() == 1
        and open.PersonalCareer.Duties.size() == 1,"Missing real proposal"): return false
    if not await practice("council",true,2) or not await advance_week() or not await progress(3): return false
    if not await click("read-duties",true) or not await option("career-duty-kind",4): return false
    var rounds := 3 if OS.get_cmdline_user_args().has("--lapse") else 1 if OS.get_cmdline_user_args().has("--straight") else 2
    for i in rounds:
        if i > 0:
            if not await advance_week(): return false
            if not find_button("career-duty-vote-Against",true) and not await click("read-duties",true): return false
            if not await option("career-duty-kind",4): return false
        var position := "Against" if i == rounds-1 and rounds < 3 else "For"
        if not await click("career-duty-vote-"+position,true) or not await progress(5 if i == rounds-1 else 4): return false
        if i == 0 and not await capture_folio("02-ballot.png",node("career-ballot-receipt")): return false
    if not await click("campaign-career-mode",true) or not await click("nav-group",true): return false
    if not await click("read-minutes",true) or not await progress(6): return false
    if not await capture_folio("03-minutes.png",node("council-page")): return false
    if not await click("minutes-record-",true,true) or not await progress(7): return false
    var archived: String = node("archive-open-document").get_meta("history_id","")
    var label := (node("archive-paper-title") as Label).text
    if rounds == 3 and not check(label.to_lower() == choose("Motion lapsed","Вопрос снят").to_lower(),
        "Lapsed decision heading was not localized: " + label): return false
    if not await capture_folio("04-decision.png",node("archive-desk")): return false
    if not await click("read-receipts",true) or not await progress(7,true): return false
    if not await leave(): return false
    var done := read_practice("council",7,true)
    var votes: Array = done.PersonalCareer.Duties.filter(func(d): return d.get("Ballot") != null)
    var decision: Array = done.History.filter(func(h): return h.Id.replace("-","") == archived)
    if not check(votes.size() == rounds and (rounds == 1 or (votes[0].Ballot.For == 1 and votes[0].Ballot.Against == 1))
        and votes.back().Ballot.Against == (1 if rounds == 3 else 2)
        and done.PolicyDisputes[0].SettledHistoryId.replace("-","") == archived and decision.size() == 1
        and decision[0].Type == ("PolicyLapsed" if rounds == 3 else "PolicySettled")
        and done.PolicyDisputes[0].Id == open.PolicyDisputes[0].Id,"Decision was not the actual resumed ballot"): return false
    print("COUNCIL PASSED ",rounds," rounds ",decision[0].Type)
    return true

func finance() -> bool:
    if not await practice("finance",false,0) or not await click("nav-records",true) or not await progress(1): return false
    var cash := node("cashbook-spendable") as Label
    var forecast := node("cashbook-estimated-balance") as Label
    var original := forecast.text
    if not await option("cashbook-quote-trip",0) or not await progress(2):return false
    if not check(cash.text == "1000" and forecast.text != original,"Estimate debited the group or never changed"): return false
    if not await capture_folio("05-estimate.png",node("cashbook-opening")): return false
    if not await click("nav-overview",true) or not await click("hq-rent-room",true) or not await progress(3): return false
    if not await leave(): return false
    var paid := read_practice("finance",3,false)
    if not check(paid.RandomSeed == 99 and paid.HeadquartersCharges.size() == 2, "Wrong number of rent postings"): return false
    var deposit: Dictionary = paid.HeadquartersCharges.filter(func(c): return c.Amount == 120)[0]
    var rent: Dictionary = paid.HeadquartersCharges.filter(func(c): return c.Amount == 15)[0]
    if not await practice("finance",true,3) or not await click("nav-records",true) or not await click("read-receipts",true): return false
    var search := node("cashbook-search") as LineEdit
    search.grab_focus()
    for key in [KEY_1,KEY_2,KEY_0]:
        var event := InputEventKey.new()
        event.pressed = true
        event.keycode = key
        event.unicode = key
        root.push_input(event)
        await process_frame
    if not await progress(4): return false
    if not check(node("cashbook-receipt").get_meta("transaction_id") == deposit.TransactionId.replace("-",""),"Deposit search selected the wrong payment"): return false
    if not await click("ledger-open-record",true) or not await progress(5): return false
    if not await capture_folio("06-lease.png",node("archive-desk")): return false
    if not await click("archive-payment-"+rent.TransactionId.replace("-",""),true) or not await progress(5,true): return false
    if not await capture_folio("07-rent.png",node("cashbook-receipt")): return false
    if not await leave(): return false
    var done := read_practice("finance",5,true)
    if not check(done.Transactions == paid.Transactions and done.HeadquartersCharges == paid.HeadquartersCharges
        and done.Organizations.filter(func(o): return o.Id == done.SelectedOrganizationId)[0].Cash == 865
        and deposit.HistoryId == rent.HistoryId,"Reopening the lease charged it again"): return false
    return true

func close_without_save() -> bool:
    if not await click("campaign-main-menu",true):return false
    var dialog := current_scene.find_child("leave-campaign",true,false) as ConfirmationDialog
    dialog.get_ok_button().grab_focus()
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        if is_instance_valid(dialog): dialog.push_input(event,true)
        await process_frame
    return await wait_for("study-open")

func run() -> void:
    var dir := "terrace-study-council-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),"Not a fresh profile"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing menu"):return
    await scene_changed
    if not await wait_for("start-new") or not await click("start-new",true):return
    if not await click("campaign-save-command",true) or not check(FileAccess.file_exists(save_path),"Missing normal slot"):return
    campaign_hash = FileAccess.get_sha256(save_path)
    if not await close_without_save():return
    if not await council():return
    if not await finance(): return
    if OS.get_cmdline_user_args().has("--abandon"):
        var completed := read_practice("finance",5,true)
        if not await practice("finance",false,0) or not await close_without_save(): return
        if not check(completed == read_practice("finance",5,true) and not read_practice("council",7,true).is_empty(),
            "Abandoned replay replaced a saved lesson"): return
        print("ABANDONED REPLAY PRESERVED BOTH BOOKMARKS")
    if not await click("start-continue",true) or not await wait_for("nav-overview"):return
    if not check(node("study-hint") == null and FileAccess.get_sha256(save_path) == campaign_hash,"Normal slot changed or lesson leaked"): return
    for suffix in [".week-a",".week-b"]:
        if not check(not FileAccess.file_exists(save_path+suffix),"Practice leaked into an automatic campaign copy"):return
    print("GODOT PHASE8 STUDY PASS ",choose("EN","RU"), " ", root.size)
    root.close_requested.emit()
