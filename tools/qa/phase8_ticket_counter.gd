extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var person:String=before.PersonalCareer.CharacterId.Value
    var args:=OS.get_cmdline_user_args()
    var card:=args.has("--card")
    var join:=args.has("--join")
    var late:=args.has("--late")
    var served:=args.has("--served")
    var choice:="counter-card" if card else "counter-all"
    var expected:=2 if late else 0 if served or card else 1
    var price:=18.60 if join else 20.46
    if expected==0 and (join or not card):price-=3.72 if card else 1.86
    var plan:Dictionary=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.get("AdmissionVote")!=null)[0]
    var game:String=plan.FixtureId
    if not await click("nav-matchday",true):return false
    var old:=platform_control("home-price-response") as Label
    var action:=platform_control(choice) as Button
    if not check(action!=null and action.size.x>165 and action.size.y<112 and old!=null and
        old.text.contains(choose("Club declined","Клуб отказал")) and platform_control("counter-terms")!=null,
        "Missing refusal or counter-offer"):return false
    if not await capture_folio("01-choice.png",action) or not await click(choice,true):return false
    var signed:=await read_pointer_save()
    var vote:Dictionary=signed.MatchdayPlans.filter(func(p):return p.TransactionId==plan.TransactionId)[0].AdmissionVote
    var desk:Dictionary=vote.Meeting
    if not check(signed.FormatVersion==261 and signed.Transactions==before.Transactions and
        vote.Ballot==plan.AdmissionVote.Ballot and vote.Reply==plan.AdmissionVote.Reply and
        desk.Result==expected and desk.Order==plan.TransactionId and desk.Ask==int(card) and
        desk.Delegate.Value!=person and (desk.Drive!=null)==(served and not card),
        "Wrong answer, delegate or rewritten ballot"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    var result:=platform_control("counter-ruling") as Label
    if not check(result!=null and platform_control("counter-card")==null and platform_control("counter-all")==null and
        (platform_control("counter-proof")!=null)==(served and not card),"Repeat meeting or missing decision"):return false
    var text:=result.text
    if not await capture_folio("02-result.png",result) or not await click("counter-minutes",true):return false
    for frame in 9:await process_frame
    var minutes:=platform_control("archive-selected-detail") as Label
    if not check(minutes!=null and minutes.text.contains(text) and
        node("archive-payment-"+str(plan.TransactionId).replace("-",""))!=null,"Missing delegate or display payment"):return false
    if not await capture_folio("03-notes.png",minutes):return false
    if not await click("nav-matchday",true) or not await click("home-price-minutes",true):return false
    for frame in 7:await process_frame
    var initial:=platform_control("archive-selected-detail") as Label
    if not check(initial!=null and initial.text.contains(choose("Club declined","Клуб отказал")),
        "Meeting overwrote original refusal"):return false
    var old_text:=initial.text
    if served and not card:
        if not await click("nav-matchday",true) or not await click("counter-proof",true):return false
        for frame in 7:await process_frame
        var record:=platform_control("archive-selected-detail") as Label
        if not check(record!=null and record.text!=text and record.text!=old_text and not record.text.is_empty(),"Missing original drive"):return false
        if not await capture_folio("03a-drive.png",record):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-career-mode",true) or not await click("post-"+game,true):return false
    if not check((platform_control("home-price-published")!=null)==(expected==0),"Wrong public terms"):return false
    if join and not await click("home-book-join",true):return false
    var offer:=platform_control("trip-HomeTicket") as Button
    if not check(offer!=null,"No ticket offer"):return false
    if not await capture_folio("04-buy.png",platform_control("home-price-published") if expected==0 else offer) or not await click_button(offer):return false
    var bought:=await read_pointer_save()
    var sales:Array=bought.Transactions.filter(func(t):return t.Category=="Personal: Home ticket" and t.Source==person)
    if not check(sales.size()==1 and abs(sales[0].Amount+price)<0.001 and bought.PersonalCareer.Trips[0].TransactionId==sales[0].Id,
        "Wrong price "+str(sales)):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    if not check(end.History.filter(func(h):return h.Type=="HomePriceReply").size()==1 and
        end.History.filter(func(h):return h.Type=="HomeTicketMeeting").size()==1 and
        end.PassportStamps.filter(func(t):return t.CharacterId==person and t.FixtureId==game).size()==1 and
        end.Transactions.filter(func(t):return t.Category=="Personal: Home ticket" and t.Source==person)==sales,
        "Lost refusal, meeting, visit or duplicated payment"):return false
    print("GODOT TICKET COUNTER ",expected," ",price)
    return true
