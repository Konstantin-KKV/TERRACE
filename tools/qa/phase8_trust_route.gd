extends "phase8_witness_route.gd"

func prepare_home_display() -> bool:
    if not await super.prepare_home_display():return false
    for target in ["nav-records","read-newspaper","wire-start","wire-staff","nav-matchday"]:
        if not await click(target,true):return false
    return true

func trust_key(code:Key) -> void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=code
        event.pressed=down
        root.push_input(event)
        await process_frame

func inspect_paper(clarify:bool,source:String,pattern:bool,label:String) -> bool:
    if not await click("nav-records",true) or not await click("read-newspaper",true):return false
    var scope:=board_node("wire-scope") as OptionButton
    if not check(scope!=null and (scope.selected==4)==clarify, "Question had no impact on the reading order"):return false
    if scope.selected!=4:
        scope.grab_focus()
        for i in 3:await process_frame
        await trust_key(KEY_SPACE)
        for i in 6:
            if scope.get_popup().get_focused_item()==4:break
            await trust_key(KEY_DOWN)
        await trust_key(KEY_ENTER)
    for i in 9:await process_frame
    var proof:=board_node("wire-proof")
    var points:=board_node("wire-trust")
    var warning:=board_node("wire-dispute") as Label
    print("READERS scope=",scope.selected," pattern=",pattern," warning=",warning.text if warning else "-",
        " shift=",points.get_meta("points",0) if points else 0," cited=",proof.get_meta("citation","") if proof else "-")
    if not check(scope.selected==4 and proof!=null and points!=null and warning!=null and
        (board_node("wire-unknown")!=null)==pattern and proof.get_meta("citation","")==source and
        points.get_meta("points",0)==(3 if clarify else -8) and (board_node("wire-clarification")!=null)==clarify and
        (choose("Clarification","Уточнение") in warning.text)==clarify,"Wrong local evidence, correction or score"):return false
    return await capture_folio(label+".png",board_node("wire-byline"))

func continue_after_issue(report:Dictionary) -> bool:
    var clarify:=not OS.get_cmdline_user_args().has("--leave-open")
    if not await click("press-share",true) or not await click(choose("+1 day","+1 день")):return false
    if not find_button("press-update",true) and not await click("read-reporting",true):return false
    if not check(board_node("press-question")!=null,"Missing witness"):return false
    var state:=await read_pointer_save()
    var question:Dictionary=state.PersonalCareer.Press.Reports[0].Post.Reply.Question
    var source:=str(question.Source.Source.Value).replace("-","")
    if not check(question.Source.Participants==2 and question.Source.Needed==4 and not question.Source.Completed,
        "Expected two of four holders"):return false
    if not await capture("04-question.png"):return false
    if clarify:
        if not await write_note(choose("Two in our row raised the cards. The design required four.",
            "Карточки подняли двое. Для рисунка требовались четверо.")) or not await click("press-update",true):return false
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-overview",true):return false
    for i in 3:
        if not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    if not check(after.CurrentDate=="2026-08-01" and after.Wire.Issues.size()==5 and
        after.PersonalCareer.Press.Reports[0].Result==report.Result,"Wrong month, publication or result"):return false
    if not await inspect_paper(clarify,source,question.Focus==0,"05-check"):return false
    if not await click(choose("Load","Загрузить")) or not await inspect_paper(clarify,source,question.Focus==0,"06-reload"):return false
    if not await click("wire-proof",true):return false
    var proof:=board_node("archive-open-document")
    if not check(proof!=null and proof.get_meta("history_id","")==source,"Wrong performance"):return false
    if not await capture_folio("07-source.png",proof) or not check(await read_pointer_save()==after,"Changed the public record"):return false
    print("GODOT LOCAL TRUST PASS ",choose("EN","RU")," ",root.size," shift=",3 if clarify else -8," actual=2 minimum=4")
    root.close_requested.emit()
    return false
