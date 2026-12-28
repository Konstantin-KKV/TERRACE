extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var editions:={"Opening":[0,5,12],"DoubleRound":[1,11,13],"Break":[2,4,13],"International":[3,9,13],"Review":[4,8,14]}
    var args:=OS.get_cmdline_user_args()
    var edition:String=editions.keys().filter(func(k):return args.has("--"+k))[0]
    var expected:Array=editions[edition]
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    if not await click("community-crew-search",true):return false
    var ordinary:=platform_control("community-crew-pay") as Button
    var offer:=platform_control("community-sheet-pay") as Button
    var quote:=platform_control("community-crew-quote") as Label
    if not check(ordinary!=null and offer!=null and quote!=null and not offer.disabled,"Missing alternate terms"):return false
    var cash:float=offer.get_meta("cash")
    if not check(ordinary.get_meta("cash")-cash==expected[1] and offer.get_meta("edition")==edition,
        "Wrong calendar quote "+quote.text):return false
    if not check("+Истории" not in quote.text and "+Stories" not in quote.text,"Doubled plus sign"):return false
    if not await capture_folio("01-quote.png",offer):return false
    if not await click("community-sheet-pay",true):return false
    var signed:=await read_pointer_save()
    var meeting:Dictionary=signed.CommunityEvents.back()
    var sheet:Dictionary=meeting.Team.Jobs[0].Supplement
    if not check(signed.FormatVersion==275 and signed.Transactions.size()==before.Transactions.size()+3 and
        signed.Organizations.filter(func(o):return o.Id==signed.SelectedOrganizationId)[0].Cash==cash and
        sheet.Theme==expected[0] and not meeting.Team.Jobs[1].has("Supplement"),"Wrong debit or edition "+str(sheet)):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var closed:=await read_pointer_save()
    var finished:Dictionary=closed.CommunityEvents.back()
    if not check(finished.Id==meeting.Id and finished.Outcome.Result==1 and finished.Team==meeting.Team and
        finished.Outcome.Impact==expected[2],"Lost result "+str(finished.Outcome)):return false
    print("SHEET ",edition," cash=",cash," work=",finished.Outcome.Impact)
    if not await reload_career():return false
    if not check(closed==await read_pointer_save(),"Unexpected mutation"):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var index:=platform_control("community-event-archive") as ItemList
    if not check(index!=null and index.item_count>1 and index.is_item_selectable(1),"Missing event row"):return false
    index.select(1)
    index.item_selected.emit(1)
    for i in 6:await process_frame
    var report:=platform_control("crew-result-Artwork") as Label
    if not check(report!=null and platform_control("sheet-first")!=null,"Missing report"):return false
    if not await capture_folio("02-delivered.png",report):return false
    var second:=sheet.get("Second")!=null
    var key:String=(sheet.Second if second else sheet.First).Value
    if not await click("sheet-second" if second else "sheet-first",true):return false
    var rail:=platform_control("fixture-binding")
    if rail!=null:
        var selected:=rail.find_children("*","Button",true,false).filter(func(b):return b.button_pressed)
        if not check(selected.size()==1 and selected[0].get_meta("fixture_id","")==key.replace("-",""),
            "Wrong fixture in the selected tab"):return false
        var stage:=platform_control("matchday-stand-stage")
        if stage!=null and not check(stage.get_meta("fixture_id","")==key.replace("-",""),"Wrong stage"):return false
        return await capture_folio("03-date.png",selected[0])
    var paper:=platform_control("calendar-match-title")
    if not check(paper!=null and paper.get_meta("fixture_id","")==key,"Wrong calendar date"):return false
    return await capture_folio("03-date.png",paper)
