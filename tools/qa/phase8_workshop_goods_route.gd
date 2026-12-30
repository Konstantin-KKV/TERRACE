extends "phase8_second_sector_route.gd"

func goods(key: String) -> Control:
    return named(key if key.begins_with("project-") else "goods-"+key)

# Read the drawing register, not the proof list. A copied drawing or a later
# revision must not inherit the linked run, even if its layers are identical.
func verify_edition(state: Dictionary, received: int, sold: int, frame: String) -> bool:
    var proof: Dictionary = state.GoodsRuns[0].Proof
    var source: Array = state.StandDesigns.filter(func(d): return gid(d.Id) == gid(proof.Design))
    if not need(source.size()==1,"No unique source for printed work") or not await use("design-projects"):return false
    desk = current_scene.find_child("project-register",true,false) as Window
    var list := named("project-index") as OptionButton
    var totals := named("project-uses") as Label
    if not need(desk!=null and desk.visible and list!=null and totals!=null,"Missing project register"):return false
    var title := str(source[0].Name)+"   /   r"+str(int(proof.Revision))+"   "
    var found := 0
    for i in list.item_count:
        if not await pick("project-index",i):return false
        var owns := list.get_item_text(i).begins_with(title)
        var numbers := [totals.get_meta("shown",-1),totals.get_meta("runs",-1),totals.get_meta("received",-1),
            totals.get_meta("stock",-1),totals.get_meta("sold",-1)]
        var expected := [0,int(received>0),received,received-sold,sold] if owns else [0,0,0,0,0]
        if not need(numbers==expected and totals.is_visible_in_tree() and
            Rect2(Vector2.ZERO,desk.size).encloses(totals.get_global_rect()),
            "Incorrect or clipped inventory for "+list.get_item_text(i)+" "+str(numbers)):return false
        if owns:
            found += 1
            if not need(local("Received ","Получено ")+str(received) in totals.text,
                "The delivery count is missing from the drawing"):return false
            if not await shot(frame):return false
    return need(found==1,"Missing or duplicate print source") and await tap_good("project-back")

func open_goods(personal := false) -> bool:
    if not await use("goods-counter" if personal else "goods-open"):return false
    desk = current_scene.find_child("goods-desk",true,false) as Window
    return need(desk!=null and desk.visible,"No print counter")

func tap_good(key: String, pointer := false) -> bool:
    var target := goods(key) as Button
    if not need(target!=null and target.is_visible_in_tree() and not target.disabled, "No action "+key):return false
    var fired := [false]
    target.pressed.connect(func(): fired[0]=true,CONNECT_ONE_SHOT)
    if pointer:
        var centre := target.get_global_rect().get_center()
        if target.get_viewport()!=root:centre += Vector2(desk.position)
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
    for i in 6:await process_frame
    return need(fired[0],"Did not activate "+key)

func pick(key: String, index: int, keyboard := false) -> bool:
    var target := goods(key) as OptionButton
    if not need(target!=null and target.is_visible_in_tree() and not target.disabled,"No picker "+key):return false
    if keyboard:
        target.grab_focus()
        await process_frame
        await desk_key(KEY_SPACE,root)
        var menu := target.get_popup()
        if not need(menu.visible,"No popup for "+key):return false
        for i in menu.item_count:
            if menu.get_focused_item()==index:break
            await desk_key(KEY_DOWN,root)
        await desk_key(KEY_ENTER,root)
    else:
        target.select(index)
        target.item_selected.emit(index)
    for i in 4:await process_frame
    return need(target.selected==index,"Wrong selection "+key)

func sheet_frame(name: String) -> bool:
    if not await shot(name):return false
    var frame := Rect2(Vector2.ZERO,desk.size)
    for child in desk.find_children("goods-*","Control",true,false):
        var c := child as Control
        if c.is_visible_in_tree() and not need(frame.encloses(c.get_global_rect()),"Clipped "+str(c.name)):return false
    return true

