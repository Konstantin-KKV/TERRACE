extends "phase8_followup_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var args:=OS.get_cmdline_user_args()
    var renewed:=args.has("--renew")
    var takeover:=args.has("--takeover")
    var option:Dictionary=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.OptionId=="home-banner" and p.Outcome==null)[0]
    var game:String=option.FixtureId
    if not await read_show(game):return false
    var info:=platform_control("price-proof" if renewed else "price-renewal-hint") as Label
    if not check(info!=null and info.size.x>130 and info.size.y<410 and
        (platform_control("price-drive-draft")==null)==renewed,"No prior season explanation"):return false
    var words:=info.text
    if not await capture_folio("01-terms.png",info):return false
    if not renewed:
        if not await click("price-drive-draft",true):return false
        if not check(platform_control("food-call-desk")!=null,"Missing food drive planner"):return false
        if not await read_show(game):return false
    if not await click("home-price-6",true) or not await click("campaign-save-command",true):return false
    var voted:=read_slot()
    var filed:Dictionary=voted.MatchdayPlans.filter(func(p):return p.FixtureId==game and p.OrganizationId==owner)[0].AdmissionVote
    if not check(filed.Reduction==6 and filed.Reply==null and filed.Previous==null and
        (filed.get("Partnership")!=null)==renewed and voted.Transactions==before.Transactions,
        "Wrong evidence or extra charge"):return false
    if not await reload_career() or not await click("campaign-advance-day",true) or not await read_show(game):return false
    var answer:=platform_control("home-price-response") as Label
    var reply:=choose("Club agreed","Клуб согласился") if renewed else choose("Club declined","Клуб отказал")
    if not check(answer!=null and reply in answer.text,"Incorrect ruling"):return false
    if not await capture_folio("02-reply.png",answer) or not await click("home-price-minutes",true):return false
    for frame in 6:await process_frame
    var letter:=platform_control("archive-selected-detail") as Label
    if not check(letter!=null and reply in letter.text and (not renewed or words in letter.text) and
        (platform_control("price-earlier")!=null)==renewed and (platform_control("price-first")!=null)==renewed and
        (platform_control("price-second")!=null)==renewed and (platform_control("price-owner")!=null)==(renewed and takeover),
        "Source records missing or leaked"):return false
    if not await capture_folio("03-sources.png",letter):return false
    if renewed:
        if not await click("price-owner" if takeover else "price-second",true):return false
        for frame in 5:await process_frame
        var doc:=node("archive-open-document") as Control
        var key:String=filed.Partnership.Transfer.Value if takeover else filed.Partnership.Renewal.Value
        if not check(doc.get_meta("history_id","")==key.replace("-",""),"Source opened a different record"):return false
    if not takeover:
        if not await click("campaign-career-mode",true) or not await click("post-"+game,true):return false
        var terms:=platform_control("home-price-published") as Label
        if not check((terms!=null)==renewed and (terms==null or not words in terms.text),"Private evidence in a public quote"):return false
        var ticket:=platform_control("trip-HomeTicket") as Button
        if not check(ticket!=null,"Cannot buy the ticket"):return false
        if not await capture_folio("04-buy.png",ticket) or not await click_button(ticket):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var state:=read_slot()
    if not takeover:
        var trips:Array=state.PersonalCareer.Trips.filter(func(t):return t.FixtureId.Value==game)
        if not check(trips.size()==1 and abs(trips[0].Cost-(14.88 if renewed else 20.46))<0.001,"Price not charged"):return false
    return check(state.History.filter(func(h):return h.Type=="HomePriceReply").size()==2,"Earlier reply lost or duplicated")
