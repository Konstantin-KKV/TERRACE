extends "phase8_draft_route.gd"

var sheet: Window

func open_sheet(reserved := false) -> bool:
    if not await use("matchday-run-study" if reserved else "design-run-study"):return false
    sheet = current_scene.find_child("run-desk",true,false) as Window
    return need(sheet!=null and sheet.visible,"Crew study unavailable")

func tap(name: String, keyboard := false) -> bool:
    var target := named("run-"+name) as Button
    if not need(target!=null and target.is_visible_in_tree() and not target.disabled, "Cannot use "+name):return false
    var fired := [false]
    target.pressed.connect(func(): fired[0]=true,CONNECT_ONE_SHOT)
    if keyboard:
        target.grab_focus()
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = KEY_SPACE
            event.pressed = down
            sheet.push_input(event)
            await process_frame
    else:
        var centre := target.get_global_rect().get_center()+Vector2(sheet.position)
        var motion := InputEventMouseMotion.new()
        motion.position = centre
        root.push_input(motion,true)
        for down in [true,false]:
            var click := InputEventMouseButton.new()
            click.position = centre
            click.button_index = MOUSE_BUTTON_LEFT
            click.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
            click.pressed = down
            root.push_input(click,true)
    for i in 4:await process_frame
    return need(fired[0],"Did not activate "+name)

func check_frame(frame: String, required: int, expense: int, lifted := 20) -> bool:
    if not await shot(frame):return false
    var bounds := Rect2(Vector2.ZERO,sheet.size)
    for control in sheet.find_children("run-*","Control",true,false):
        var c := control as Control
        if c.is_visible_in_tree() and not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)):return false
    var report := (named("run-stats") as Label).text
    if not need(report.contains("2 / "+str(required)) and report.ends_with(str(expense)),"Quote mismatch "+report):return false
    var quality := (named("run-details") as Label).text.split("/100")
    if not need(quality.size()==3,"Missing the quality comparison"):return false
    var ceiling := int(quality[1].get_slice(" ",quality[1].get_slice_count(" ")-1))
    if not need(ceiling>0 and quality[0].ends_with(" "+str(roundi(ceiling * 2.0 / required))),"Incorrect quality projection"):return false
    var stage := named("run-stage")
    if not need(is_equal_approx(stage.get_meta("coverage"),2.0/required),"Wrong rollout"):return false
    return need(stage.get_meta("deployed_cells",-1)==lifted,"Render exposed "+str(stage.get_meta("deployed_cells",-1))+" cells")

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial := await snapshot()
    if not need(not initial.is_empty(),"No baseline") or not await use("nav-culture"):return
    var title := local("Guard the top row","Не трогать верхний ряд")
    var field := named("design-name-input") as LineEdit
    field.text = title
    field.text_changed.emit(title)
    if not await use("design-cut-cards") or not await use("design-lock"):return
    if not await use("design-cut-cards") or not await use("design-align-right"):return
    if not await use("design-cut-cards") or not await use("design-align-bottom"):return
    var draft := impression()
    if not await open_sheet() or not await check_frame("01-partial",3,60):return
    if not await tap("economy") or not await check_frame("02-paper",3,40):return
    if not need(not (named("run-layer-0") as Label).text.contains("→") and (named("run-layer-1") as Label).text.contains("→"),"Lock ignored"):return
    if not await tap("review",true) or not need((named("run-reduced") as Button).disabled,"Can switch in review"):return
    if not await tap("back") or not await tap("close",true) or not need(impression()==draft,"Review changed layers"):return
    if not await open_sheet() or not await tap("economy",true) or not await tap("review"):return
    if not await tap("apply"):return
    var swapped := impression()
    if not need(swapped.size()==draft.size() and swapped[5]==draft[5] and swapped[4]!=draft[4],"Material change lost lock or price"):return
    if not await use("design-layer-undo") or not need(impression()==draft,"Material undo failed"):return
    if not await open_sheet() or not await tap("reduced",true) or not await check_frame("03-reduced",2,40):return
    if not need(not named("run-apply").visible and impression()==draft,"Applied without confirmation"):return
    if not await tap("review") or not await check_frame("04-review",2,40):return
    if not await tap("apply",true):return
    var revised := impression()
    if not need(revised.size()==draft.size() and revised[5]==draft[5] and revised[4]!=draft[4],"Locked layer changed or source lost"):return
    if not await use("design-layer-undo") or not need(impression()==draft,"Undo failed"):return
    var preserve := OS.get_cmdline_user_args().has("--keep-original")
    if not preserve and (not await use("design-layer-redo") or not need(impression()==revised,"Redo failed")):return
    if not need(initial==await snapshot(),"Study charged or saved a design"):return
    if not await use("design-save"):return
    var saved := await snapshot()
    var layers: Array = saved.StandDesigns[0].Revisions[0].Layers
    var omitted := layers.filter(func(c):return c.get("Hidden",false)).size()
    if not need(layers.size()==3 and not layers[0].get("Hidden",false) and omitted==(0 if preserve else 1),"Wrong hidden layers"):return
    if not await use("workshop-review-saved-design") or not await use("matchday-choreography-commit"):return
    var paid := await snapshot()
    if not need(paid.Transactions.size()==initial.Transactions.size()+1 and paid.Choreographies.size()==1,"Wrong payment count"):return
    var order: Dictionary = paid.Choreographies[0]
    if not need(order.Cost==(60 if preserve else 40) and order.MinimumParticipants==(3 if preserve else 2),"Order differs from workshop"):return
    if not await open_sheet(true) or not await check_frame("05-reserved",order.MinimumParticipants,order.Cost):return
    var origin := named("run-source")
    if not need(origin.get_meta("revision")==1 and origin.get_meta("design")==saved.StandDesigns[0].Id and origin.get_meta("order")==order.Id,"Lost print link"):return
    if not need(not named("run-apply").visible and not named("run-review").visible,"Can edit a reserved print"):return
    if not await tap("close") or not need(await snapshot()==paid,"Forecast rewrote the order"):return
    if not await restore() or not await select_revision(title) or not need(await snapshot()==paid,"Reload drifted"):return
    print("GODOT CREW RUN PASS ",root.size," ",local("EN","RU")," paid=",order.Cost," holders=",order.MinimumParticipants," projected=2")
