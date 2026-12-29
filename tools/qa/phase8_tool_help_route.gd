extends "phase8_layers_route.gd"

func caption()->String:
    return (named("design-canvas-status") as Label).text

func point(key:String)->bool:
    var target:=named(key)
    if not need(target!=null and target.is_visible_in_tree(),"Missing tool "+key):return false
    var page:=named("campaign-scroll") as ScrollContainer
    var strip:=named("design-job-strip")
    page.ensure_control_visible(target)
    for i in 5:await process_frame
    var offset:=strip.get_global_rect().end.y+4-target.get_global_rect().position.y
    if offset>0 and target!=named("design-canvas"):
        page.scroll_vertical-=ceili(offset)
        for i in 5:await process_frame
    var e:=InputEventMouseMotion.new()
    e.position=target.get_global_rect().get_center()
    e.global_position=e.position
    if not need(page.get_global_rect().has_point(e.position) and not strip.get_global_rect().has_point(e.position),
        "Pointer outside working area "+key):return false
    root.push_input(e,true)
    for i in 4:await process_frame
    var hovered:=root.gui_get_hovered_control()
    print("LAYER HOVER ",key," ",e.position," current=",target.get_global_rect()," hit=",hovered.name if hovered else "<none>"," strip=",strip.get_global_rect())
    if hovered!=target:
        await shot("miss-"+key)
        return need(false,"Pointer missed "+key)
    return true

func keys(key:String)->bool:
    var item:=named(key)
    item.grab_focus()
    for i in 4:await process_frame
    return need(root.gui_get_focus_owner()==item,"Cannot focus "+key)

func price()->String:
    return (named("workshop-cut-price") as Label).text.get_slice("·",1).strip_edges()

func exercise()->void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial:=await snapshot()
    if not need(not initial.is_empty(),"Missing fresh slot") or not await use("nav-culture"):return
    var idle:=caption()
    if not need(local("stencil","трафарет") in idle,"No setup hint on empty canvas "+idle):return
    if not await point("design-layer-remove") or not need(local("Draw a layer","Нарисуйте слой") in caption(),
        "Disabled bin missing its next step "+caption()):return
    if not await shot("01-empty"):return
    if not await point("design-canvas") or not await keys("design-name-input") or not need(caption()==idle,"Help did not clear"):return
    if not await use("design-cut-cards"):return
    if not await point("design-layer-raise") or not need(local("Already at the top","верхний слой") in caption(),
        "Missing top boundary "+caption()):return
    if not await point("design-layer-duplicate"):return
    var hover:=caption()
    var start:=price()
    if not await keys("design-layer-remove") or not need(local("Clears the canvas","Очистит холст") in caption(),
        "Mouse over copy blocked keyboard help on remove "+caption()):return
    if not await point("design-layer-duplicate") or not need(caption()==hover,"Mouse failed to reclaim help "+caption()):return
    if not await point("design-canvas") or not await keys("design-layer-duplicate"):return
    if not need(hover==caption() and not start.is_empty() and start+" → " in hover and local("No charge","Без списания") in hover,
        "Expected equal focus and pointer estimate "+caption()+" vs "+hover+" price="+start):return
    if not await shot("02-plan") or not await use("design-layer-duplicate"):return
    var after:=price()
    if not need(("→ "+after+" ") in hover,"Preview differs from the edited cost "+after+" "+hover):return
    if not await point("design-canvas") or not await keys("design-layer-remove"):return
    if not need((after+" → "+start+" ") in caption(),"Wrong reverse quote "+caption()):return
    if not await shot("03-cut") or not await use("design-lock"):return
    if not await point("design-layer-remove") or not need(local("Unpin","открепите") in caption(),"Missing pin explanation "+caption()):return
    if not need(not (named("design-layer-duplicate") as Button).disabled,"Pinned source cannot be copied"):return
    if not await shot("04-pin") or not await drag(0,0):return
    if not await point("design-layer-raise") or not need(local("Unpin layer 2","открепите слой 2") in caption(),
        "Missing neighbouring pin "+caption()):return
    if not await shot("05-neighbour") or not await drag(1,1) or not await use("design-lock"):return
    if not await use("design-layer-remove") or not need(price()==start,"Removal changed estimate"):return
    if not await point("design-canvas") or not await keys("design-layer-undo"):return
    if not need(local("Undo","Отменить") in caption(),"No description of undo "+caption()):return
    if not await use("design-layer-undo") or not need(price()==after,"Undo did not restore cut"):return
    if not need(await snapshot()==initial,"Editing or asking for help charged the account"):return
    if not await shot("06-restored"):return
    print("GODOT LAYER HELP PASS ",local("EN","RU")," ",root.size," before=",start," after=",after," paid=0")
