extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var present:=not OS.get_cmdline_user_args().has("--absent")
    if not await click("read-city-life",true):return false
    var names:=node("outing-contacts") as OptionButton
    if not check(names!=null and names.get_item_text(0).contains("Aida Karimova"),"No introduction through Mikhail"):return false
    if not await capture_folio("01-contact.png",names) or not await click("outing-ask",true):return false
    if not check(node("outing-source")!=null and not node("outing-source").has_meta("confirmed") and node("outing-ask")==null,
        "An expectation appeared as a fact"):return false
    if not await capture_folio("02-hearsay.png",node("outing-source")):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var called:=read_slot()
    var note:Dictionary=called.PersonalCareer.Commitments.back()
    if not check(called.FormatVersion==210 and note.Hours==1 and note.Lead.Expected and note.Lead.Basis==null and
        called.Transactions==before.Transactions and called.Relationships==before.Relationships,"A call changed the world"):return false
    if not await click("campaign-advance-week",true) or not await click("read-city-life",true):return false
    var source:=node("outing-source")
    var meet:=node("outing-follow") as Button
    if not check(source!=null and source.get_meta("confirmed")==present and meet!=null and
        meet.text.contains("Aida Karimova")==present,"Missing correction or wrong contact"):return false
    if not await capture_folio("03-roll.png",source):return false
    if present and not await click("outing-follow",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var final_state:=read_slot()
    var rows:Array=final_state.PersonalCareer.Commitments
    if not check(rows.size()==called.PersonalCareer.Commitments.size()+int(present) and
        (not present or (rows.back().Hours==2 and rows.back().Counterpart==note.Lead.Target)),"A lead replaced a real conversation"):return false
    if not await click("read-career-path",true) or not await click("career-path-Groups",true):return false
    var list:=node("career-path-events") as ItemList
    for i in list.item_count:
        list.select(i)
        list.item_selected.emit(i)
        for k in 4:await process_frame
        if node("introduction-result")!=null:break
    if not check(node("introduction-result")!=null,"Missing original source"):return false
    if not await capture_folio("04-original.png",node("introduction-result")) or not await click("introduction-origin",true):return false
    if not check(node("introduction-result")==null,"No link to earlier meeting"):return false
    print("GODOT INTRODUCTION PASS ",root.size," ",choose("EN","RU")," attended=",present)
    return true
