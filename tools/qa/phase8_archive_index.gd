extends "phase8_timeline.gd"

func pick_identity(id:String)->bool:
    var list:=node("timeline-subject") as OptionButton
    for i in range(1,list.item_count):
        if str(list.get_item_metadata(i))==id.replace("-",""):
            list.select(i)
            list.item_selected.emit(i)
            for frame in 6:await process_frame
            return true
    return check(false,"Missing historical ID "+id)

func contribution(before:Dictionary)->bool:
    if not await click("campaign-career-mode",true) or not await click("nav-records",true):return false
    if not await click("cashbook-archive-index",true):return false
    var veteran:=OS.get_cmdline_user_args().has("--veteran")
    var paper:=node("archive-open-document") as Control
    var rows:=node("archive-records") as ItemList
    var fixture:String
    if veteran:
        var anchor:String=paper.get_meta("history_id","")
        if not check(rows.item_count==80,"Not the decades checkpoint"):return false
        if not await click("archive-next-page",true) or not check(rows.item_count==80 and
            paper.get_meta("history_id","")!=anchor,"No page movement"):return false
        if not await click("archive-previous-page",true) or not check(paper.get_meta("history_id","")==anchor,"Page did not restore"):return false
        if not await capture_folio("01-pages.png",node("archive-desk")):return false
    var started:=Time.get_ticks_msec()
    var drawer:=node("archive-timeline") as FoldableContainer
    drawer.grab_focus()
    await process_frame
    await programme_key(KEY_SPACE)
    for frame in 4:await process_frame
    if veteran:
        var game:Dictionary=before.History.filter(func(r):return r.Type=="FixtureResult")[0]
        fixture=game.RelatedEntityIds[0]
    else:
        var ticket:Dictionary=before.History.filter(func(r):return r.Type=="MuseumTicketReceived")[0]
        if not await timeline_pick("domain",choose("Object","Предмет")) or not await pick_identity(ticket.RelatedEntityIds[1]):return false
        if not check(rows.item_count==3,"Expected opening, closing and accession"):return false
        for row in 3:
            if not check(not rows.get_item_tooltip(row).contains("Private caption"),"Private text leaked"):return false
        if not await capture_folio("01-item.png",node("archive-desk")):return false
        fixture=ticket.RelatedEntityIds[2]
        if not check(node("timeline-object").is_visible_in_tree(),"No link back to object"):return false
    if not await timeline_pick("domain",choose("Fixture","Матч")):return false
    var count:int=node("timeline-subject").item_count-1
    if veteran:
        var find:=node("timeline-find") as LineEdit
        if not check(find.is_visible_in_tree(),"No fast filter for long list"):return false
        find.text="2026-07-10 red"
        find.text_changed.emit(find.text)
        if not check(node("timeline-subject").item_count==2,"Expected a single match across 50 years"):return false
        find.text_submitted.emit(find.text)
        for frame in 5:await process_frame
        if not check(node("timeline-subject").selected==1,"Enter did not apply filter"):return false
    if not await pick_identity(fixture):return false
    var timing:=Time.get_ticks_msec()-started
    if veteran:
        await time_range("2026-07-10..2026-07-10")
        if not check(count>250 and paper.is_visible_in_tree() and rows.get_item_text(0).contains("2026-07-10"),"First match no longer reachable"):return false
    else:
        if not check(rows.item_count>0 and paper.is_visible_in_tree(),"Ticket match is gone"):return false
    if not await capture_folio("02-match.png",node("archive-desk")):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    if not check(after.History==before.History,"Reading altered historical evidence"):return false
    print("GODOT INDEX PASS history=",before.History.size()," fixtures=",count," route_ms=",timing)
    return true
