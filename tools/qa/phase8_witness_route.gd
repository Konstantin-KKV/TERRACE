extends "phase8_reader_route.gd"

func prepare_home_display()->bool:
    if not await click(choose("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам"),false,true):return false
    var partner:=board_node("matchday-display-partner-picker") as OptionButton
    partner.select(0)
    partner.item_selected.emit(0)
    var picker:=board_node("matchday-layout-picker") as OptionButton
    for i in picker.item_count:
        if str(picker.get_item_metadata(i))=="card-stripes":
            picker.select(i)
            picker.item_selected.emit(i)
            break
    await process_frame
    return await click("matchday-choreography-commit",true)

func continue_after_issue(report:Dictionary)->bool:
    var attach:=not OS.get_cmdline_user_args().has("--leave-open")
    if not await click("press-share",true) or not await click(choose("+1 day","+1 день")):return false
    if not find_button("press-update",true) and not await click("read-reporting",true):return false
    if not check(board_node("press-question")!=null and board_node("press-question-window")!=null,"Missing crew question"):return false
    var draft:=await read_pointer_save()
    var question:Dictionary=draft.PersonalCareer.Press.Reports[0].Post.Reply.Question
    var actual:Dictionary=draft.Choreographies[0].Outcome
    if not check(draft.FormatVersion==109 and question.Source.Participants==2 and question.Source.Needed==4 and
        question.Source.Source.Value==actual.HistoryId and not question.Source.Completed,"Not the recorded two-person display"):return false
    if not await capture("04-question.png"):return false
    if attach:
        var note:=choose("Two of us raised the cards. The full pattern needed four.","Карточки подняли двое. Для полного рисунка требовались четверо.")
        if not await write_note(note) or not await click("press-update",true):return false
    if not await click(choose("+7 days","+7 дней")):return false
    var stored:=await read_pointer_save()
    var article_data:Dictionary=stored.PersonalCareer.Press.Reports[0]
    if not check(article_data.Copy==report.Copy and (article_data.Correction!=null)==attach and
        stored.Choreographies==draft.Choreographies and article_data.Post.Reply.Question==question,"Review changed initial work"):return false
    if not await reload_desk():return false
    if not check((board_node("press-question-proof")!=null)==attach and board_node("press-update")==null and
        (attach or text_visible(choose("taking a break","пока не пишет"))),"Unexpected outcome after deadline"):return false
    if not await capture("05-window.png"):return false
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-records",true):return false
    if not await click("read-newspaper",true) or not await click("news-directory",true) or not await click("profile-Reader",true):return false
    var id:=str(actual.HistoryId).replace("-","")
    var key:="profile-question-"+id
    if not check(board_node(key)!=null and (board_node(key+"-proof")!=null)==attach,"Wrong witness page"):return false
    if not await capture("06-account.png") or not await click(key+"-source",true):return false
    if not check(str(board_node("archive-open-document").get_meta("history_id","")).replace("-","")==id,"Wrong display record"):return false
    if not await capture("07-display.png"):return false
    print("GODOT CREW QUESTION PASS ",root.size," ",choose("EN","RU")," correction=",attach," actual=2 needed=4 reload=1 proof=1")
    root.close_requested.emit()
    return false
