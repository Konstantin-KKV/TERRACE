extends "matchday_pointer_route.gd"

func field(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func desk() -> bool:
    if not await click("nav-culture", true): return false
    (field("workshop-tabs") as TabContainer).current_tab = 3
    await process_frame
    await process_frame
    return true

func show_readers(name: String, expected: String) -> bool:
    var receipt := field("fanzine-readership") as Label
    if not check(receipt != null and receipt.is_visible_in_tree() and receipt.text.contains(expected),
        "Wrong circulation receipt " + str(receipt.text)): return false
    (field("campaign-scroll") as ScrollContainer).ensure_control_visible(receipt)
    await process_frame
    return await capture(name)

func run() -> void:
    var isolated := "terrace-readers-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "No launcher"): return
    await scene_changed
    await process_frame
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for frame in 4:await process_frame
    if not await click(choose("New campaign", "Новая кампания")): return
    if not await desk(): return
    var handout := field("fanzine-handout") as OptionButton
    if not check(handout.item_count >= 2 and handout.get_item_text(0).contains("10") and handout.get_item_text(1).contains("24"),
        "Missing home or away handout"): return
    var title := field("fanzine-title") as LineEdit
    title.text = choose("First train", "Первая электричка")
    title.text_changed.emit(title.text)
    (field("fanzine-text") as TextEdit).insert_text_at_caret(choose("Who will write the next issue?", "Кто сделает следующий номер?"))
    var byline := field("fanzine-byline") as OptionButton
    byline.select(1)
    byline.item_selected.emit(1)
    var next_reader := byline.get_item_text(2)
    if not await click("fanzine-print",true): return
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true): return
    if not await click(choose("To next fixture", "К матчу")) or not await desk(): return
    if not await show_readers("01-reader.png",next_reader): return
    if not await click("fanzine-write",true) or not await click("fanzine-match-report",true): return
    var body := (field("fanzine-text") as TextEdit).text
    if not check(body.contains(choose("White Borough","Белая слобода")) and body.contains(choose("North Stand Collective","Северная трибуна")) and body.contains("2") and find_button("fanzine-match-report",true).disabled,
        "Actual paid match missing from the editable copy"): return
    byline = field("fanzine-byline") as OptionButton
    byline.select(2)
    byline.item_selected.emit(2)
    var scroll:=field("campaign-scroll") as ScrollContainer
    scroll.scroll_vertical=0
    for frame in 6:await process_frame
    var pay:=field("fanzine-print")
    var estimate:=field("press-estimate") as Label
    if not await capture("02-report.png"):return
    if not check(scroll.get_global_rect().encloses(pay.get_global_rect()) and not pay.disabled and
        estimate.text.contains(choose("1.50 CU","1,50 ед.")),"Missing quote or print below fold "+str(pay.get_global_rect())+" in "+str(scroll.get_global_rect())):return
    if not await click("fanzine-print",true):return
    if not await click("nav-matchday",true) or not await click(choose("24 Jul", "24 июля"),false,true): return
    if not await click(choose("Bookings, partners and designs for any fixture  →", "Бронь, партнёры и эскизы по матчам  →")): return
    if not await click("matchday-book-in-details-away-rail",true) or not await click(choose("To next fixture", "К матчу")): return
    var saved := await read_pointer_save()
    var issues: Array = saved.get("FanzineIssues",[])
    var receipts: Array = saved.get("History",[]).filter(func(e): return e.Type == "FanzineDistributed")
    if not check(issues.size() == 2 and receipts.size() == 2 and issues[0].Handout != issues[1].Handout and
        receipts[1].RelatedEntityIds.has(issues[0].HistoryId.Value) and receipts[1].RestrictedTo == [saved.SelectedOrganizationId],
        "Lost earlier editor, handout or privacy"): return
    if not await click(choose("Load","Загрузить")) or not await desk(): return
    if not await show_readers("03-reply.png",choose("Trust","Доверие")): return
    if not await click("fanzine-edition-archive",true): return
    if not check(text_visible(choose("Trust", "Доверие")), "Museum edition lost its circulation"): return
    var signer := field("museum-edition-signer-caption") as Label
    if not check(signer.is_visible_in_tree() and signer.size.y < 48, "Author filter wraps into a vertical stack"): return
    var archive := field("museum-edition-list") as ItemList
    if not check(archive.item_count == 1 and archive.size.y <= 95, "One signed issue should not leave a full page of empty rows"): return
    (field("campaign-scroll") as ScrollContainer).ensure_control_visible(field("museum-edition-run"))
    await process_frame
    if not await capture("04-archive.png"): return
    print("GODOT READERS PASS ",choose("EN", "RU")," two appointments, signed reply, actual readers, private history, archive after reload")
    root.close_requested.emit()
