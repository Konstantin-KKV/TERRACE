extends "phase8_handbook_route.gd"

func read_from(id:String,page:String)->bool:
    var origin:=named(id)
    if not need(origin and origin.is_visible_in_tree(),"No origin "+id):return false
    var reset:=InputEventMouseMotion.new()
    reset.position=Vector2.ZERO
    root.push_input(reset,true)
    origin.grab_focus()
    for i in 4:await process_frame
    await f1()
    return topic(page)

func explain()->String:
    return (named("handbook-example") as Label).text

func exercise()->void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial:=await snapshot()
    if not await activate(named("nav-culture") as Button):return
    if not await read_from("design-name-input","draft"):return
    if not need("North Stand Collective" in explain() and local("blank","пуст") in explain(),"No opening example "+explain()):return
    if not await shot("01-start") or not await open_article("close"):return
    if not await activate(named("design-cut-cards") as Button):return
    var price:=named("workshop-cut-price") as Label
    var before:=price.text
    if not await read_from("design-name-input","draft"):return
    if not need(local("Unsaved","Не сохранён") in explain(),"Unclear draft state"):return
    if not await open_article("related") or not topic("quote"):return
    var example:=explain()
    if not need("North Stand Collective" in example and before.get_slice("·",1).strip_edges() in example and
        local("quality","качество") in example,"Stale quote "+example+" vs "+before):return
    if not await shot("02-materials") or not await open_article("open",true):return
    for i in 9:await process_frame
    var compare:=root.gui_get_focus_owner() as Button
    var clip:=named("design-supply-scroll") as ScrollContainer
    if not await shot("03-comparison"):return
    if compare!=null:print("F1 CHOICE ",compare.get_global_rect()," well ",clip.get_global_rect()," pan ",clip.scroll_vertical,
        " parent ",named("campaign-scroll").get_global_rect()," stable ",price.text==before)
    if not need(compare and str(compare.name).begins_with("workshop-compare-") and clip.get_global_rect().encloses(compare.get_global_rect())
        and price.text==before,"Lost comparison focus or changed draft "+str(compare)):return
    var revised:=compare.text.get_slice("→",1).get_slice("/",0).strip_edges()
    if not need(local("total ","всего ")+revised in example,"Alternative cost mismatch "+example+" vs "+compare.text):return
    if not await activate(compare):return
    if not need(price.text!=before and revised in price.text,"Wrong applied price"):return
    if not await activate(named("design-layer-undo") as Button) or not need(price.text==before,"Undo changed quote"):return
    if not await activate(named("design-lock") as Button):return
    if not await read_from("design-name-input","draft") or not await open_article("related") or not topic("quote"):return
    if not need(not local("quality","качество") in explain() and not local("Compare","Сравнить") in (named("handbook-open") as Button).text,"Offered a locked edit"):return
    if not await open_article("close") or not await activate(named("design-lock") as Button):return
    if not need(initial==await snapshot(),"Example changed group, days, money or artwork"):return
    var title:=named("design-name-input") as LineEdit
    title.text=local("First shift","Смена")
    title.text_changed.emit(title.text)
    if not await activate(named("design-save") as Button):return
    var saved:=await snapshot()
    if not await read_from("design-name-input","draft"):return
    if not need(local("Saved · r1","Сохранён · r1") in explain(),"No revision"):return
    if not await open_article("related") or not await open_article("related") or not topic("order"):return
    if not need("r1" in explain() and "2026" in explain() and local("Start by","Начать до") in explain(),"Missing real deadline "+explain()):return
    if not await shot("04-deadline") or not await open_article("close"):return
    if not await activate(named("campaign-career-mode") as Button):return
    await f1()
    if not topic("career") or not await find_term(local("DRAFT","эскиз"),"draft"):return
    if not need(not "North Stand Collective" in explain() and not "r1" in explain() and not named("handbook-open").visible,
        "Group example leaked to personal help"):return
    if not await open_article("close") or not await activate(named("campaign-career-mode") as Button):return
    if not need(saved==await snapshot(),"Handbook edit entered save"):return
    if not await activate(named("nav-culture") as Button) or not await activate(named("workshop-review-saved-design") as Button):return
    if not await read_from("matchday-choreography-commit","order"):return
    var charge:=named("home-order-price") as Label
    if not need(charge and charge.text in explain() and "2026" in explain(),"Substituted another revision or date "+explain()):return
    if not await shot("05-payment") or not await open_article("close"):return
    if not need(saved==await snapshot(),"Reading the payment slip changed the campaign"):return
    if not await activate(named("matchday-choreography-commit") as Button):return
    var paid:=await snapshot()
    if not need(paid.Transactions.size()==saved.Transactions.size()+1 and paid.Transactions.back().Amount==-20,
        "Expected one chosen debit"):return
    print("GODOT CUT HELP PASS ",root.size," ",local("EN","RU")," ",before," -> ",revised," restored")
