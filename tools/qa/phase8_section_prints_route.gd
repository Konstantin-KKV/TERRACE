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
    var paused:=OS.get_cmdline_user_args().has("--pause-sections")
    if paused:
        if not await tap_good("project-section-mode",true):return
        games=named("project-section-event") as OptionButton
        if not need(games.item_count==1 and named("project-section-paused")!=null and
            named("project-section-pay")==null,"Only the existing paid order should remain"):return
    if not await spread("03-paid") or not await tap_good("project-back"):return
    var paid:=await snapshot()
    if not need(paid.FormatVersion>=76 and paid.SectionPrints.size()==1 and paid.SectionPrints[0].Revision==1 and
        not paid.SectionPrints[0].has("Result") and paid.Transactions.size()==before.Transactions.size()+1 and
        paid.Transactions[-1].Category=="Section display" and paid.Transactions[-1].Amount==-(paid.SectionPrints[0].Cells+paid.SectionPrints[0].Ticket),
        "The order did not settle once against this edition"):return
    if paused and not need(paid.FormatVersion==101 and paid.SectionsPausedOn==paid.CurrentDate,"Pause was lost"):return
    if not await restore() or not await use("campaign-advance-week"):return
    var shown:=await snapshot()
    if not need(shown.SectionPrints[0].has("Result") and shown.Transactions.filter(func(t):return t.Category=="Section display").size()==1,"Duplicate debit or missing display"):return
    if not await restore() or not await use("nav-culture") or not await open_file() or not await tap_good("project-sections"):return
    games=named("project-section-event") as OptionButton
    if paused:
        if not need(games.item_count==1 and named("project-section-paused")!=null,"Missing paused order"):return
        print("GODOT GROUP PAUSE PASS ",root.size," ",local("EN","RU")," paid=1 pending=0 offers=0")
    elif not await pick("project-section-event",games.item_count-1,true):return
    if not need((named("project-section-record") as Label).text==local("Displayed in the hall","Показ в зале состоялся"),"Paid display missing on reload"):return
    if not await spread("04-outcome") or not await tap_good("project-back"):return
    if not need(shown==await snapshot(),"Reload changed campaign"):return
    if not await use("nav-records") or not await use("cashbook-archive-index"):return
    var field:=named("archive-search") as LineEdit
    field.text=local("Displayed in the hall","Показ в зале состоялся")
    field.text_changed.emit(field.text)
    for i in 4:await process_frame
    if not need(field.text in (named("archive-selected-detail") as Label).text,"Missing translated report"):return
    var payment_key:=str(paid.Transactions[-1].Id).replace("-","")
    if not await use("archive-payment-"+payment_key):return
    if not need((named("cashbook-receipt-title") as Label).text==local("Section order","Заказ для секции") and
        "r1" in (named("cashbook-receipt-facts") as Label).text,"Receipt lost its original edition"):return
    if not await shot("05-ledger",named("cashbook-receipt")) or not await use("ledger-open-record"):return
    if not need(local("Paid 16","Оплачено 16") in (named("archive-selected-detail") as Label).text,"Cashbook did not lead back to the exact order"):return
    print("GODOT SECTION PRINT PASS ",root.size," ",local("EN","RU")," football=blocked paid=",-paid.Transactions[-1].Amount," revision=1 shown=1 reload=2 ledger=linked")
