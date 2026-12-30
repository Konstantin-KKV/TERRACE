extends "matchday_pointer_route.gd"

func article() -> Dictionary:
    var snapshot := await read_pointer_save()
    var reports: Array = snapshot.get("PersonalCareer",{}).get("Press",{}).get("Reports",[])
    if not check(reports.size() == 1, "The original dispatch is missing or duplicated."): return {}
    return reports[0]

func write_note(copy: String) -> bool:
    var input := current_scene.find_child("press-comment",true,false) as LineEdit
    if not check(input != null and input.is_visible_in_tree() and input.editable,"Missing copy editor."): return false
    input.grab_focus()
    for index in copy.length():
        var key := InputEventKey.new()
        key.unicode = copy.unicode_at(index)
        key.pressed = true
        root.push_input(key)
        key = key.duplicate()
        key.pressed = false
        root.push_input(key)
    await process_frame
    return check(input.text == copy,"The field failed to accept a signed line.")

func ink_before() -> bool:
    return true

func ink_after(_article: Dictionary) -> bool:
    return true

func prepare_home_display() -> bool:
    return true

func continue_after_issue(_report: Dictionary) -> bool:
    return true

func continue_after_letter(_report: Dictionary) -> bool:
    return true

func run() -> void:
    var isolated := "terrace-culture-press-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Private profile missing."): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Start scene unavailable."): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")): return
    if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true): return
    if not await prepare_home_display():return
    if not await click(choose("Personal career","Личная карьера")): return
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(choose("Aida Karimova","Аида Каримова")):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as Aida Karimova","Начать за: Аида Каримова")): return
    if not await click("read-reporting",true): return
    if not await capture("01-opening.png") or not await click("press-next",true): return
    if not await click("trip-HomeTicket",true): return
    if not await click(choose("To next fixture","К матчу")): return
    if not await ink_before(): return
    if not await click("read-reporting",true): return
    if not await click("press-desk-FinalScore",true) or not await click("press-desk-InTheEnd",true): return
    var original := choose("I remembered the singing after the whistle.","Мне запомнилось пение после свистка.")
    if not await write_note(original) or not await capture("02-pitch.png"): return
    if not await click("press-draft",true): return
    var stored := await article()
    if not await ink_after(stored): return
    if not check(stored.get("Copy") == original and stored.get("Published") == null,"Draft was published prematurely."): return
    if not await click(choose("Load","Загрузить")) or not await click("read-reporting",true): return
    if not await capture("03-draft.png") or not await click("press-publish",true): return
    var printed := await article()
    if not check(printed.get("Published") != null and printed.get("Post") == null and stored.DraftId == printed.DraftId,
        "An issue lacked its original or went to the board automatically."): return
    if not await continue_after_issue(printed): return
    if not await click("press-share",true): return
    if not await click(choose("+1 day","+1 день")): return
    if not find_button("press-update",true) and not await click("read-reporting",true): return
    var clarification := choose("The singing began before the whistle.","Пение началось до свистка.")
    if not await write_note(clarification) or not await click("press-update",true): return
    if not await click("press-subscribe-FinalScore",true): return
    var after := await article()
    if not check(after.Post.Reply != null and after.Copy == original and after.Correction.Copy == clarification,
        "The discussed original or witness was lost."): return
    if not await click(choose("Load","Загрузить")) or not await click("read-reporting",true): return
    if not await continue_after_letter(after): return
    if not await capture("04-portfolio.png"): return
    var saved := await read_pointer_save()
    if not check(not saved.PersonalCareer.Press.FollowFinalScore and saved.PersonalCareer.Press.Reports[0] == after,
        "Subscriptions or the published report changed."): return
    var fees: Array = saved.Transactions.filter(func(t): return t.Category=="Personal: Match report")
    if not check(fees.size() == 1 and fees[0].Amount == 7,"Wrong reporting fee."): return
    if not await click("press-fee",true) or not await capture("05-receipt.png"): return
    if not await click("read-annual",true) or not await capture("05-recap.png"): return
    var recap := find_button("honours-clipping",true)
    if not check(recap != null and str(recap.get_meta("source")) == after.Post.Reply.Id.Value,"Wrong annual highlight."): return
    if not await click_button(recap) or not check(text_visible(original),"Missing original in the annual summary."): return
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-records",true): return
    if not await click("read-newspaper",true): return
    if not check(text_visible(original) and text_visible(clarification),"Public edition has lost the correction or original."): return
    if not await capture("06-paper.png"): return
    if not await click("paper-source-",true,true): return
    if not await capture("07-archive.png"): return
    print("GODOT PHASE8 PRESS PASS ",choose("EN","RU"), " ",DisplayServer.window_get_size(),
        " fee=",fees[0].Amount," reporter=",after.Byline," witness=",after.Post.Reply.Byline," source=",after.Result.Value)
    root.close_requested.emit()
