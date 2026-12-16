extends "phase8_workshop_projects_route.gd"

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    if not await use("nav-culture"):return
    var label := named("design-name-input") as LineEdit
    label.text=local("North Bank","Северная трибуна")
    label.text_changed.emit(label.text)
    if not await use("design-cut-cards") or not await use("design-save"):return
    var before:=await snapshot()
    if not need(not before.has("SectionPrints"),"Empty ledger upgraded the campaign"):return
    if not await open_file() or not await tap_good("project-sections",true):return
    var games:=named("project-section-event") as OptionButton
    if not need(games.item_count>=4,"Missing section offers"):return
    if not await pick("project-section-event",1,true):return
    if not need((named("project-section-pay") as Button).disabled and
        (named("project-section-reason") as Label).text==local("Football has priority that day.","День уже отдан футболу."),"Football clash ignored"):return
    if not await spread("01-football") or not await pick("project-section-event",0):return
    if not await spread("02-terms") or not await tap_good("project-section-pay",true):return
    if not need((named("project-section-record") as Label).text==local("Paid · awaiting setup","Оплачено · ждём игры"),"No receipt"):return
    var menu:=named("project-section-event") as OptionButton
    var which:=-1
    for i in menu.item_count:
        if local("Handball","Гандбол") in menu.get_item_text(i):which=i
    if not need(which>=0,"No second hall") or not await pick("project-section-event",which,true):return
    if not await spread("03-second") or not await tap_good("project-section-pay",true):return
    if not await tap_good("project-back"):return
    var both:=await snapshot()
    if not need(both.SectionPrints.size()==2 and both.SectionPrints[0].Artwork==both.SectionPrints[1].Artwork and
        both.SectionPrints[0].Game!=both.SectionPrints[1].Game,"Not the same edition in two different halls"):return
    if not await use("nav-records") or not await use("read-honours"):return
    if not need(local("shown 0","показов 0") in (named("hall-year-totals") as Label).text,
        "An invoice became a performance"):return
    if not await shot("04-invoices"):return
    for i in 4:
        if not await use("campaign-advance-week"):return
    var done:=await snapshot()
    if not need(done.SectionPrints[0].Result==0 and done.SectionPrints[1].Result==0 and
        done.Transactions.filter(func(t):return t.Category=="Section display").size()==2,"Unperformed pair"):return
    if not await restore() or not await use("nav-records") or not await use("read-honours"):return
    var credit:=named("hall-year-detail") as Label
    if not need(credit!=null and credit.is_visible_in_tree() and local("Two halls","Два зала") in credit.text and
        "r1" in credit.text and credit.get_meta("society","")=="north-society" and
        credit.get_meta("section","")=="north-seven" and (named("hall-year-list") as OptionButton).item_count==4,
        "Wrong citation "+str(credit.text if credit else "none")):return
    var history:String=credit.get_meta("source")
    var curl:=named("paper-curl")
    for frame in 60:
        if curl==null or not curl.visible:break
        await process_frame
    if not need(named("hall-credit-art")!=null and named("hall-citation-Volleyball")!=null and
        named("hall-citation-Handball")!=null and (curl==null or not curl.visible),"Missing historical print proof"):return
    if not await shot("05-citation") or not await use("hall-year-record"):return
    if not need(named("archive-open-document").get_meta("history_id","")==history and
        local("Displayed in the hall","Показ в зале состоялся") in (named("archive-selected-detail") as Label).text,
        "Wrong source file"):return
    if not await shot("06-source"):return
    if not await use("nav-culture") or not await open_file() or not await tap_good("project-sections",true):return
    menu=named("project-section-event") as OptionButton
    which=-1
    for i in menu.item_count:
        if local("Handball","Гандбол") in menu.get_item_text(i) and local("Paid","Оплачено") not in menu.get_item_text(i):which=i
    if not need(which>=0,"No return fixture") or not await pick("project-section-event",which,true):return
    if not need(local("Two halls","Два зала") in (named("project-section-reason") as Label).text,
        "No previous crew credit for return visit"):return
    if not await spread("07-return") or not await tap_good("project-back"):return
    if not need(done==await snapshot(),"Quote changed the campaign"):return
    print("GODOT HALL PASS ",root.size," ",local("EN","RU")," paid=2 shown=2 honours=1 repeat=1 archive=1 reload=1")
