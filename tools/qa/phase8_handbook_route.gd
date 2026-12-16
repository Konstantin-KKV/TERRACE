extends "phase8_banner_route.gd"

func f1() -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_F1
        event.pressed = down
        root.push_input(event)
        await process_frame
    for i in 4: await process_frame

func topic(key: String) -> bool:
    sheet = current_scene.find_child("campaign-handbook",true,false) as Window
    if not need(sheet != null and sheet.visible and sheet.size==Vector2i(root.get_visible_rect().size),"Missing handbook"):return false
    var actual: String = sheet.get_meta("topic","?")
    if not need(actual==key,"Wrong article "+actual+" expected "+key):return false
    var bounds := Rect2(Vector2.ZERO,sheet.size)
    for control in sheet.find_children("handbook-*","Control",true,false):
        var c := control as Control
        if not c.is_visible_in_tree():continue
        if not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)+" "+str(c.get_global_rect())):return false
        if c is Button and not need(c.get_minimum_size().x <= c.size.x+1,"Truncated "+str(c.name)):return false
    return true

func open_article(key: String, pointer := false) -> bool:
    var target := named("handbook-"+key) as Button
    if not need(target!=null and target.is_visible_in_tree() and not target.disabled, "Cannot use "+key):return false
    if pointer:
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
    else:
        target.grab_focus()
        await press(KEY_SPACE)
    for i in 4: await process_frame
    return true

func find_term(query: String, expected: String) -> bool:
    var line := named("handbook-search") as LineEdit
    line.grab_focus()
    line.select_all()
    for point in query.to_utf32_buffer().to_int32_array():
        var event := InputEventKey.new()
        event.pressed = true
        event.unicode = point
        event.keycode = KEY_A if point!=32 else KEY_SPACE
        sheet.push_input(event)
        event.pressed = false
        sheet.push_input(event)
    if not need(line.text==query,"Wrong input "+line.text):return false
    for i in 4:await process_frame
    return topic(expected)

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var baseline := await snapshot()
    if not need(not baseline.is_empty(),"No baseline"):return
    if not await activate(named("campaign-tools") as Button) or not await activate(named("handbook-command") as Button):return
    for i in 4: await process_frame
    if not topic("hq") or not await shot("01-hq"):return
    if not await open_article("details",true) or not need(not named("handbook-example").visible,"Example still showing"):return
    if not await open_article("details") or not need(named("handbook-example").visible,"Example missing"):return
    if not await open_article("related",true) or not topic("council"):return
    if not await open_article("close") or not need(named("campaign-tools").has_focus(),"Lost menu focus"):return
    if not await activate(named("nav-culture") as Button):return
    var save := named("design-save") as Button
    var name_field := named("design-name-input") as LineEdit
    if not need(save.disabled and not save.tooltip_text.is_empty(),"Expected a blocked save action"):return
    name_field.grab_focus()
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(save)
    for i in 4: await process_frame
    var motion := InputEventMouseMotion.new()
    motion.position = save.get_global_rect().get_center()
    root.push_input(motion,true)
    await process_frame
    await f1()
    if not topic("draft") or not await shot("02-blocked"):return
    var reason := named("handbook-reason") as Label
    if not need(reason.visible and reason.text.contains(save.tooltip_text),"No reason for the disabled save"):return
    if not await open_article("related",true) or not topic("quote") or not need(not reason.visible,"Carried unrelated reason"):return
    if not await open_article("related") or not topic("order"):return
    if not await open_article("related") or not topic("stock") or not await shot("03-stock"):return
    if not await find_term(local("order refund","заказ возврат"),"order"):return
    if not await find_term(local("refund","возврат"),"refund") or not await shot("03b-refund"):return
    if not await open_article("related") or not topic("guest"):return
    if not await open_article("related") or not topic("rehearsal") or not await shot("03c-rehearsal"):return
    if not await find_term(local("teammate","наставник"),"practice") or not await shot("03d-practice"):return
    for row in [["save as","сохранить как","projects"],["patches","нашивки","goods"],
                ["commission","заказ художнику","artist"],["fanzine and","мой фанзин","publication"],
                ["charity","благотворительность","charity"],["wishlist","список желаний","collection"],
                ["relegation","смена владельца","review"],["changing a portrait","смена портрета","portrait"]]:
        if not await find_term(local(row[0],row[1]),row[2]):return
        if row[2] in ["artist","collection","review"] and not await shot("03-"+row[2]):return
    if not await find_term("xzzxx","") or not await shot("04-empty"):return
    if not await open_article("clear",true) or not topic("draft"):return
    if not await find_term(local("QUOTe","Расчет"),"quote"):return
    if not await find_term(local("INVENTORY","Учёт материалов"),"stock"):return
    await press(KEY_ENTER)
    if not need(named("handbook-results").has_focus(),"Enter lost search results"):return
    if not await open_article("context") or not topic("draft"):return
    await press(KEY_ESCAPE)
    for i in 4: await process_frame
    if not need(name_field.has_focus(),"Did not restore keyboard focus"):return
    if not await activate(named("design-cut-cards") as Button):return
    var layers := named("design-layers") as ItemList
    if not need(layers.item_count==1,"No live draft"):return
    motion.position = Vector2.ZERO
    root.push_input(motion,true)
    await f1()
    if not topic("draft"):return
    var category := named("handbook-section") as OptionButton
    category.grab_focus()
    await press(KEY_SPACE)
    var popup := category.get_popup()
    for key in [KEY_DOWN,KEY_DOWN,KEY_ENTER]:
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = key
            event.pressed = down
            root.push_input(event)
            await process_frame
    for i in 4: await process_frame
    var results := named("handbook-results") as ItemList
    if not need(category.selected==2 and results.item_count==10,"Wrong category "+str(category.selected)+" "+str(results.item_count)+" "+str(popup.visible)):return
    if not await shot("05-category"):return
    if not await find_term(local("two home sectors","два домашних сектора"),"paired"):return
    if not await find_term(local("DRAFT","эскиз"),"draft"):return
    if not await open_article("related") or not topic("quote"):return
    if not await open_article("related") or not topic("order") or not await open_article("open",true):return
    if not need(named("matchday-calendar").is_visible_in_tree(),"Did not arrive at matchday"):return
    if not await activate(named("nav-culture") as Button) or not need(layers.item_count==1,"Help overwrote draft"):return
    if not await activate(named("nav-overview") as Button):return
    var ledger := named("hq-cashbook") as Button
    if not need(ledger!=null and ledger.is_visible_in_tree(),"No cashbook point"):return
    ledger.grab_focus()
    await f1()
    if not topic("funds"):return
    if not await find_term(local("archive","архив"),"archive") or not await open_article("open"):return
    if not need(named("archive-search").has_focus() and named("archive-search").is_visible_in_tree(),"Archive did not open"):return
    if not await activate(named("campaign-career-mode") as Button):return
    await f1()
    if not topic("career") or not await shot("06-personal"):return
    if not await open_article("related") or not need(not named("handbook-open").visible,"Group controls in personal mode"):return
    await f1()
    if not need(not is_instance_valid(sheet) or not sheet.visible,"F1 failed to return from handbook"):return
    if not await activate(named("campaign-career-mode") as Button):return
    if not need(await snapshot()==baseline,"Handbook altered campaign state"):return
    print("GODOT HANDBOOK PASS ",root.size," ",local("EN","RU")," date=",baseline.CurrentDate)
