extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var drop:=OS.get_cmdline_user_args().has("--drop")
    var basic:=OS.get_cmdline_user_args().has("--basic")
    var shift:="Dispatch" if drop else "Camera"
    var extra:=12 if drop else 8
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var which:=platform_control("community-programme-kind") as OptionButton
    if not check(which!=null,"Missing programme"):return false
    if drop:
        which.select(1)
        which.item_selected.emit(1)
    if not await click("community-crew-search",true):return false
    var ordinary:=platform_control("community-crew-pay") as Button
    var offer:=platform_control("community-appeal-pay") as Button
    var quote:=platform_control("community-crew-quote") as Label
    if not check(ordinary!=null and offer!=null and quote!=null and not offer.disabled,"Missing alternate terms"):return false
    var files:int=offer.get_meta("seasons")
    if not check(files>=1 and files<=3,"Season count is outside the archive"):return false
    extra+=(files-1)*(3 if drop else 2)
    var cost:float=ordinary.get_meta("cash")-offer.get_meta("cash")
    var cash:float=ordinary.get_meta("cash") if basic else offer.get_meta("cash")
    if not check(cost==extra and (choose("Relegation","вылета") if drop else choose("Promotion","повышению")) in quote.text,
        "Wrong source or ledger quote "+quote.text):return false
    if not await capture_folio("01-terms.png",quote):return false
    if not await click("community-crew-pay" if basic else "community-appeal-pay",true):return false
    var signed:=await read_pointer_save()
    var meeting:Dictionary=signed.CommunityEvents.back()
    var orders:Array=meeting.Team.Jobs.filter(func(j):return j.has("Appeal"))
    if not check(signed.Transactions.size()==before.Transactions.size()+3 and
        signed.Organizations.filter(func(o):return o.Id==signed.SelectedOrganizationId)[0].Cash==cash and
        orders.size()==(0 if basic else 1),"Wrong debit or duplicate request"):return false
    if not basic and not check(orders[0].Appeal.Promoted!=drop,"Incorrect movement"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var closed:=await read_pointer_save()
    var finished:Dictionary=closed.CommunityEvents.back()
    if not check(finished.Id==meeting.Id and finished.Outcome.Result==1 and finished.Team==meeting.Team,"Lost result"):return false
    print("REQUEST ",shift," standard=",basic," cash=",cash," work=",finished.Outcome.Impact)
    if not await reload_career():return false
    var state:=await read_pointer_save()
    if not check(closed==state,"Unexpected mutation"):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var index:=platform_control("community-event-archive") as ItemList
    if not check(index.item_count>1 and index.is_item_selectable(1),"Missing event row"):return false
    index.select(1)
    index.item_selected.emit(1)
    for i in 6:await process_frame
    var report:=platform_control("crew-result-"+shift) as Label
    if not check(report!=null,"Missing report"):return false
    if not await capture_folio("02-result.png",report):return false
    if basic:return check(platform_control("appeal-ruling")==null,"Ordinary job linked to an appeal")
    if not await click("appeal-previous" if drop else "appeal-ruling",true):return false
    var paper:=platform_control("archive-open-document")
    var source:Dictionary=orders[0].Appeal.PriorShift if drop else orders[0].Appeal.Decision
    if not check(paper!=null and str(paper.get_meta("history_id",""))==str(source.Value).replace("-",""),"Wrong historical source"):return false
    return await capture_folio("03-source.png",paper)
