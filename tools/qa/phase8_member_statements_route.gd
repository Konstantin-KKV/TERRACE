extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-group",true):return false
    var folder:=node("group-register") as FoldableContainer
    if not check(folder!=null,"Missing member register"):return false
    folder.folded=false
    for i in 4:await process_frame
    if not await click("group-register-page-1",true):return false
    var members:=node("group-register-members") as ItemList
    if not check(members!=null and members.item_count==4,"Wrong club or group"):return false
    var dissent:=-1
    var public_count:=0
    var hidden:=0
    members.grab_focus()
    await step(KEY_HOME)
    for i in members.item_count:
        if i>0:await step(KEY_DOWN)
        for frame in 4:await process_frame
        var live:=node("member-introduction") as Label
        var said:=node("member-said-terrace-neutrality") as Label
        var rule:=node("member-rule-terrace-neutrality") as Label
        if not check((live==null)==(node("member-unspecified")!=null),"Two conflicting states"):return false
        if said==null:
            if not check(live==null and rule==null,"Unstated belief shown"):return false
            hidden+=1
            continue
        if not check(rule!=null,"Missing group rule"):return false
        var statement:=said.text.split(" · ")[-1]
        var decision:=rule.text.split(" · ")[-1]
        if statement!=decision:
            dissent=i
            if not check(live==null,"Old public statement leaked into the present"):return false
            if not await capture_folio("01-dissent.png",said):return false
        else:
            if not check(live!=null and choose("Open statement","Открытая позиция") in live.text,"Missing sourced statement"):return false
            public_count+=1
            if not await capture_folio("02-public.png",live):return false
    if not check(dissent>=0 and hidden==2 and public_count==1,"Unexpected public statements"):return false
    members.grab_focus()
    await step(KEY_HOME)
    for i in dissent:await step(KEY_DOWN)
    for frame in 4:await process_frame
    if not await click("member-minutes-terrace-neutrality",true):return false
    for frame in 6:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and detail.is_visible_in_tree() and detail.text.length()>0,"Minutes not opened"):return false
    if not await capture_folio("03-minutes.png",detail):return false
    if not check(before==await read_pointer_save(),"Reading the minutes changed state"):return false
    if not await reload_career() or not check(before==await read_pointer_save(),"Changed after reload"):return false
    print("GODOT MEMBER STATEMENTS PASS ",root.size," hidden=2 earlier=2 now=1")
    return true
