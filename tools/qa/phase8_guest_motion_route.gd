extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var seats:=2 if OS.get_cmdline_user_args().has("--pair") else 1
    var cost:=5 if seats==2 else 3
    var attend:=6 if seats==2 else 7
    var plans:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.OptionId=="away-charter" and p.Outcome==null)
    if not check(before.FormatVersion==149 and plans.size()==1 and abs(plans[0].Cost-460.78)<0.001,"Wrong charter"):return false
    var fid:String=plans[0].FixtureId
    if not await click("nav-matchday",true):return false
    var terms:=node("guest-review-terms") as Label
    if not check(terms!=null and terms.is_visible_in_tree() and choose("two paid","брони двух") in terms.text and
        terms.get_theme_color("font_color").get_luminance()>0.55 and choose("unsold","не купят") in terms.text and
        node("guest-review-1") is Button and node("guest-review-2") is Button and
        choose("waiting 2","в очереди 2") in node("guest-group-places").text,"No vote for the two waiting passengers"):return false
    if not await capture_folio("01-queue.png",terms):return false
    if not await click("guest-review-"+str(seats),true):return false
    var result:=node("guest-review-result") as Label
    if not check(result!=null and choose("required 4","нужно 4") in result.text and "21" in result.text and
        node("guest-review-1")==null,"Missing vote, date or duplicate petition"):return false
    if not await capture_folio("02-vote.png",result) or not await click("campaign-save-command",true):return false
    var paid:=read_slot()
    var sector:Dictionary=paid.GuestSectors.filter(func(o):return o.Match.Value==fid)[0]
    var fee:Array=paid.Transactions.filter(func(t):return t.Category=="Guest allocation petition")
    if not check(paid.FormatVersion==152 and sector.Petition.Requested==seats and sector.Petition.Answer==null and
        sector.Petition.Waiting==2 and sector.Petition.Ballot.size()==7 and sector.Orders[0].Guaranteed==5 and
        fee.size()==1 and fee[0].Amount==-cost and fee[0].Id==sector.Petition.Payment and paid.MatchdayPlans==before.MatchdayPlans,
        "Guest fee, signatures or ticket priority changed"):return false
    if not await reload_career() or not await click("campaign-advance-day",true) or not await click("nav-matchday",true):return false
    result=node("guest-review-result") as Label
    var message:=choose("cannot release","нет резерва") if seats==2 else choose("Host released 1","ещё одно место")
    if not check(result!=null and result.get_theme_color("font_color").get_luminance()>0.45 and message in result.text and node("guest-review-1")==null and node("guest-review-2")==null,
        "Missing club decision or duplicate fee opportunity"):return false
    if not await capture_folio("03-reply.png",result):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true) or not await reload_career():return false
    var finished:=read_slot()
    var outcome:Dictionary=finished.MatchdayPlans.filter(func(p):return p.Id==plans[0].Id)[0].Outcome
    var answer:Dictionary=finished.GuestSectors.filter(func(o):return o.Match.Value==fid)[0].Petition.Answer
    if not check(answer.On=="2026-07-21" and answer.Added==attend-6 and outcome.AttendeeIds.size()==attend and
        finished.Transactions.filter(func(t):return t.Category=="Guest allocation petition")==fee and
        finished.History.filter(func(h):return h.Type=="GuestPetitionAnswered").size()==1,"Ruling, payment or actual attendance lost"):return false
    if not await click("nav-records",true) or not await click("cashbook-archive-index",true):return false
    var search:=node("archive-search") as LineEdit
    search.text=message
    search.text_changed.emit(message)
    for frame in 5:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and message in detail.text,"Could not find the decision in the archive"):return false
    if not await capture_folio("04-archive.png",detail):return false
    var key:=str(fee[0].Id).replace("-","")
    if not await click("archive-payment-"+key,true):return false
    if not check(node("cashbook-receipt-title").text==choose("Guest allocation · filing fee","Гостевая квота · сбор за заявку") and
        node("ledger-open-paid-fixture").is_visible_in_tree() and message in node("cashbook-receipt-facts").text and
        not "Campinas" in node("cashbook-receipt-facts").text,"Lost the ticket office or duplicated the fixture on the payment"):return false
    if not await capture_folio("05-fee.png",node("cashbook-receipt")) or not await click("ledger-open-record",true):return false
    if not check(choose("required 4","нужно 4") in node("archive-selected-detail").text,
        "The payment did not open the original vote"):return false
    print("GODOT GUEST MOTION PASS ",choose("EN","RU")," ",root.size," requested=",seats," fee=",cost," inside=",attend," reload=2")
    return true