func issue_order(base: Dictionary) -> void:
    var inscription := goods("title") as LineEdit
    inscription.text = local("From our stand","С нашей трибуны")
    inscription.text_changed.emit(inscription.text)
    if not await tap_good("private") or not await tap_good("review",true):return
    if not await sheet_frame("02-signed") or not await tap_good("commit"):return
    if not await tap_good("close") or not await use("campaign-advance-day"):return
    var items := await snapshot()
    var job: Dictionary = items.GoodsRuns[0]
    if not need(job.Lots[0].Items.size()==3 and items.FanzineIssues==base.FanzineIssues and
        gid(job.Proof.Issue)==gid(base.FanzineIssues[0].Id) and items.Transactions[-1].Amount==-12,
        "An extra issue was printed or the cover lost its reference"):return
    if not await restore() or not await open_goods() or not await tap_good("orders"):return
    if not need(not goods("review").visible,"Completed print still refundable"):return
    if not await sheet_frame("03-received") or not await tap_good("origin"):return
    if not await shot("04-source",goods("jacket"),0.55) or not need(goods("jacket").size.x>=180 and
        goods("jacket").size.y<70,"Fanzine jacket link collapsed"):return
    if not await tap_good("jacket",true):return
    for i in 5:await process_frame
    desk = current_scene.find_child("goods-desk",true,false) as Window
    if not need(desk!=null and goods("sample").get_meta("kind")=="Cover" and
        (goods("index") as OptionButton).text.contains(local("From our stand","С нашей трибуны")),
        "Jacket did not return to exact edition"):return
    if not await sheet_frame("05-jacket") or not await tap_good("receipt"):return
    if not need(named("archive-open-document").get_meta("history_id")==gid(job.Receipt) and
        items==await snapshot(),"Source navigation changed the issue or the inventory"):return
    print("GODOT LOCAL JACKET PASS ",root.size," ",local("EN","RU")," paid=12 delivered=3 issues=1")

func postcard_order() -> void:
    if not await use("campaign-advance-fixture") or not await use("nav-culture"):return
    (named("workshop-tabs") as TabContainer).current_tab = 0
    for i in 4:await process_frame
    var before := await snapshot()
    if not await open_goods() or not await pick("fixture",1,true) or not await pick("qty",0):return
    if not await sheet_frame("00-postcard") or not await tap_good("private"):return
    if not await tap_good("review") or not await tap_good("commit",true) or not await tap_good("close"):return
    if not await use("campaign-advance-day"):return
    var printed := await snapshot()
    var job: Dictionary = printed.GoodsRuns[0]
    var games: Array = before.Fixtures.filter(func(f):return gid(f.Id)==gid(job.Proof.Fixture))
    if not need(games.size()==1 and games[0].Result!=null and job.Lots[0].Items.size()==1 and
        printed.Transactions.filter(func(t):return t.Id==job.Debit and t.Amount==-5).size()==1,"Unplayed fixture, payment or card lost"):return
    if not await restore() or not await open_goods() or not await tap_good("orders"):return
    if not await sheet_frame("01-postcard") or not await tap_good("origin"):return
    if not need(named("matchday-fixture-date").get_meta("fixture_date")==games[0].Date,"Wrong commemorated match"):return
    if not await shot("02-played",named("matchday-fixture-date")):return
    print("GODOT LOCAL POSTCARD PASS ",root.size," ",local("EN","RU")," paid=5 delivered=1 played=",games[0].Date)

func switch_member() -> bool:
    if not await use("campaign-career-mode"):return false
    var picker := named("career-candidate") as OptionButton
    var index := -1
    for i in picker.item_count:
        if picker.get_item_text(i).begins_with(local("Mikhail Orlov","Михаил Орлов")):index=i
    if not need(index>=0,"No member"):return false
    picker.select(index)
    picker.item_selected.emit(index)
    for i in 4:await process_frame
    return await activate(button("Begin as Mikhail Orlov","Начать за: Михаил Орлов"))

