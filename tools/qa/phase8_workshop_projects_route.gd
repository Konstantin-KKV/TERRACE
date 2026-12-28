extends "phase8_workshop_goods_route.gd"

func open_file() -> bool:
    if not await use("design-projects"):return false
    desk = current_scene.find_child("project-register",true,false) as Window
    return need(desk!=null and desk.visible,"Drawing archive missing")

func title_for(value: String) -> void:
    var input := named("project-title") as LineEdit
    input.text=value
    input.text_changed.emit(value)
    await process_frame

func filter_proofs(text:String, count:int) -> bool:
    var input := named("project-search") as LineEdit
    if not need(input!=null,"Missing edition filter"):return false
    input.text=text
    input.text_changed.emit(text)
    for frame in 4:await process_frame
    var list:=named("project-index") as OptionButton
    return need(list.item_count==count and (count!=0 or list.disabled and
        (named("project-open") as Button).disabled and (named("project-file") as Button).disabled),
        "Incorrect proofs for "+text+" "+str(list.item_count))

func spread(name: String) -> bool:
    if not await shot(name):return false
    var bounds := Rect2(Vector2.ZERO,desk.size)
    for child in desk.find_children("project-*","Control",true,false):
        var c := child as Control
        if c.is_visible_in_tree() and not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)):return false
    return need(not goods("commit") or not goods("commit").is_visible_in_tree(),"Payment offered inside archive")

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    if not await use("nav-culture"):return
    var label := named("design-name-input") as LineEdit
    label.text=local("North Bank","Северная трибуна")
    label.text_changed.emit(label.text)
    if not await use("design-cut-cards") or not await use("design-save"):return
    if not await use("design-cut-disc") or not await use("design-save"):return
    var original := await snapshot()
    if not need(not original.has("WorkshopProjects"),"Existing designs upgraded unnecessarily"):return
    if not await use("design-cut-shape") or not await open_file():return
    if not need((named("project-file") as Button).disabled,
        "Live edits could be archived"):return
    await title_for(label.text)
    if not need((named("project-save-as") as Button).disabled,"Title collision"):return
    await title_for(local("North Bank · Road","Северная трибуна · Выезд"))
    if not await spread("01-board") or not await tap_good("project-save-as",true):return
    var branch := await snapshot()
    if not need(branch.StandDesigns.size()==2 and branch.StandDesigns[0]==original.StandDesigns[0] and
        branch.StandDesigns[1].Revisions[0].Layers.size()==3 and branch.Transactions==original.Transactions,
        "Save as changed the source or lost live edits"):return
    if not await open_file() or not await pick("project-index",2,true):return
    await title_for(local("North Bank · First","Северная трибуна · Первая"))
    if not await tap_good("project-duplicate") or not await spread("02-duplicate"):return
    if not await tap_good("project-file",true) or not await spread("03-filed"):return
    if not need((named("project-open") as Button).disabled,"Opened archived artwork for editing"):return
    if not await tap_good("project-back"):return
    var saved := await snapshot()
    if not need(saved.StandDesigns[2].Revisions[0].Layers==saved.StandDesigns[0].Revisions[0].Layers and
        saved.Transactions==original.Transactions,"Copied a different edition"):return
    if not await restore() or not await open_file() or not await tap_good("project-archived"):return
    if not need((named("project-index") as OptionButton).item_count==1,"Archive did not persist"):return
    if not await tap_good("project-file") or not await tap_good("project-open"):return
    if not need((named("design-layers") as ItemList).item_count==1,"Restored drawing did not open"):return
    if not await open_goods() or not await pick("kind",1,true) or not await tap_good("private"):return
    if not await tap_good("projects",true):return
    await title_for(local("Anniversary","Юбилей"))
    if not await tap_good("project-save-as"):return
    if not need((goods("review") as Button).disabled,"Free proof inherited prior signature"):return
    if not await pick("size",1) or not await pick("qty",2) or not await tap_good("projects"):return
    if not await spread("04-revise") or not await tap_good("project-revise",true):return
    if not await tap_good("projects") or not await pick("project-index",1):return
    await title_for(local("Old patch","Первая нашивка"))
    if not await tap_good("project-duplicate") or not await spread("05-template"):return
    if not await tap_good("project-back") or not await tap_good("close"):return
    var drafts := await snapshot()
    if not need(not drafts.has("GoodsRuns") and drafts.Transactions==original.Transactions and
        drafts.WorkshopProjects[-1].Proof==drafts.WorkshopProjects[-3].Proof and
        drafts.WorkshopProjects[-2].Proof.Large and drafts.WorkshopProjects[-2].Quantity==6,
        "Lost revision or charged a draft"):return
    if not await restore() or not await open_goods() or not await tap_good("projects"):return
    if not await filter_proofs(local("ordered","заказан"),0):return
    if not await filter_proofs(local("Red Stars Anniversary r2 draft","Red Stars Юбилей r2 черновик"),1):return
    if not await spread("05-found") or not await tap_good("project-open",true):return
    if not need(goods("sample").get_meta("mm")==Vector2i(100,100) and (goods("qty") as OptionButton).selected==2 and
        (goods("review") as Button).disabled,"Draft lost its dimensions or consent"):return
    if not await tap_good("private") or not await tap_good("review") or not await tap_good("commit"):return
    if not await tap_good("create") or not await tap_good("projects") or not await tap_good("project-file"):return
    if not await filter_proofs(local("ordered stock","заказан остаток"),0):return
    if not await filter_proofs(local("ordered","заказан"),1):return
    if not await spread("06-order-filed") or not await tap_good("project-back") or not await tap_good("close"):return
    if not await use("campaign-advance-day") or not await use("campaign-advance-day") or not await use("campaign-advance-day"):return
    var booked := await snapshot()
    if not need(booked.GoodsRuns.size()==1 and booked.GoodsRuns[0].Proof==drafts.WorkshopProjects[-2].Proof and
        booked.GoodsRuns[0].Template==drafts.WorkshopProjects[-2].Ticket and booked.GoodsRuns[0].Lots.size()==3 and booked.Transactions.filter(func(t):return t.Id==booked.GoodsRuns[0].Debit and t.Amount==-40).size()==1,"Paid proof or stock changed on archive"):return
    if not await restore() or not await open_goods() or not await tap_good("projects"):return
    if not await tap_good("project-archived"):return
    if not await filter_proofs(local("ordered stock","заказан остаток"),1):return
    if not await spread("06-stock-arrived") or not await tap_good("project-back") or not await tap_good("orders"):return
    if not await sheet_frame("07-stock") or not await tap_good("close"):return
    if not await verify_edition(booked,6,0,"08-edition"):return
    if not need(booked==await snapshot(),"Reload changed inventory or draft history"):return
    print("GODOT PROJECTS PASS ",root.size," ",local("EN","RU")," drawings=3 drafts=2 order=40 received=6")
