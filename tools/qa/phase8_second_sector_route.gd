extends "phase8_draft_route.gd"

var desk: Window

func open_pair(key: String) -> bool:
    if not await use(key):return false
    desk = current_scene.find_child("pair-desk",true,false) as Window
    return need(desk!=null and desk.visible,"No second sector desk")

func desk_key(key: int, viewport: Window=null) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = key
        event.pressed = down
        (viewport if viewport else desk).push_input(event)
        await process_frame

func command(key: String, pointer := false) -> bool:
    var target := named("pair-"+key) as Button
    if not need(target and target.is_visible_in_tree() and not target.disabled, "Cannot use pair-"+key):return false
    var fired := [false]
    target.pressed.connect(func(): fired[0]=true,CONNECT_ONE_SHOT)
    if pointer:
        var centre := target.get_global_rect().get_center()+Vector2(desk.position)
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
    else:
        target.grab_focus()
        await process_frame
        await desk_key(KEY_SPACE)
    for i in 5: await process_frame
    return need(fired[0],"Did not activate "+key)

func choose(key: String, index: int, keyboard := false) -> bool:
    var picker := named("pair-"+key) as OptionButton
    if not need(picker and picker.is_visible_in_tree() and not picker.disabled,"Cannot choose "+key):return false
    if keyboard:
        picker.grab_focus()
        await process_frame
        await desk_key(KEY_SPACE,root)
        var popup := picker.get_popup()
        if not need(popup.visible,"Missing quantity menu"):return false
        for i in 4:
            if popup.get_focused_item()==index:break
            await desk_key(KEY_DOWN,root)
        await desk_key(KEY_ENTER,root)
    else:
        picker.select(index)
        picker.item_selected.emit(index)
    for i in 4: await process_frame
    return need(picker.selected==index,"Wrong selection for "+key)

func whole_end(key: String) -> bool:
    var stage := named("matchday-stand-stage")
    if not need(stage!=null,"Missing panorama") or not await shot(key,stage):return false
    return need(stage.get_meta("rendered_people",-1)==2 and stage.get_meta("positioned_holders",-1)==1 and
        stage.get_meta("coverage",-1.0)==1.0,"Missing second crew or duplicate primary grip in "+key)

func check_stage(key: String, revision: String, stored: bool) -> bool:
    if not await shot(key):return false
    var bounds := Rect2(Vector2.ZERO,desk.size)
    for child in desk.find_children("pair-*","Control",true,false):
        var c := child as Control
        if c.is_visible_in_tree() and not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)):return false
    var left := named("pair-priority")
    var right := named("pair-extra")
    if not need(left.get_meta("design")==revision and right.get_meta("design")==revision and
        left.get_meta("revision")==1 and right.get_meta("revision")==1 and left.get_meta("sector")=="home-lower" and
        right.get_meta("sector")=="home-centre","Sources or surfaces changed"):return false
    if not need(left.get_meta("fixture_light",false) and right.get_meta("fixture_light",false)
        and left.get_meta("fixture_id")==right.get_meta("pair_fixture")
        and left.get_meta("fixture_sky")==right.get_meta("fixture_sky")
        and left.get_meta("fixture_hour")==right.get_meta("fixture_hour"),"Different skies in the two sectors"):return false
    if not need(left.get_meta("pair_fixture")==right.get_meta("pair_fixture") and
        left.get_meta("event_seed")!=right.get_meta("event_seed") and
        left.get_meta("public_fraction")==right.get_meta("public_fraction"),"Copied seats or mismatched density"):return false
    if not need(left.get_meta("rendered_people")==1 and right.get_meta("rendered_people")==1 and
        right.get_meta("copies")==1 and right.get_meta("requested")==2 and left.get_meta("deployed_cells")==10 and
        right.get_meta("deployed_cells")==10,"Lost a holder or raised a missing copy"):return false
    var key_map := named("pair-omissions") as Control
    if not need(left.get_meta("sector_bounds",Rect2i())==Rect2i(0,0,12,4) and left.get_meta("sector_capacity",-1)==8 and
        right.get_meta("sector_bounds",Rect2i())==Rect2i(0,0,16,6) and right.get_meta("sector_capacity",-1)==20 and
        key_map.get_meta("sector","")=="home-centre" and key_map.get_meta("sector_capacity",-1)==20 and
        key_map.get_meta("sector_bounds",Rect2i())==Rect2i(0,0,16,6) and not key_map.get_meta("outside",true),
        "The map did not use the target sector's real limits"):return false
    # Both planned 2 by 5 copies touch row six. One is withheld for lack of crew.
    if not need(key_map.get_meta("edge_count",-1)==4 and
        local("edge cells 4","у края 4 яч.") in (named("pair-extra-facts") as Label).text,
        "Expected risk guidance for all four planned edge cells"):return false
    if not need(key_map.visible and key_map.get_meta("missing")==10 and
        (right as Control).get_global_rect().encloses(key_map.get_global_rect()),"Missing copy not marked on the stand"):return false
    var rows: PackedStringArray = right.get_meta("print_rows")
    if not need(rows.size()==6 and rows[0]=="................" and rows[1].substr(3,2) in ["RW","WR"] and
        rows[1].substr(5)=="..........." and rows[5]==rows[1],"Rotation or position lost: "+str(rows)):return false
    return need((named("pair-art") as Button).disabled==stored and
        named("pair-review").visible!=stored,"Paid terms remain editable")

