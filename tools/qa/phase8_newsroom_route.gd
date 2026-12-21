extends "phase8_press_route.gd"

func page_item(id:String) -> Control:
    return current_scene.find_child(id,true,false) as Control

func prepare_home_display() -> bool:
    if not await click("nav-records",true) or not await click("read-newspaper",true):return false
    if not await click("wire-start",true):return false
    for i in 8:await process_frame
    var mast := page_item("wire-staff")
    if not check(mast != null and mast.size.x > 320 and mast.size.y < 90,"Unusable contribution link"):return false
    if not await click("wire-staff",true):return false
    var started := await read_pointer_save()
    if not check(started.FormatVersion == 180 and started.Wire.Staffed == started.CurrentDate and
        started.Wire.Issues == [],"Staff contract did not begin today"):return false
    return await click("nav-matchday",true)

func key_press(code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode=code
        event.pressed=down
        root.push_input(event)
        await process_frame

func open_independent() -> bool:
    if not await click("nav-records",true) or not await click("read-newspaper",true):return false
    var scope := page_item("wire-scope") as OptionButton
    if not check(scope != null and scope.item_count == 5,"Missing papers"):return false
    scope.grab_focus()
    for i in 3: await process_frame
    await key_press(KEY_SPACE)
    var menu := scope.get_popup()
    for i in 6:
        if menu.get_focused_item()==4:break
        await key_press(KEY_DOWN)
    if not check(menu.visible and menu.get_focused_item()==4,"Cannot select supporter paper"):return false
    await key_press(KEY_ENTER)
    for i in 5: await process_frame
    return check(scope.selected==4,"Wrong paper")

func proof(report:Dictionary, tag:String) -> bool:
    for i in 9:await process_frame
    var letter := page_item("wire-letter") as Label
    var corrected := page_item("wire-clarification") as Label
    var signature := page_item("wire-byline") as Label
    var credits := page_item("wire-credits") as Label
    if not check(letter != null and corrected != null and credits != null and signature != null and
        report.Byline in signature.text and letter.text == report.Copy and corrected.text == report.Correction.Copy and
        credits.text.length()>55 and credits.tooltip_text.split("\n").size()==3,
        "Original, byline, correction or staff missing " + tag):return false
    var heading := page_item("wire-heading") as Label
    var digest := page_item("wire-digest")
    var discussion := find_button("wire-discussion-",true,true)
    var duplicate := page_item("press-clarification")
    var scope := page_item("wire-scope")
    var rack := page_item("news-cuttings")
    print("GODOT NEWS RAIL ",rack," child=",rack!=null and rack.is_ancestor_of(digest),
        " line=",heading.get_line_count()," heading=",heading.get_global_rect()," picker=",digest.get_global_rect(),
        " scope=",scope.get_global_rect()," logical=",root.get_visible_rect().size," display=",root.size)
    if not await capture_folio(tag+".png",scope):return false
    if not check(rack != null and rack.is_ancestor_of(digest) and heading.get_line_count() == 1
        and digest.size.y <= 60 and digest.size.x >= 320
        and heading.get_global_rect().end.y <= digest.get_global_rect().position.y
        and scope.get_global_rect().end.x < digest.global_position.x and digest.get_global_rect().end.x <= root.get_visible_rect().end.x,
        "Collapsed digest heading, clipped picker or oversized subscription strip"):return false
    if not check(discussion != null and discussion.visible and duplicate != null and not duplicate.is_visible_in_tree(),
        "Original repeated under its own reprint"):return false
    if not check(discussion.size.y<=80 and discussion.size.x>=320 and discussion.global_position.y -
        credits.global_position.y < 168,"Discussion stretched or pushed past a blank sheet "+str(discussion.get_global_rect())):return false
    if not await click_button(discussion) or not check(duplicate.is_visible_in_tree() and text_visible(report.Post.Reply.Byline),
        "Could not read the conversation behind this reprint"):return false
    return await click_button(discussion)

func continue_after_letter(report:Dictionary) -> bool:
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-overview",true):return false
    var saved := await read_pointer_save()
    for i in 4:
        if saved.CurrentDate >= "2026-08-01":break
        if not await click("campaign-advance-week",true):return false
        saved = await read_pointer_save()
    if not check(saved.Wire.Issues.size()==5 and saved.Transactions.filter(func(t):return t.Category=="Personal: Match report").size()==1,
        "Duplicate fee or missing first edition"):return false
    var bylines: Array = saved.Wire.Issues.filter(func(i):return i.Credits.get("Letter")!=null)
    if not check(bylines.size()==1 and bylines[0].Scope==4 and bylines[0].Source==report.Result and
        bylines[0].Credits.Letter.Post==report.Post.Id and bylines[0].Credits.Letter.Correction==report.Correction.Id,
        "Unsupported attribution"):return false
    if not await open_independent() or not await proof(report,"04-signed"):return false
    if not await click(choose("Load","Загрузить")):return false
    if not await open_independent() or not await proof(report,"05-reloaded"):return false
    var unchanged := await read_pointer_save()
    if not check(unchanged == saved,"Reading the byline changed the save"):return false
    if not await click("wire-source",true):return false
    var source := page_item("archive-open-document")
    if not check(source != null and source.get_meta("history_id","")==str(report.Result.Value).replace("-",""),
        "Incorrect match record"):return false
    if not await capture_folio("06-score.png",source):return false
    print("GODOT NEWSROOM PASS ",choose("EN","RU")," ",root.size," author=",report.Byline,
        " correction=1 issues=5 fees=1 source=",report.Result.Value)
    root.close_requested.emit()
    return false
