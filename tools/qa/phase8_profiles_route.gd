extends "phase8_reader_route.gd"

func continue_after_letter(report:Dictionary)->bool:
    if not await click("board-pin",true):return false
    var saved:=await read_pointer_save()
    if not check(saved.FormatVersion==105 and saved.PersonalCareer.FeaturedColumn.Post==report.Post.Id and
        saved.PersonalCareer.Press.Reports==[report],"Pin changed original report or disappeared"):return false
    if not await reload_desk():return false
    if not check((board_node("board-pin") as Button).text.contains(choose("Unpin","Открепить")),"Lost pin"):return false
    if not await capture("04-pinned.png"):return false
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-records",true):return false
    if not await click("read-newspaper",true) or not await click("news-directory",true):return false
    var id:=str(report.Result.Value).replace("-","")
    var source:="profile-source-"+id
    for kind in ["Reader","Newspaper","Club","Author"]:
        if not await click("profile-"+kind,true):return false
        if not check(board_node(source)!=null and (board_node("profile-pin")!=null)==(kind=="Author")
            and (board_node("profile-letter")!=null)==(kind=="Reader"),"Profile leaked state or lost match: "+kind):return false
        var headline:=(board_node("profile-title") as Label).text
        if kind in ["Author","Newspaper"] and not check(text_visible(report.Copy) and text_visible(report.Correction.Copy),"Missing byline copy"):return false
        if kind=="Reader":
            if not check(headline==report.Post.Reply.Byline,"Incorrect reader"):return false
            if not await capture("05-letter.png"):return false
        if kind=="Author":
            if not check(headline==report.Byline,"Incorrect author"):return false
            if not await capture("06-author.png"):return false
    if not await click(source,true):return false
    if not check(str(board_node("archive-open-document").get_meta("history_id","")).replace("-","")==id,
        "Directory lost original result"):return false
    if not await capture("07-proof.png"):return false
    print("GODOT PROFILES PASS ",root.size," ",choose("EN","RU")," profiles=4 pin=1 receipt=1 reload=1")
    root.close_requested.emit()
    return false
