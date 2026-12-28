extends "phase8_followup_route.gd"

func capacity(before:Dictionary)->bool:
    var cut:=OS.get_cmdline_user_args().has("--cut")
    var owner:String=before.SelectedOrganizationId
    var source:Dictionary=before.Organizations.filter(func(o):return o.Id==owner)[0]
    var peer:Dictionary=before.Organizations.filter(func(o):return o.Id!=owner and o.ClubId==source.ClubId)[0]
    var order:Dictionary=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.Outcome==null and p.get("AdmissionVote")!=null)[0]
    var game:String=order.FixtureId
    if not await read_show(game):return false
    var forecast:=platform_control("matchday-form") as Label
    if not check(forecast!=null and forecast.size.x>150 and forecast.size.y<230 and "Fan ID" in forecast.text and
        forecast.get_meta("public_cut")== (6 if cut else 0),"Missing price and access forecast"):return false
    if not await capture_folio("01-forecast.png",forecast):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    var paid:=read_slot()
    var ids:Array=paid.ClubTransitions[0].Credentials.filter(func(c):return c.get("TrialMatch")!=null and c.TrialMatch.Value==game)
    var plans:Array=paid.MatchdayPlans.filter(func(p):return p.FixtureId==game and p.OrganizationId==peer.Id)
    var bills:Array=paid.Transactions.filter(func(t):return t.Source==peer.Id and t.Date==paid.CurrentDate and t.Category=="Fan ID registration")
    if not check(ids.size()==(1 if cut else 0) and plans.size()==ids.size() and bills.size()==ids.size(),
        "Wrong delegation, booking or fee"):return false
    if cut and not check(ids[0].SponsorId.Value==peer.Id and bills[0].Amount==-8 and paid.FormatVersion==264,
        "Wrong payer, cost or format"):return false
    if not await reload_career() or not await click("nav-overview",true) or not select_group(peer.Name):return false
    for frame in 7:await process_frame
    if not await read_show(game):return false
    var label:=platform_control("trial-delegate") as Label
    if not check((label!=null)==cut and platform_control("home-price-minutes")==null and platform_control("price-proof")==null,
        "Missing own receipt or another group's testimony exposed"):return false
    if cut:
        if not check(label.text.contains("8") and label.size.y<200,"Missing actual registration fee"):return false
        if not await capture_folio("02-confirm.png",label) or not await click("trial-receipt",true):return false
        var receipt:=platform_control("cashbook-receipt")
        if not check(receipt!=null and receipt.get_meta("transaction_id","")==str(bills[0].Id).replace("-",""),
            "Registration link leads to the wrong receipt"):return false
        if not await capture_folio("03-payment.png",receipt):return false
        if not await click("cashbook-related-payment",true):return false
        if not check(receipt.get_meta("transaction_id","")==str(plans[0].TransactionId).replace("-",""),
            "Not the corresponding match preparation"):return false
        if not await click("cashbook-related-payment",true) or not await click("ledger-open-paid-fixture",true):return false
        if not check(platform_control("trial-delegate")!=null,"Missing return to this match"):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true) or not await reload_career():return false
    var settled:=read_slot()
    var played:Array=settled.MatchdayPlans.filter(func(p):return p.FixtureId==game and p.OrganizationId==peer.Id)
    if not check(played.size()==ids.size() and (not cut or ids[0].CharacterId.Value in played[0].Outcome.AttendeeIds) and
        settled.ClubTransitions[0].Credentials==paid.ClubTransitions[0].Credentials,"No entry or double charge"):return false
    if not await read_show(game):return false
    var old:=platform_control("matchday-form") as Label
    if not check(old!=null and old.get_meta("public_cut")== (6 if cut else 0),"Rewritten forecast"):return false
    return await capture_folio("04-stand.png",old)