func arrange() -> bool:
    return await choose("quantity",1,true) and await choose("row",1) and await choose("column",3) and await choose("turn",1)

func withdraw_order(saved: Dictionary) -> void:
    if not await use("matchday-cancel-display"):return
    var dialog := current_scene.find_child("display-withdraw-confirm",true,false) as ConfirmationDialog
    if not need(dialog and dialog.visible and "60" in dialog.dialog_text,"Missing full withdrawal price"):return
    dialog.get_ok_button().grab_focus()
    await process_frame
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        if is_instance_valid(dialog):dialog.push_input(event,true)
        await process_frame
    var withdrawn := await snapshot()
    var order: Dictionary = withdrawn.Choreographies[0]
    if not need(order.Cancellation!=null and withdrawn.Transactions==saved.Transactions and
        order.SecondSector==saved.Choreographies[0].SecondSector,"Withdrawal changed a debit or print"):return
    if not await restore() or not await use("nav-matchday") or not await open_pair("matchday-pair"):return
    if not need(named("pair-ticket").get_meta("ready",true)==false and
        local("in production","в печати") in (named("pair-total") as Label).text and
        local("printing until","печать до") in (named("pair-ticket") as Label).text,
        "An unfinished print appeared to be in storage"):return
    if not await shot("07-held") or not need(named("pair-extra").get_meta("copies")==0 and
        named("pair-omissions").get_meta("missing")==20 and named("pair-play")==null,
        "Raised stock after withdrawal"):return
    if not await command("receipt") or not await use("archive-payment-"+gid(order.SecondSector.Payment)):return
    if not need(local("Withdrawn","Показ отменён") in (named("payment-stand-status") as Label).text,
        "Cancelled payment appears active"):return
    if not await use("cashbook-related-payment") or not need(named("cashbook-payment-paper").get_meta("transaction_id")==
        gid(order.TransactionId),"Lost first print receipt"):return
    if not await use("ledger-return-to-index"):return
    var index := named("archive-records") as ItemList
    for row in index.item_count:
        index.select(row)
        index.item_selected.emit(row)
        if named("archive-open-document").get_meta("history_id","")==gid(order.Cancellation.HistoryId):break
    var words := (named("archive-selected-detail") as Label).text
    if not need(local("No refund","Без возврата") in words and "60" in words,"Withdrawal omitted total"):return
    if not await shot("08-cancelled",named("archive-desk")) or not need(await snapshot()==withdrawn,"Reading mutated the withdrawal"):return
    for i in 2:
        if not await use("campaign-advance-day"):return
    if not await use("nav-matchday"):return
    if not need(named("pair-ticket").get_meta("ready",false) and
        local("Held after withdrawal","На хранении после отмены") in (named("pair-ticket") as Label).text and
        named("order-material-lot").get_meta("ready",false),"No handover after printing"):return
    var ready := await snapshot()
    if not need(ready.Choreographies==withdrawn.Choreographies and
        ready.Transactions.filter(func(row): return row.Category=="Choreography")==
        withdrawn.Transactions.filter(func(row): return row.Category=="Choreography"),"Handover duplicated print or debit"):return
    if not await shot("09-ready",named("pair-ticket"),0.5):return
    print("GODOT TWO SECTORS WITHDRAWAL PASS ",root.size," ",local("EN","RU")," paid=60 issued=0 retained=2")

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    if not await use("nav-culture"):return
    var field := named("design-name-input") as LineEdit
    field.text = local("One stand, two crews","Одна трибуна, два состава")
    field.text_changed.emit(field.text)
    if not await use("design-cut-cards") or not await use("design-save"):return
    var earlier:=OS.get_cmdline_user_args().has("--older-source")
    var before_order:Dictionary
    if earlier:
        if not await use("design-align-bottom") or not await use("design-save"):return
        before_order=await snapshot()
        var versions:Array=before_order.StandDesigns[0].Revisions
        if not need(versions.size()==2 and versions[0].Layers!=versions[1].Layers,"No distinct alternative"):return
        if not await use("workshop-review-earlier-design"):return
        if not await use("order-crew-preview"):return
        var forecast:=current_scene.find_child("run-desk",true,false) as Window
        var source:=named("run-source")
        if not need(forecast and forecast.visible and source.get_meta("quoted",false) and
            source.get_meta("revision")==1 and source.get_meta("design")==before_order.StandDesigns[0].Id and
            not source.has_meta("order") and not named("run-apply").visible,"Preview used the current draft"):return
        if not await shot("00a-before-payment"):return
        var close:=named("run-close") as Button
        close.grab_focus()
        await process_frame
        await desk_key(KEY_SPACE,forecast)
        for i in 4:await process_frame
        if not need(not named("order-compare").is_visible_in_tree() and await snapshot()==before_order,
            "Older artwork can overwrite the latest draft or a rehearsal spent money"):return
    elif not await use("workshop-review-saved-design"):return
    if not await use("matchday-choreography-commit"):return
    var baseline := await snapshot()
    if not need(baseline.Choreographies.size()==1 and not baseline.Choreographies[0].has("SecondSector"),"Existing single sector changed"):return
    if earlier and not need(baseline.Choreographies[0].Design.Revision==1 and
        baseline.Transactions.size()==before_order.Transactions.size()+1 and
        baseline.StandDesigns==before_order.StandDesigns,"Wrong first payment or revision"):return
    var design: String = baseline.StandDesigns[0].Id
    if not await use("nav-culture") or not await open_pair("design-pair"):return
    if not await shot("00-start") or not await arrange() or not await check_stage("01-double",design,false):return
    if earlier:
        if not await choose("art",0) or not need(named("pair-priority").get_meta("revision")==1 and
            named("pair-extra").get_meta("revision")==2,"Independent revision selection unavailable"):return
        if not await choose("art",1) or not await check_stage("01b-older",design,false):return
    if not await choose("column",15) or not need(named("pair-review").disabled,"Out-of-bounds payment"):return
    var diagram := named("pair-omissions") as Control
    if not need(diagram.visible and diagram.get_meta("outside",false) and diagram.get_meta("missing",-1)==0 and
        diagram.get_meta("edge_count",-1)==0 and named("pair-extra").get_meta("copies",-1)==0 and
        local("outside 16×6","за границей 16×6") in (named("pair-extra-facts") as Label).text,
        "Invalid placement left the old copy grid or stale holder shortage"):return
    if not await shot("02-overflow") or not await choose("column",3):return
    if not need(not diagram.get_meta("outside",true) and diagram.get_meta("edge_count",-1)==4 and
        diagram.get_meta("missing",-1)==10 and not (named("pair-review") as Button).disabled,
        "Correcting the column did not restore the real edge and crew limits"):return
    if not await choose("light",4) or not await command("extra-wide",true) or not await shot("03-night"):return
    if not await command("review",true) or not await shot("04-review"):return
    if not need(named("pair-quantity").disabled and named("pair-pay").visible,"Unbound review"):return
    if not await command("back") or not await command("close"):return
    if not need(await snapshot()==baseline,"Rehearsal spent or changed a design"):return
    if not await use("nav-matchday") or not await open_pair("matchday-pair") or not await arrange():return
    if not await command("review") or not await command("pay",true):return
    var reserved := await snapshot()
    if not need(reserved.FormatVersion>=56 and reserved.Transactions.size()==baseline.Transactions.size()+1,
        "Expected exactly one additional expense"):return
    var side: Dictionary = reserved.Choreographies[0].SecondSector
    if not need(side.Cost==40 and side.Assignment.Revision==1 and side.ItemIds.size()==2 and side.ItemIds[0]!=side.ItemIds[1] and
        reserved.Transactions.filter(func(t):return t.Id==side.Payment and t.Amount==-40).size()==1,"Paid copies not receipted"):return
    if not await shot("05-ticket",named("pair-ticket"),0.5) or not await use("nav-culture"):return
    if not await use("design-align-right") or not await use("design-save"):return
    var changed := await snapshot()
    if not need(changed.StandDesigns[0].Revisions.size()==(3 if earlier else 2) and
        changed.StandDesigns[0].Revisions.slice(0,-1)==baseline.StandDesigns[0].Revisions and
        changed.Choreographies==reserved.Choreographies,
        "Revision changed the authorized copy"):return
    if not await restore() or not await use("nav-matchday") or not await open_pair("matchday-pair"):return
    if not await check_stage("06-reload",design,true) or not await command("close"):return
    if not await whole_end("06-whole-end"):return
    if OS.get_cmdline_user_args().has("--withdraw"):
        await withdraw_order(changed)
        return
    if not await use("campaign-advance-fixture"):return
    var played := await snapshot()
    var actual: Dictionary = played.Choreographies[0]
    var supplement: Dictionary = actual.SecondSector
    if not need(supplement.ItemIds==side.ItemIds and supplement.Deployment.Holders.size()==1 and
        actual.Outcome.OrganizerParticipantIds.size()==1 and gid(supplement.Deployment.Holders[0])!=gid(actual.Outcome.OrganizerParticipantIds[0]),
        "Member counted twice or swapped copies"):return
    if not await whole_end("07-whole-end"):return
    if not await open_pair("matchday-pair") or not await check_stage("07-played",design,true):return
    if not await command("play"):return
    await create_timer(0.7).timeout
    if not await shot("08-replay") or not need(named("pair-priority").get_meta("playing") and
        named("pair-extra").get_meta("playing"),"No common playback"):return
    if not await command("report") or not need(named("archive-open-document").get_meta("history_id")==gid(supplement.Deployment.HistoryId),"Wrong report"):return
    var record := named("archive-open-document")
    var facts := named("archive-paper-facts") as Label
    if not need(record.get_meta("paper_kind")=="sector-report" and local("Issued","Выданы") in facts.text and
        local("Kept","На хранении") in facts.text,"Missing or untranslated stock report"):return
    if not await shot("09-archive",named("archive-desk")):return
    var payment := gid(side.Payment)
    if not await use("archive-payment-"+payment):return
    var form := named("cashbook-payment-paper")
    if not need(form.get_meta("transaction_id")==payment and form.get_meta("original_transaction_id")==gid(actual.TransactionId) and
        named("payment-sector-extra").get_node("amount").text=="40" and
        named("payment-stand-combined").get_node("amount").text=="60","Wrong payment, amount or link"):return
    if not await shot("10-ledger",named("cashbook-receipt")) or not await use("ledger-open-record"):return
    if not need(record.get_meta("paper_kind")=="sector-receipt" and record.get_meta("history_id")==gid(side.Receipt),
        "No original payment record"):return
    if not await shot("11-receipt",named("archive-desk")) or not await use("archive-open-fixture"):return
    if not await open_pair("matchday-pair") or not await command("receipt"):return
    if not need(record.get_meta("history_id")==gid(side.Receipt) and played==await snapshot(),"Receipt changed the result"):return
    print("GODOT TWO SECTORS PASS ",root.size," ",local("EN","RU")," paid=40 copies=2 issued=1 retained=1 holders=1+1")
