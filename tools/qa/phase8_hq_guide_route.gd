extends "phase8_handbook_route.gd"

func visit(key: String) -> bool:
    if not await activate(named(key) as Button):return false
    for i in 3: await process_frame
    return true

func anchored(key: String) -> bool:
    var area := named("campaign-scroll")
    var point := named(key)
    return need(point.has_focus() and area.get_global_rect().encloses(point.get_global_rect()),
        "HQ point outside view "+key+" "+str(point.get_global_rect())+" "+str(area.get_global_rect()))

func progress(expected: int) -> bool:
    var rail := named("hq-walk")
    if not need(rail!=null and rail.is_visible_in_tree(),"Missing tour"):return false
    if not need(rail.get_meta("completed",-1)==expected, "Incorrect tour progress "+str(rail.get_meta("completed",-1))):return false
    for key in ["locate","tips","restart","skip","prompt","pause"]:
        var entry := named("hq-walk-"+key)
        if entry.is_visible_in_tree() and not need(root.get_visible_rect().encloses(entry.get_global_rect()),"Clipped "+key):return false
    return true

func walk(expected: int, state: String) -> bool:
    if not await visit("nav-overview"):return false
    await f1()
    if not topic("hq"):return false
    var command := named("handbook-walk") as Button
    if not need(command != null and command.text==state,"Unexpected tour entry"):return false
    if not await open_article("walk",true):return false
    return progress(expected)

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-overview",true,false)==null:await scene_changed
    var baseline := await snapshot()
    if not need(not baseline.is_empty(),"No baseline"):return
    var fresh := local("Show me around HQ","Знакомство со штабом")
    var resume := local("Resume the HQ tour","Продолжить обход штаба")
    var again := local("Replay the HQ tour","Пройти по штабу снова")
    if not await walk(0,fresh):return
    if not anchored("hq-cashbook") or not await shot("01-find"):return
    if not await visit("nav-records") or not progress(0):return
    if not await visit("hq-walk-locate") or not anchored("hq-cashbook"):return
    if not await visit("hq-walk-tips") or not need(not (named("hq-walk-tips") as Button).button_pressed,"Hints not muted"):return
    if not await visit("hq-cashbook") or not progress(1) or not await shot("02-funds"):return
    if not await visit("hq-walk-pause") or not need(named("hq-walk")==null,"Pause left a guide open"):return
    if not need(reload_current_scene()==OK,"Could not reload"):return
    await scene_changed
    for i in 5: await process_frame
    if not await walk(1,resume):return
    if not need(named("hq-history").has_focus() and not (named("hq-walk-tips") as Button).button_pressed,"Lost progress or hints"):return
    if not await visit("hq-walk-restart") or not progress(0):return
    if not await visit("hq-cashbook") or not progress(1) or not await visit("hq-walk-locate"):return
    if not await visit("hq-walk-tips") or not anchored("hq-history") or not await shot("03-museum"):return
    if not await pointer_action(named("hq-history") as Button) or not progress(2):return
    if not await visit("hq-walk-locate") or not anchored("hq-agenda"):return
    if not await shot("04-agenda") or not await visit("hq-agenda") or not progress(3):return
    if not need(not named("hq-walk-skip").visible,"Unexpected skip after completion") or not await shot("05-finish"):return
    if not await visit("hq-walk-locate") or not need(named("hq-walk")==null,"Tour still visible"):return
    if not await walk(0,again) or not await visit("hq-walk-skip") or not await walk(0,fresh):return
    if not await visit("campaign-career-mode") or not need(named("hq-walk")==null,"Group tour in personal journal"):return
    if not await visit("campaign-career-mode"):return
    if not need(await snapshot()==baseline,"Tour affected the campaign"):return
    print("GODOT HQ WALK PASS ",root.size," ",local("EN","RU")," date=",baseline.CurrentDate)