func poster_run(base: Dictionary) -> void:
    var proof := goods("sample")
    var source := gid(base.StandDesigns[0].Id)
    if not await pick("kind",4) or not await pick("size",0):return
    if not need(proof.get_meta("kind")=="Poster" and proof.get_meta("mm")==Vector2i(297,420) and
        proof.get_meta("source")==source and proof.get_meta("revision")==1 and not goods("issue").visible,
        "A3 not linked to the saved artwork"):return
    if not await pick("size",1) or not need(proof.get_meta("mm")==Vector2i(420,594),"Incorrect A2 preview"):return
    if not await sheet_frame("01-a2") or not await pick("size",0) or not await pick("qty",2):return
    if not need(proof.get_meta("mm")==Vector2i(297,420) and (goods("review") as Button).disabled,
        "A3 review available before approval"):return
    if not await tap_good("private") or not await tap_good("review",true):return
    if not need("29" in (goods("commit") as Button).text,"Wrong quote"):return
    if not await tap_good("close") or not need(base==await snapshot(),"Review charged for unmade posters"):return
    if not await open_goods() or not await pick("kind",4) or not await pick("size",0) or not await pick("qty",2):return
    if not await tap_good("private") or not await tap_good("review"):return
    if not await sheet_frame("02-a3") or not await tap_good("commit") or not await tap_good("close"):return
    var paid := await snapshot()
    if not need(paid.FormatVersion==185 and paid.GoodsRuns.size()==1,"Missing poster order"):return
    var job: Dictionary = paid.GoodsRuns[0]
    var rate: Dictionary = job.Rate
    if not need(job.Proof.Kind==4 and not job.Proof.Large and gid(job.Proof.Design)==source and
        job.Proof.Revision==1 and job.Quantity==6 and job.PrivateUse and job.get("Deposit")==null and
        rate.WidthMm==297 and rate.HeightMm==420 and rate.Setup==5 and rate.Material==3 and rate.Labour==1 and
        rate.DailyCapacity==2 and job.Lots.is_empty() and paid.Transactions.size()==base.Transactions.size()+1 and
        paid.Transactions[-1].Id==job.Debit and paid.Transactions[-1].Amount==-29,"Incorrect A3 tariff or debit"):return
    await receive_stock(base,job,"Poster","Poster",2,29)

func sample_pixels() -> PackedByteArray:
    var area := goods("sample").get_global_rect()
    area.position.y += 58
    area.size.y -= 66
    area.position.x += 8
    area.size.x -= 16
    var buffer := desk.get_texture().get_image()
    # The embedded workshop applies a content scale independently of the desktop.
    var pixel_scale := Vector2(buffer.get_size())/Vector2((desk.get_child(0) as Control).size)
    var rect := Rect2i(area.position*pixel_scale,area.size*pixel_scale)
    if not Rect2i(Vector2i.ZERO,buffer.get_size()).encloses(rect):return PackedByteArray()
    return buffer.get_region(rect).get_data()

func compare_stock(base: Dictionary) -> bool:
    var sample := goods("sample")
    var label := goods("title") as LineEdit
    var original := label.text
    var private_pixels := sample_pixels()
    if not await tap_good("blank", true) or not await sheet_frame("01a-blank"):return false
    var neutral := sample_pixels()
    if not need(bool(sample.get_meta("blank")) and neutral.size()>10000 and neutral!=private_pixels,
            "No neutral cut visible"):return false
    if not await tap_good("blank"):return false
    if not await sheet_frame("01b-restored"):return false
    if not need(sample_pixels()==private_pixels,"Private proof lost"):return false
    label.text = local("Across the end","С противоположной стороны")
    label.text_changed.emit(label.text)
    for i in 5:await process_frame
    if not need(sample_pixels()!=private_pixels,"Local proof did not update"):return false
    if not await tap_good("blank") or not need(sample_pixels()==neutral,"Personal lettering leaked into sample"):return false
    label.text = original
    label.text_changed.emit(original)
    for i in 4:await process_frame
    if not need(not bool(sample.get_meta("blank")) and sample_pixels()==private_pixels,
            "Preview stayed on a stale sample"):return false
    if not await tap_good("close") or not need(base==await snapshot(),"Sample changed the campaign"):return false
    return await open_goods()

func stock_order(base:Dictionary,flag:String)->void:
    var i:=["--shirt","--sticker","--badge"].find(flag)
    var product:String=["Shirt","Sticker","PinBadge"][i]
    var standard:Vector2i=[Vector2i(510,710),Vector2i(90,60),Vector2i(32,32)][i]
    var large:Vector2i=[Vector2i(580,760),Vector2i(140,90),Vector2i(56,56)][i]
    var amount:float=[94.0,6.6,14.0][i]
    var capacity:int=[1,6,3][i]
    var sample:=goods("sample")
    if not await pick("qty",3 if i==0 else 0) or not await pick("kind",5+i,true):return
    var qty:=goods("qty") as OptionButton
    if not need(qty.is_item_disabled(3 if i==0 else 0) and qty.selected==(2 if i==0 else 1) and
        sample.get_meta("kind")==product and sample.get_meta("mm")==standard and not goods("issue").visible,
        "Unsupported quantity or wrong proof for "+product):return
    if not await pick("size",1) or not need(sample.get_meta("mm")==large,"Large proof dimensions"):return
    if not await sheet_frame("01-large"):return
    if OS.get_cmdline_user_args().has("--catalogue"):
        if not await compare_stock(base) or not await pick("kind",5+i,true):return
    if not await pick("size",0) or not await pick("qty",2):return
    if not need((goods("review") as Button).disabled,"Missing private-use consent"):return
    if not await tap_good("private") or not await tap_good("review",true):return
    if not await sheet_frame("02-review") or not await tap_good("commit") or not await tap_good("close"):return
    var paid:=await snapshot()
    if not need(paid.FormatVersion==192 and paid.GoodsRuns.size()==1,"Missing new product order"):return
    var job:Dictionary=paid.GoodsRuns[0]
    if not need(job.Proof.Kind==5+i and not job.Proof.Large and gid(job.Proof.Design)==gid(base.StandDesigns[0].Id)
        and job.Proof.Revision==1 and job.Quantity==6 and job.PrivateUse and job.Lots.is_empty()
        and Vector2i(job.Rate.WidthMm,job.Rate.HeightMm)==standard and job.Rate.DailyCapacity==capacity
        and paid.Transactions.size()==base.Transactions.size()+1 and paid.Transactions[-1].Id==job.Debit
        and abs(paid.Transactions[-1].Amount+amount)<0.001,"Actual debit does not match "+product):return
    await receive_stock(base,job,product,"PrintedShirt" if i==0 else product,capacity,amount)

