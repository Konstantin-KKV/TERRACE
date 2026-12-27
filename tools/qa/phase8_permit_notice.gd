extends "phase73_balance_route.gd"

func offers()->bool:
    if node("coast-visit")!=null and node("coast-visit").is_visible_in_tree():return true
    return await click("nav-world",true) and await click("world-open-exchange",true)

func capacity(before:Dictionary)->bool:
    if not await offers():return false
    if not check(node("visit-place").text==choose("Northport, Norhaven","Нортпорт, Норхейвен") and
        node("host-place").text==choose("Moscow, Russia","Москва, Россия"),"Wrong cities or locale"):return false
    var notice:Dictionary=before.CoastAgreements[-1]
    var expected:String=notice.Record.Value.replace("-","")
    var label:=node("coast-travel-deadline") as Label
    if not check(label!=null and label.get_meta("deadline")=="2026-10-06" and label.get_meta("days")==5 and
        node("coast-permit-source").get_meta("source")==expected,"Wrong deadline for the published permit"):return false
    if not await capture_folio("01-deadline.png",label):return false
    if "--paper" in OS.get_cmdline_user_args():
        if not await click("coast-permit-source",true):return false
        var doc:=node("archive-open-document")
        if not check(doc!=null and doc.get_meta("history_id","")==expected,"Not the announced entry terms"):return false
        if not await capture_folio("02-notice.png",doc) or not check(before==await read_pointer_save(),"Reading cost money"):return false
        print("GODOT PERMIT SOURCE PASS ",choose("EN","RU"))
        return true
    if not await click("coast-visit",true):return false
    var agreement:=await read_pointer_save()
    if not check(agreement.InternationalPrograms.size()==1 and agreement.InternationalPrograms[0].Cost==60,
        "An announced requirement repriced a current invitation"):return false
    var late:bool="--late" in OS.get_cmdline_user_args()
    for i in (6 if late else 5):
        if not await click("campaign-advance-day",true):return false
    if not await offers():return false
    if late:
        var explain:=node("coast-unconfirmed")
        if not check(explain!=null and explain.is_visible_in_tree(),"Late crossing still being offered"):return false
        if not await capture_folio("02-late.png",explain):return false
    else:
        var link:=node("coast-travel-due") as Button
        if not check(link!=null and link.get_meta("source")==expected and
            choose("Last day","Сегодня") in link.text,"Lost the deadline after paying for an invitation"):return false
        if not await capture_folio("02-last-day.png",link) or not await click("coast-travel-due",true):return false
        if not await click("travel-preview-international-rail",true) or not await click("travel-focus-fare",true):return false
        if not await capture_folio("02-rail.png",node("matchday-book-in-details-international-rail")):return false
        if not await click("matchday-book-in-details-international-rail",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var paid:=read_slot()
    var programme:Dictionary=paid.InternationalPrograms[0]
    var orders:Array=paid.MatchdayPlans.filter(func(p):return p.FixtureId==programme.FixtureId)
    if not check(paid.CurrentDate==("2026-10-07" if late else "2026-10-06") and
        programme.Cost==60 and (orders.is_empty() if late else orders.size()==1 and orders[0].Cost==200),"Wrong saved crossing cost"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    var arrived:=await read_pointer_save()
    var result:Dictionary=arrived.InternationalPrograms[0].Outcome
    if not check(result.Participants.size()==(0 if late else 2) and arrived.CoastAgreements==before.CoastAgreements,
        "Wrong turnout or changed prior agreement"):return false
    print("GODOT PERMIT TRAVEL PASS ",choose("EN","RU")," late=",late," participants=",result.Participants.size())
    return true
