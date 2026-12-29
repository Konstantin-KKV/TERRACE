extends "phase8_run_route.gd"

func open_history(report:String)->bool:
    if not await use("nav-records"):return false
    var rows:=named("archive-records") as ItemList
    if not need(rows!=null and rows.is_visible_in_tree() and rows.item_count>0,"Archive hidden"):return false
    rows.grab_focus()
    for i in rows.item_count:
        for down in [true,false]:
            var key:=InputEventKey.new()
            key.keycode=KEY_HOME if i==0 else KEY_DOWN
            key.pressed=down
            root.push_input(key)
            await process_frame
        if gid(named("archive-open-document").get_meta("history_id",""))==report:
            return await activate(button("Open the fixture record  →","Открыть запись матча  →"))
    return need(false,"Saved display report missing from index")

func exercise()->void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial:=await snapshot()
    if not need(not initial.is_empty(),"Missing first slot") or not await use("nav-culture"):return
    var title:=local("Railway steps","Лестница у вокзала")
    var field:=named("design-name-input") as LineEdit
    field.text=title
    field.text_changed.emit(title)
    for action in ["design-cut-cards","design-lock","design-cut-cards","design-align-right",
        "design-cut-cards","design-align-bottom","design-save"]:
        if not await use(action):return
    var first:=await snapshot()
    var rev:Dictionary=first.StandDesigns[0].Revisions[0]
    if not need(initial.Transactions==first.Transactions and rev.Layers.size()==3,"Initial deposit"):return
    if not await use("workshop-review-saved-design"):return
    var terms:=named("order-print-terms")
    if not need(terms.is_visible_in_tree() and terms.get_meta("missing")==1 and
        terms.get_meta("cutoff")=="2026-07-08" and named("order-compare").is_visible_in_tree(),
        "Missing short crew or date "+str((terms as Label).text)):return
    if not await shot("01-short",terms):return
    if not await use("order-crew-preview"):return
    sheet=current_scene.find_child("run-desk",true,false) as Window
    if not await check_frame("02-before",3,60) or not await tap("close",true):return
    if not await use("order-compare"):return
    sheet=current_scene.find_child("run-desk",true,false) as Window
    if not need(sheet!=null and sheet.visible and (named("run-reduced") as Button).button_pressed,
        "Expected proposed smaller draft"):return
    if not await check_frame("03-fit",2,40) or not await tap("review",true):return
    if not await tap("apply",true):return
    if not need(first==await snapshot(),"Proposed variant overwrote the revision or paid"):return
    if not await use("design-layer-undo") or not await use("design-layer-redo") or not await use("design-save"):return
    var second:=await snapshot()
    var revisions:Array=second.StandDesigns[0].Revisions
    if not need(second.Transactions==first.Transactions and revisions.size()==2 and revisions[0]==rev and
        revisions[1].Layers[0]==rev.Layers[0] and revisions[1].Layers.filter(func(l):return l.get("Hidden",false)).size()==1,
        "Saved variant changed the locked source or payment"):return
    if not await use("workshop-review-saved-design"):return
    if not need(not named("order-compare").is_visible_in_tree() and
        named("order-print-terms").get_meta("missing")==0,"Stale shortage"):return
    if not await shot("04-revision-two",named("home-order-sheet")):return
    if not await use("matchday-choreography-commit"):return
    var paid:=await snapshot()
    if not need(paid.Transactions.size()==initial.Transactions.size()+1 and paid.Choreographies.size()==1,"Wrong payment count"):return
    var order:Dictionary=paid.Choreographies[0]
    if not need(order.Cost==40 and order.MinimumParticipants==2 and order.Design.Revision==2 and
        order.TransactionId==paid.Transactions.back().Id and paid.Transactions.back().Amount==-40,"Wrong paid version"):return
    if not await open_sheet(true) or not await check_frame("05-paid",2,40):return
    if not await tap("close",true) or not await use("campaign-advance-fixture"):return
    for i in 12:await process_frame
    var played:=await snapshot()
    var record:Dictionary=played.Choreographies[0]
    if not need(record.Id==order.Id and record.Design==order.Design and record.Outcome.Result==2 and
        record.Outcome.OrganizerParticipantIds.size()==2,"Attendance or design drift"):return
    if not await restore():return
    if not need(played==await snapshot(),"Reload changed campaign"):return
    var report:=gid(record.Outcome.HistoryId)
    if not await open_history(report):return
    if not need(named("home-display-result")!=null and named("home-display-result").get_meta("revision")==2
        and gid(named("home-display-outcome-record").get_meta("history_id"))==report,"Wrong restored outcome"):return
    if not await use("home-display-outcome-record") or not need(
        gid(named("archive-open-document").get_meta("history_id"))==report,"Wrong archive source"):return
    if not await shot("06-archive",named("archive-open-document")):return
    print("P9 FIT PASS ",root.size," ",local("EN","RU")," 60 -> 40, 2/2, rev 2, reload and archive")