func receive_stock(base:Dictionary,job:Dictionary,product:String,category:String,capacity:int,amount:float)->void:
    var source:=gid(base.StandDesigns[0].Id)
    var rate:Dictionary=job.Rate
    if not await use("campaign-advance-day"):return
    var first := await snapshot()
    var lots: Array = first.GoodsRuns[0].Lots
    if not need(lots.size()==1 and lots[0].Items.size()==capacity,"Wrong first delivery"):return
    if not await restore() or not need(first==await snapshot(),"Partial delivery changed after load"):return
    var days:=ceili(6.0/capacity)
    for i in range(1,days):
        if not await use("campaign-advance-day"):return
    var completed := await snapshot()
    var run: Dictionary = completed.GoodsRuns[0]
    if not need(run.Id==job.Id and run.Proof==job.Proof and run.Rate==rate and run.Lots.size()==days and
        run.Lots[0]==lots[0] and completed.FanzineIssues==base.FanzineIssues and
        completed.Transactions.filter(func(t): return t.Id==job.Debit).size()==1,"Changed proof, issue or order"):return
    var copies := {}
    for lot in run.Lots:
        if not need(lot.Items.size()==capacity,"Wrong daily output"):return
        for item in lot.Items:copies[str(item)]=true
    if not need(copies.size()==6,"Duplicate or missing product"):return
    if not await restore() or not need(completed==await snapshot(),"Completed stock changed after load"):return
    if not await verify_edition(completed,6,0,"03-credited"):return
    if not await open_goods() or not await tap_good("orders"):return
    if not need(goods("sample").get_meta("kind")==product and not goods("review").visible,
        "Completed run reopened or missing poster"):return
    if OS.get_cmdline_user_args().has("--stall"):
        await local_shop(completed)
        return
    if not await sheet_frame("04-stock") or not await tap_good("receipt"):return
    if not need(named("archive-open-document").get_meta("history_id")==gid(job.Receipt) and
        completed==await snapshot(),"Wrong edition receipt or inventory changed during inspection"):return
    if OS.get_cmdline_user_args().has("--inventory"):
        if not await use("nav-museum") or not await use("museum-tab-register") or not await use("group-holdings"):return
        var index:=named("group-holdings-type") as OptionButton
        var stock:=named("group-holdings-items") as ItemList
        if not need(index!=null and stock!=null and index.item_count==3 and stock.item_count==7,
            "One issue plus six posters expected"):return
        var accessions:=named("museum-accession-count") as Label
        var intake:=named("museum-title") as Label
        if not need(accessions!=null and accessions.text==local("Museum accessions · 0","Принято в музей · 0") and
            intake!=null and intake.text==local("Add to the display case","Пополнить витрину"),
            "Workshop stock and museum accessions must be distinct"):return
        index.select(2)
        index.item_selected.emit(2)
        for i in 4:await process_frame
        var detail:=named("group-holdings-detail") as Label
        if not need(detail.get_meta("kind","")==category and copies.has(detail.get_meta("serial","")) and stock.item_count==6,
            "Wrong print type or serial"):return
        if not await shot("05-registry",detail,0.5) or not await use("group-holdings-open"):return
        desk = current_scene.find_child("goods-desk",true,false) as Window
        if not need(desk!=null and desk.visible and goods("sample").get_meta("kind","")==product and
            goods("sample").get_meta("source","")==source,"Inventory opened a different run"):return
        if not await tap_good("close") or not need(completed==await snapshot(),"Inspection changed title or stock"):return
    print("GODOT ",product.to_upper()," PASS ",root.size," ",local("EN","RU")," paid=",amount," delivered=6 edition=1")

