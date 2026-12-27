extends "phase73_balance_route.gd"

func stand_book() -> bool:
    if not await click("nav-group",true) or not await click("read-constitution",true):return false
    var folder:=node("council-stand-book") as FoldableContainer
    if not check(folder!=null and folder.is_visible_in_tree(),"Missing stand reading"):return false
    for i in 4:await process_frame
    var point:=folder.get_global_rect().get_center()
    var motion:=InputEventMouseMotion.new()
    motion.position=point
    motion.global_position=point
    root.push_input(motion,true)
    for pressed in [true,false]:
        var event:=InputEventMouseButton.new()
        event.position=point
        event.global_position=point
        event.button_index=MOUSE_BUTTON_LEFT
        event.button_mask=MOUSE_BUTTON_MASK_LEFT if pressed else 0
        event.pressed=pressed
        root.push_input(event,true)
    for i in 6:await process_frame
    if not check(not folder.folded,"Fold did not open under pointer"):return false
    return check(node("stand-calendar")!=null and node("stand-union")!=null,"Missing opening calendar")

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var args:=OS.get_cmdline_user_args()
    var gap:=args.has("--gap")
    var both:=args.has("--open")
    var handoff:=args.has("--handoff")
    if not await stand_book():return false
    if args.has("--port"):
        if not check(node("stand-fiction")!=null and node("stand-example")==null and node("stand-context")==null,
            "Invented a historical source for the port"):return false
        if not await capture_folio("01-port.png",node("stand-fiction")):return false
    elif args.has("--berezina"):
        if not check(node("stand-languages")!=null and "Беларуская" in node("stand-languages").text and
            "Русский" in node("stand-languages").text,"Lost editorial languages"):return false
        if not await capture_folio("01-berezina.png",node("stand-languages")):return false
    else:
        var scale:="Open" if both else "Local"
        if not check(node("stand-source")!=null and "2025" in node("stand-source").text and
            "doi.org" in node("stand-source").accessibility_description and
            "Kurmancî" in node("stand-languages").text and node("stand-question")!=null,
            "Missing opening source or attributed question"):return false
        if not await capture_folio("01-opening.png",node("stand-source")):return false
        if not check(node("stand-plan-Local")!=null and (node("stand-plan-Open")!=null)==both,
            "Quoted an understaffed room or lost a payable date"):return false
        if not both:
            var proof:=node("stand-lineage-Local") as Label
            if not check(node("stand-origin")!=null and "2026" in node("stand-origin").text and
                proof!=null and ("Narin Bulut" in proof.text)==handoff and ("+3" if handoff else "+0") in proof.text,
                "The proposed readers lost their actual programme"):return false
        if not await capture_folio("02-choices.png",node("stand-estimate-"+scale)):return false
        if not await click("stand-plan-"+scale,true):return false
        var forecast:=node("community-forecast") as Label
        if not check(forecast!=null and forecast.is_visible_in_tree() and
            (both or ("+0" if gap else "+3") in forecast.text),"Programme lost forecast"):return false
        if not await capture_folio("03-quote.png",forecast):return false
    if not await click("campaign-save-command",true):return false
    var draft:=read_slot()
    if not check(draft.Transactions==before.Transactions and draft.CommunityEvents==before.CommunityEvents,
        "Consultation charged a fee or rewrote an existing programme"):return false
    if not (both or gap or handoff):
        print("GODOT STAND READING PASS ",choose("EN","RU")," ",root.size," scope=1 draft=0")
        return true
    if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    var records:Array=after.CommunityEvents.filter(func(e):return e.OrganizationId==owner and e.Kind==0)
    if not check(records.size()==(1 if both else 3) and records[-1].Outcome!=null and
        records[-1].Cost==(52.5 if both else 35.0) and records[-1].Scale==(1 if both else 0) and
        (both or records[-1].Outcome.Impact==(4 if gap else 8)),"Wrong debit, scale or completed lineage"):return false
    if not await stand_book():return false
    if not check(node("stand-last")!=null and node("stand-meetings")!=null and
        (node("stand-origin")!=null)==(not both) and (both or ("Narin Bulut" in node("stand-last").text)==handoff) and
        "2025" in node("stand-source").text,"Lost completed link or rewrote the historical source"):return false
    if not await capture_folio("04-continuity.png",node("stand-last")):return false
    print("GODOT STAND READING PASS ",choose("EN","RU")," ",root.size," scope=1 quote=1 fee=",records[-1].Cost," stories=",records[-1].Outcome.Impact," reload=1")
    return true
