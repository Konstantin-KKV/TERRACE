extends "phase8_press_route.gd"

func board_node(id:String)->Control:
    return current_scene.find_child(id,true,false) as Control

func reload_desk()->bool:
    if not await click(choose("Load","Загрузить")):return false
    var deadline:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<deadline:
        var status:=board_node("campaign-status") as Label
        if status!=null and status.text==choose("Campaign loaded.","Кампания загружена."):
            return await click("read-reporting",true)
        await process_frame
    return check(false,"The stored campaign did not load.")

func continue_after_letter(report:Dictionary)->bool:
    var meet:=OS.get_cmdline_user_args().has("--meet")
    if not check(board_node("board-meet")!=null and board_node("board-write")!=null,"Missing witness or public choice"):return false
    if not await capture("04-letter.png") or not await click("board-mute",true):return false
    var quiet:=await read_pointer_save()
    if not check(quiet.FormatVersion==104 and quiet.PersonalCareer.MutedReaders==[report.Post.Reply.Reader] and
        board_node("press-reader")==null and board_node("board-meet")==null,"Mute failed"):return false
    if not await reload_desk():return false
    if not check(board_node("board-quiet")!=null,"Lost local preference"):return false
    if not await capture("05-quiet.png") or not await click("board-mute",true):return false
    var sentence:=choose("Thanks for checking the timing with me.","Спасибо за уточнение времени.")
    if not meet:
        var input:=board_node("board-copy") as LineEdit
        input.grab_focus()
        for code in sentence.length():
            var key:=InputEventKey.new()
            key.unicode=sentence.unicode_at(code)
            key.pressed=true
            root.push_input(key)
            key=key.duplicate()
            key.pressed=false
            root.push_input(key)
        await process_frame
        if not check(input.text==sentence,"Reply text lost"):return false
    if not await click("board-meet" if meet else "board-write",true):return false
    var answered:=await read_pointer_save()
    if not check(answered.PersonalCareer.get("Responses",[]).size()==1,"Response not saved"):return false
    var choice:Dictionary=answered.PersonalCareer.Responses[0]
    if not check(choice.Letter==report.Post.Reply.Id and choice.Correction==report.Correction.Id and
        (choice.Meeting!=null)==meet and (choice.Copy==null if meet else choice.Copy==sentence) and
        answered.Transactions==quiet.Transactions and board_node("board-meet")==null and
        answered.History.any(func(h):return h.Id==choice.Record.Value and h.RestrictedTo==[]),"Evidence, privacy or fee failure"):return false
    if not await reload_desk():return false
    if not await click("board-receipt",true):return false
    if not check(board_node("career-path-detail").get_meta("history_id","")==choice.Record.Value and
        board_node("board-memory")!=null,"Wrong response after reload"):return false
    if not await capture("06-memory.png"):return false
    if meet:
        if not await click("board-appointment",true):return false
        if not check(board_node("career-path-detail").get_meta("history_id","")==choice.Meeting.Value,"Wrong witness meeting"):return false
    else:
        if not await click("board-source",true):return false
        if not check(text_visible(sentence),"Wrong original article"):return false
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-records",true):return false
    if not await click("read-newspaper",true):return false
    if not check(text_visible(report.Copy) and text_visible(report.Correction.Copy) and board_node("press-reader")!=null
        and (board_node("board-answer")!=null)==(not meet) and board_node("board-memory")==null and
        (meet or text_visible(sentence)),"Missing reply or leaked meeting"):return false
    if not await capture("07-edition.png"):return false
    print("GODOT BOARD READER PASS ",root.size," ",choose("EN","RU")," meeting=",meet," mute=1 reply=1 reload=2 fee=0")
    root.close_requested.emit()
    return false