func local_shop(completed: Dictionary) -> void:
    var recall:=OS.get_cmdline_user_args().has("--recall")
    var cut:=OS.get_cmdline_user_args().has("--cut")
    if not await tap_good("stall",true):return
    if not await pick("stall-count",2) or not await pick("stall-price",2,true):return
    if not need(goods("stall-forecast").get_meta("supply")==3,"Wrong shelf capacity"):return
    if not await sheet_frame("04-terms") or not await tap_good("stall-back") or not await tap_good("close"):return
    if not need(await snapshot()==completed,"Browsing a contract changed the account"):return
    if not await open_goods() or not await tap_good("orders") or not await tap_good("stall"):return
    if cut and not await pick("stall-price",2):return
    if not await tap_good("stall-sign",true) or not await tap_good("close"):return
    var signed:=await snapshot()
    var stock:Dictionary=signed.GoodsRuns[0]
    var fees:Array=signed.Transactions.filter(func(t):return t.Category=="Stall rent")
    if not need(signed.FormatVersion==193 and fees.size()==1 and fees[0].Amount==-stock.Stall.Fee and
        stock.Stall.Quantity==5 and stock.Stall.Band==(2 if cut else 1) and stock.Lots==completed.GoodsRuns[0].Lots,
        "Expected five listed items and one fee"):return
    if not await restore() or not need(signed==await snapshot(),"Contract changed during load"):return
    if not await open_goods() or not await tap_good("orders") or not await tap_good("stall"):return
    if not await sheet_frame("05-licensed"):return
    if cut:
        if not await tap_good("stall-back") or not await tap_good("close"):return
        if not await use("campaign-advance-day") or not await open_goods() or not await tap_good("orders"):return
        if not await tap_good("stall") or not await sheet_frame("05a-cut"):return
        if not await tap_good("stall-cut",true) or not await tap_good("close"):return
        var reduced:=await snapshot()
        if not need(reduced.FormatVersion==195 and reduced.GoodsRuns[0].Stall==stock.Stall and
            reduced.GoodsRuns[0].Markdown.Price<stock.Stall.Price and reduced.GoodsRuns[0].Lots==stock.Lots and
            reduced.Transactions.filter(func(t):return t.Category=="Stall rent")==fees,"Bad markdown"):return
        if not await restore() or not need(await snapshot()==reduced,"Lost new shelf price"):return
        if not await open_goods() or not await tap_good("orders") or not await tap_good("stall"):return
        if not need(goods("stall-cut")==null and goods("stall-notice").is_visible_in_tree(),"Repeated price cut"):return
        if not await sheet_frame("05b-sale"):return
    if recall:
        if not await tap_good("stall-recall",true):return
    elif not await tap_good("stall-back"):return
    if not await tap_good("close") or not await use("campaign-advance-week"):return
    var final:=await snapshot()
    var job:Dictionary=final.GoodsRuns[0]
    var report:Dictionary=job.Returned
    var proceeds:Array=final.Transactions.filter(func(t):return t.Category=="Stall proceeds")
    var fees_paid:Array=final.Transactions.filter(func(t):return t.Category=="Stall commission")
    var art:Array=final.Transactions.filter(func(t):return t.Category=="Personal: Print royalty")
    var receipt:Array=final.History.filter(func(h):return h.Type=="ConsignmentReturned")
    if not need(receipt.size()==1 and report.Withdrawn==recall and stock.Lots==job.Lots and job.Sale==null,
        "Member copy, physical shipment or receipt changed"):return
    if recall:
        if not need(report.Sold==0 and proceeds.is_empty() and fees_paid.is_empty() and art.is_empty(),"Recalled goods paid out"):return
    else:
        if not need(report.Match!=null and report.Sold>0 and report.Sold<=5 and proceeds.size()==1 and
            fees_paid.size()==1 and art.size()==1 and art[0].Destination==job.Stall.Artist.Value and
            abs(proceeds[0].Amount+art[0].Amount+fees_paid[0].Amount-report.Sold*(job.Markdown.Price if cut else job.Stall.Price))<0.001,
            "Incorrect author or revenue split"):return
    if not await restore() or not need(final==await snapshot(),"Settlement changed during load"):return
    if not await verify_edition(final,6,int(report.Sold),"06-stock"):return
    if not await open_goods() or not await tap_good("orders") or not await tap_good("stall"):return
    if not need(goods("stall-paid").get_meta("sold")==report.Sold,"Wrong sales report"):return
    if not await sheet_frame("07-results") or not await tap_good("stall-statement",true):return
    var record:=named("archive-open-document")
    if not need(record.get_meta("history_id")==gid(receipt[0].Id) and record.get_meta("paper_kind")=="workshop-goods",
        "No original shop receipt"):return
    if not await shot("08-receipt",named("archive-desk")):return
    if not recall:
        if not await use("archive-payment-"+gid(proceeds[0].Id)) or not await shot("09-group",named("cashbook-receipt")):return
        if not await use("ledger-open-record") or not need(record.get_meta("history_id")==gid(receipt[0].Id),
            "Wrong shop sale from ledger"):return
    print("GODOT LOCAL SHOP PASS ",root.size," ",local("EN","RU")," rental=",stock.Stall.Fee,
        " sold=",report.Sold," gross=",report.Gross," recall=",recall," markdown=",cut)

