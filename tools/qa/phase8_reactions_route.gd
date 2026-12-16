extends "phase8_reader_route.gd"

func continue_after_letter(report:Dictionary)->bool:
    var rotate:=OS.get_cmdline_user_args().has("--rotate")
    var label:=choose("Let’s hear from a different part of the ground.","Дадим слово другим зрителям.") if rotate else choose("Thank you for writing.","Спасибо за письмо.")
    if not check(board_node("board-thanks")!=null and board_node("board-rotate")!=null and
        board_node("board-write")!=null and board_node("board-meet")!=null,"Missing choice"):return false
    var before:=await read_pointer_save()
    if not await capture("04-voices.png") or not await click("board-rotate" if rotate else "board-thanks",true):return false
    var after:=await read_pointer_save()
    if not check(after.FormatVersion==107 and after.PersonalCareer.get("Responses",[]).size()==1,"Reaction not saved"):return false
    var mark:Dictionary=after.PersonalCareer.Responses[0]
    if not check(mark.Letter==report.Post.Reply.Id and mark.Post==report.Post.Id and mark.Correction==report.Correction.Id
        and mark.Copy==null and mark.Meeting==null and mark.Reaction==(1 if rotate else 0)
        and after.Transactions==before.Transactions and after.PersonalCareer.Commitments==before.PersonalCareer.Commitments
        and after.PersonalCareer.Press==before.PersonalCareer.Press and after.Relationships==before.Relationships,
        "Reaction rewrote appointment, relationship, correction or money"):return false
    if not await reload_desk():return false
    if not check(board_node("board-rotate")==null and board_node("board-write")==null and board_node("board-meet")==null
        and (board_node("board-answer") as Label).text==label,"Repeated or lost reaction"):return false
    if not await click("board-receipt",true):return false
    if not check(board_node("career-path-detail").get_meta("history_id","")==mark.Record.Value and
        (board_node("board-memory") as Label).text==label and board_node("board-appointment")==null,
        "Wrong reaction after reload"):return false
    if not await capture("05-reaction.png"):return false
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-records",true):return false
    if not await click("read-newspaper",true):return false
    if not check(text_visible(report.Copy) and (board_node("board-answer") as Label).text==label,
        "Public reaction lost the original"):return false
    if not await click("news-directory",true) or not await click("profile-Reader",true):return false
    if not check(text_visible(label) and board_node("profile-letter")!=null,"Reader profile lost the reaction"):return false
    if not await capture("06-witness.png"):return false
    print("GODOT BOARD REACTION PASS ",root.size," ",choose("EN","RU")," rotate=",rotate," reload=1 fee=0 appointment=0")
    root.close_requested.emit()
    return false
