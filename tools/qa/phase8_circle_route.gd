extends "phase8_reader_route.gd"

func visit(name_of_group:String)->bool:
    var picker:=board_node("campaign-group") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i)==name_of_group:
            picker.select(i)
            picker.item_selected.emit(i)
            for t in 9:await process_frame
            return true
    return check(false,"Group unavailable "+name_of_group)

func reopen_paper()->bool:
    return await click("nav-records",true) and await click("read-newspaper",true)

func continue_after_issue(report:Dictionary)->bool:
    if not check(board_node("press-circle")!=null and board_node("press-share")!=null,"Missing choice of audience"):return false
    if not await capture("04-audience.png") or not await click("press-circle",true):return false
    if not check(board_node("press-share")==null and board_node("print-order")==null and
        board_node("press-restricted")!=null,"Public or sale control on private issue"):return false
    var revision:=choose("The singing began before the whistle.","Пение началось до свистка.")
    if not await write_note(revision) or not await click("press-update",true):return false
    var saved:=await read_pointer_save()
    var issue:Dictionary=saved.PersonalCareer.Press.Reports[0]
    if not check(saved.FormatVersion==108 and issue.Post==null and issue.Circle!=null and issue.Correction.Copy==revision and
        saved.History.any(func(h):return h.Id==issue.Circle.Id.Value and h.RestrictedTo==[]),"Scope, record or correction missing"):return false
    if not await reload_desk() or not await click(choose("Organization mode","Режим группы")) or not await reopen_paper():return false
    if not check(not text_visible(report.Copy) and not text_visible(revision),"Copy leaked to the public paper"):return false
    if not await click("news-directory",true) or not check(board_node("profile-Author")==null and board_node("profile-Newspaper")==null,"Private byline in public index"):return false
    if not await click("directory-return",true) or not await click("news-circle",true):return false
    if not check(text_visible(report.Copy) and text_visible(revision) and board_node("circle-source")!=null,"Group cannot read its own copy"):return false
    if not await capture("05-restricted.png") or not await click("circle-file",true):return false
    if not check(board_node("circle-text")==null and board_node("circle-correction")==null,"Filing did not hide the text"):return false
    var hidden:=await read_pointer_save()
    if not check(hidden.PersonalCareer.Press.Reports[0].Circle.Filed and saved.Transactions==hidden.Transactions,"Hidden state or fee changed"):return false
    if not await click(choose("Load","Загрузить")):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        var status:=board_node("campaign-status") as Label
        if status!=null and status.text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(Time.get_ticks_msec()<until,"Hidden copy could not reload") or not await reopen_paper():return false
    if not await click("news-circle",true) or not check(board_node("circle-text")==null,"Filing lost after load"):return false
    if not await capture("06-filed.png") or not await click("circle-file",true):return false
    if not check(text_visible(report.Copy),"No original after restoring"):return false
    if not await visit("Railway Terrace Group"):return false
    if not check(not text_visible(report.Copy) and not text_visible(revision),"Group switch left stale private text"):return false
    if not await reopen_paper():return false
    if not check(find_button("news-circle",true)==null and not text_visible(report.Copy),"Another group reached the copy"):return false
    if not await capture("07-other.png") or not await visit("North Stand Collective") or not await reopen_paper():return false
    if not await click("news-circle",true) or not await click("circle-source",true):return false
    if not check(str(board_node("archive-open-document").get_meta("history_id","")).replace("-","")==str(report.Result.Value).replace("-",""),
        "Incorrect result for private copy"):return false
    if not await capture("08-record.png"):return false
    if not await reopen_paper() or not await click("news-circle",true) or not await click("circle-attendance",true):return false
    if not check(str(board_node("archive-open-document").get_meta("history_id","")).replace("-","")==str(issue.Circle.Attendance.Value).replace("-",""),
        "Incorrect attendance for private copy"):return false
    if not await capture("09-stamp.png"):return false
    print("GODOT GROUP CIRCULATION PASS ",root.size," ",choose("EN","RU")," correction=1 reload=2 filed=1 other=0 board=0 attendance=1")
    root.close_requested.emit()
    return false