func reload_customer()->bool:
    if not await activate(button("Load","Загрузить")):return false
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    return need((named("campaign-status") as Label).text==local("Campaign loaded.","Кампания загружена."),
        "Lost private member on reload")

func member_order(base:Dictionary)->void:
    var cancel:=OS.get_cmdline_user_args().has("--cancel")
    var limited:=not OS.get_cmdline_user_args().has("--repeat")
    if not await pick("kind",1) or not await pick("qty",1):return
    if limited and not await tap_good("limited",true):return
    if not await tap_good("private") or not await tap_good("review",true):return
    if not await sheet_frame("01-run") or not await tap_good("commit") or not await tap_good("close"):return
    var issued:=await snapshot()
    var job:Dictionary=issued.GoodsRuns[0]
    if not need(job.get("Limited",false)==limited and job.Quantity==3 and job.Lots.is_empty() and
        issued.Transactions.size()==base.Transactions.size()+1,"Wrong order type"):return
    if not await switch_member():return
    for i in 6:await process_frame
    if not await open_goods(true) or not await tap_good("review",true):return
    if not await sheet_frame("02-check") or not await tap_good("commit",true):return
    if not await sheet_frame("03-paid") or not await tap_good("close"):return
    var held:=await snapshot()
    var r:Dictionary=held.GoodsRuns[0].Reservation
    var charges:Array=held.Transactions.filter(func(t):return t.Category=="Personal: Member preorder")
    if not need(held.FormatVersion==194 and r.Price==4 and charges.size()==1 and charges[0].Id==r.Debit and
        charges[0].Amount==-4 and held.GoodsRuns[0].Sale==null and held.GoodsRuns[0].Lots.is_empty() and
        held.Transactions.filter(func(t):return t.Category=="Members counter").is_empty(),"Unfunded or premature sale"):return
    if not await reload_customer() or not need(await snapshot()==held,"Prepayment changed during load"):return
    if cancel:
        if not await open_goods(true) or not await tap_good("review") or not await tap_good("commit",true):return
        if not await sheet_frame("04-refund") or not await tap_good("close"):return
    if not await use("campaign-advance-day"):return
    var end:=await snapshot()
    var current:Dictionary=end.GoodsRuns[0]
    var sales:Array=end.Transactions.filter(func(t):return t.Category=="Members counter")
    var refunds:Array=end.Transactions.filter(func(t):return t.Category=="Personal: Preorder returned")
    if not need(current.Lots.size()==1 and current.Lots[0].Items.size()==3 and current.Proof==job.Proof and
        end.Transactions.filter(func(t):return t.Category=="Personal: Member preorder")==charges,
        "Wrong lot or repeated personal debit"):return
    if cancel:
        if not need(current.Sale==null and sales.is_empty() and refunds.size()==1 and refunds[0].Amount==4 and
            current.Reservation.Refund.Credit==refunds[0].Id,"Cancelled order was delivered"):return
    elif not need(sales.size()==1 and sales[0].Amount==4 and refunds.is_empty() and
        current.Sale.PersonalDebit==r.Debit and current.Sale.Item==current.Lots[0].Items[0],
        "First copy missing or repeated payment"):return
    if not await reload_customer() or not need(await snapshot()==end,"Delivered copy changed during load"):return
    if not await use("read-career-path"):return
    var rows:=named("career-path-events") as ItemList
    var sought:=gid(current.Reservation.Refund.Record if cancel else r.Record)
    var selected:=-1
    for i in rows.item_count:
        if gid(rows.get_item_metadata(i))==sought:selected=i
    if not need(selected>=0,"No readable personal order"):return
    rows.select(selected)
    rows.item_selected.emit(selected)
    for i in 4:await process_frame
    var link:=named("story-member-order")
    if not need(link!=null,"Missing private source route"):return
    if not await shot("04-diary",link) or not await use("story-member-order"):return
    desk=current_scene.find_child("goods-desk",true,false) as Window
    if not need(desk!=null and desk.visible,"Lost personal goods order"):return
    if not await sheet_frame("05-member") or not await tap_good("close"):return
    if not await use("campaign-career-mode") or not await use("nav-culture"):return
    if not await verify_edition(end,3,0 if cancel else 1,"06-edition"):return
    if not await open_goods() or not await tap_good("orders"):return
    if not need(goods("reprint").visible!=limited,"Invalid permission for second run"):return
    if limited:
        if not await tap_good("create") or not await pick("kind",1) or not await pick("size",1):return
        if not await tap_good("private") or not need((goods("review") as Button).disabled,"Reprinted via different size"):return
        if not await sheet_frame("07-limit") or not await tap_good("close"):return
    else:
        if not await tap_good("reprint") or not need((goods("review") as Button).disabled,"Reused consent"):return
        if not await tap_good("private") or not await tap_good("review") or not await sheet_frame("07-reprint"):return
        if not await tap_good("commit") or not await tap_good("close"):return
        var next:=await snapshot()
        if not need(next.GoodsRuns.size()==2 and next.GoodsRuns[1].Proof==job.Proof and
            next.GoodsRuns[1].Id!=job.Id and next.GoodsRuns[1].Lots.is_empty(),"Reorder changed prior serials"):return
        if not await restore() or not need(await snapshot()==next,"Lost additional run"):return
    print("GODOT MEMBER ORDER PASS ",root.size," ",local("EN","RU")," limited=",limited," refunded=",cancel)

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    if not await use("front-editor"):return
    var mag := named("fanzine-title") as LineEdit
    mag.text = local("North Bank No. 1","Северный сектор № 1")
    mag.text_changed.emit(mag.text)
    var copy := named("fanzine-text") as TextEdit
    copy.text = local("New season, first edition.","Новый сезон. Первый номер.")
    copy.text_changed.emit()
    if not await use("fanzine-print") or not await use("nav-culture"):return
    (named("workshop-tabs") as TabContainer).current_tab = 0
    for i in 5:await process_frame
    var label := named("design-name-input") as LineEdit
    label.text = local("Bankside","На берегу")
    label.text_changed.emit(label.text)
    if not await use("design-cut-cards") or not await use("design-save"):return
    var base := await snapshot()
    if not need(not base.has("GoodsRuns") and base.FanzineIssues.size()==1,"Wrong baseline"):return
    if OS.get_cmdline_user_args().has("--postcard"):
        await postcard_order()
        return
    if not await open_goods():return
    var proof := goods("sample")
    if not need(proof.get_meta("source")==gid(base.StandDesigns[0].Id) and proof.get_meta("revision")==1 and
        (goods("review") as Button).disabled,"Unapproved print allowed"):return
    if OS.get_cmdline_user_args().has("--member-order"):
        await member_order(base)
        return
    for flag in ["--shirt","--sticker","--badge"]:
        if OS.get_cmdline_user_args().has(flag):
            await stock_order(base,flag)
            return
    if OS.get_cmdline_user_args().has("--poster"):
        await poster_run(base)
        return
    if not await sheet_frame("00-card") or not await pick("kind",3):return
    if not need(goods("issue").visible and (goods("issue") as OptionButton).item_count==1 and
        proof.get_meta("mm")==Vector2i(148,210),"Wrong jacket or issue"):return
    if not await sheet_frame("01-cover"):return
    if OS.get_cmdline_user_args().has("--jacket"):
        await issue_order(base)
        return
    if not await pick("kind",2) or not await pick("size",1):return
    if not need(proof.get_meta("mm")==Vector2i(1550,190),"Wrong scarf size") or not await sheet_frame("02-scarf"):return
    if not await pick("kind",1) or not await pick("size",0) or not await pick("qty",2,true):return
    if not await tap_good("private",true) or not await pick("field",3):return
    if not need((goods("review") as Button).disabled,"Consent reused on changed proof"):return
    if not await tap_good("private") or not await tap_good("review",true):return
    if not need((goods("kind") as Button).disabled and "28" in (goods("commit") as Button).text,"Unbound quote"):return
    if not await sheet_frame("03-patch") or not await tap_good("back") or not await tap_good("close"):return
    if not need(base==await snapshot(),"Editing a proof charged or published it"):return
    if not await open_goods() or not await pick("kind",1) or not await pick("qty",2) or not await pick("field",3):return
    if not await tap_good("private") or not await tap_good("review") or not await tap_good("commit",true):return
    if not await sheet_frame("04-ordered") or not await tap_good("close"):return
    var paid := await snapshot()
    var job: Dictionary = paid.GoodsRuns[0]
    if not need(paid.FormatVersion>=58 and paid.GoodsRuns.size()==1 and job.Lots.size()==0 and
        paid.Transactions.size()==base.Transactions.size()+1 and paid.Transactions[-1].Amount==-28,"Wrong order or payment"):return
    if not await verify_edition(paid,0,0,"04-unmade"):return
    if not await use("design-align-right") or not await use("design-save") or not await use("campaign-advance-day"):return
    var progressed := await snapshot()
    if not need(progressed.GoodsRuns[0].Lots[0].Items.size()==3 and progressed.StandDesigns[0].Revisions.size()==2,
        "Expected three copies and a newer revision"):return
    if not await restore() or not await open_goods():return
    if not need(goods("sample").get_meta("revision")==1,"Current artwork overwrote stock"):return
    if not await sheet_frame("05-delivered") or not await tap_good("review"):return
    if not need("12" in (goods("commit") as Button).text,"Wrong unused stock return"):return
    if not await tap_good("commit",true) or not await sheet_frame("06-return") or not await tap_good("refund"):return
    var stopped := await snapshot()
    var record := named("archive-open-document")
    var refund: Dictionary = stopped.GoodsRuns[0].Stop
    if not need(refund.Returned==12 and stopped.Transactions[-1].Amount==12 and
        record.get_meta("history_id")==gid(refund.Record) and record.get_meta("paper_kind")=="workshop-goods","Missing refund receipt"):return
    if not await shot("07-receipt",named("archive-desk")) or not await use("archive-payment-"+gid(refund.Credit)):return
    if not await shot("08-cashbook",named("cashbook-receipt")) or not await use("ledger-open-record"):return
    if not need(record.get_meta("history_id")==gid(refund.Record),"Incorrect return to archive"):return
    if not await switch_member():return
    for i in 6:await process_frame
    if not await shot("09-member") or not await open_goods(true):return
    if not need(not goods("create").visible and not goods("receipt").is_visible_in_tree(),"Group controls leaked"):return
    if not await sheet_frame("10-counter") or not await tap_good("review") or not await tap_good("commit",true):return
    if not need(not goods("review").visible and not goods("commit").visible,"Can buy the same copy again"):return
    if not await sheet_frame("11-owned") or not await tap_good("close"):return
    var owner := await snapshot()
    var sale: Dictionary = owner.GoodsRuns[0].Sale
    if not need(sale.Price==4 and gid(sale.Item)==gid(progressed.GoodsRuns[0].Lots[0].Items[0]) and
        owner.Transactions.filter(func(t):return t.Id==sale.PersonalDebit and t.Amount==-4).size()==1 and
        owner.Transactions.filter(func(t):return t.Id==sale.GroupCredit and t.Amount==4).size()==1 and
        owner.GoodsRuns[0].Proof==job.Proof and owner.StandDesigns==progressed.StandDesigns,"Ownership, print or ledgers changed incorrectly"):return
    if not await activate(button("Load","Загрузить")):return
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    if not await open_goods(true) or not need(not goods("review").visible and
        gid(sale.Item).left(8) in (goods("items") as Label).text.to_lower(),"Lost collection on reload"):return
    if not await tap_good("close") or not await use("campaign-career-mode"):return
    if not await use("nav-culture") or not await verify_edition(owner,3,1,"12-edition"):return
    if not await open_goods() or not await tap_good("orders"):return
    if not await sheet_frame("12-stock") or not await tap_good("transfer"):return
    if not need(named("archive-open-document").get_meta("history_id")==gid(sale.Record),"Missing sale"):return
    if not await shot("13-transfer",named("archive-desk")):return
    print("GODOT LOCAL GOODS PASS ",root.size," ",local("EN","RU")," paid=28 delivered=3 returned=12 buyer=-4 group=+4 stock=2")
