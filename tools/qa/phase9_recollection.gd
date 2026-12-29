extends "phase8_platform_route.gd"

func exchange_page(fixture:String)->bool:
    for key in ["nav-world","world-open-exchange","exchange-open-register"]:
        if not await click(key,true):return false
    for i in 5:await process_frame
    var ledger:=platform_control("exchange-register") as ItemList
    if not check(ledger and ledger.item_count>=2 and not ledger.get_selected_items().is_empty(),"No exchange history"):return false
    ledger.grab_focus()
    for i in 3:await process_frame
    for n in ledger.item_count:
        if ledger.get_item_metadata(ledger.get_selected_items()[0])==fixture:return true
        await step(KEY_DOWN)
        for i in 4:await process_frame
    return check(false,"The return match was not reachable")

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var planned:="--invite" in flags
    var ordinary:="--standard" in flags
    var refusal:="--refuse" in flags
    var first:Dictionary=before.InternationalPrograms[0].Festival.Result
    var last:Dictionary=before.InternationalPrograms[-1]
    var source:String=first.Record.Value
    if not check(before.CurrentDate=="2029-07-01" and last.Kind==1 and first.State==0,"Invalid history"):return false
    if not await exchange_page(last.FixtureId):return false
    var roster:=platform_control("reunion-party") as Label
    if not check(roster and roster.get_meta("size")==2 and ("Mikhail" if planned else "Runa") in roster.text
        and not ("Runa" if planned else "Mikhail") in roster.text,"Incorrect or cross-party forecast"):return false
    if planned:
        var balance:=platform_control("reunion-cost") as Label
        var short:="--no-cash" in flags
        if not check(balance and balance.get_meta("affordable")!=short and
            (not short or choose("0.01","0,01") in balance.text),"Missing shortfall or balance"):return false
        var target:=platform_control("reunion-book") as Button
        if not check(target and target.disabled==short and "12" in target.text and not platform_control("festival-return")
            and platform_control("festival-book-StoryTable")!=null,"Missing choice or expired discount"):return false
        if not await capture_folio("01-terms.png",target):return false
        if short:
            if not check(await read_pointer_save()==before,"Disabled offer moved cash"):return false
            if not await capture_folio("02-short.png",balance):return false
            print("GODOT REUNION SHORT PASS ",balance.text)
            return true
        if not await click("festival-book-StoryTable" if ordinary else "reunion-book",true):return false
        var opened:=await read_pointer_save()
        var invitation:Dictionary=opened.InternationalPrograms[-1].Festival
        if not check(invitation.Fee==12 and invitation.ReturnVisit==null and invitation.Reply==null and invitation.Result==null and
            (opened.FormatVersion==198 if ordinary else opened.FormatVersion==323) and
            (invitation.get("Recollection")==null if ordinary else invitation.Recollection==first.Record) and
            opened.Transactions.size()==before.Transactions.size()+1 and
            opened.Transactions.any(func(t):return t.Id==invitation.Debit and t.Amount==-12 and t.Source==last.OrganizerId) and
            opened.MatchdayPlans==before.MatchdayPlans and opened.OrganizationRelationships==before.OrganizationRelationships,
            "Incorrect invoice or premature credit"):return false
        if "--exact" in flags and not check(opened.Organizations.any(func(o):return o.Id==last.OrganizerId and o.Cash==0),
            "Exact payment did not leave zero"):return false
        if not await reload_career() or not check(opened==await read_pointer_save(),"The booking changed on reload"):return false
        if not await exchange_page(last.FixtureId):return false
        if not check(not platform_control("reunion-book") and (platform_control("reunion-status")==null)==ordinary,
            "Second payment or plain invitation gained history"):return false
        if not await capture_folio("02-booked.png",platform_control("exchange-response" if ordinary else "reunion-status")):return false
        print("GODOT REUNION INVITE PASS ",ordinary," ",invitation.Debit)
        return true
    var letter:=platform_control("reunion-source")
    var status:=platform_control("reunion-status")
    var decision:="festival-decline" if refusal else "festival-accept"
    if not check(letter and status and letter.get_meta("source")==source and platform_control(decision),
        "No previous meeting or guest response"):return false
    if not await capture_folio("01-reply.png",platform_control(decision)):return false
    if not await click(decision,true):return false
    var signed:=await read_pointer_save()
    var written:Dictionary=signed.InternationalPrograms[-1].Festival
    if not check(written.Reply.Accepted!=refusal and written.Result==null and signed.Transactions==before.Transactions and
        signed.OrganizationRelationships==before.OrganizationRelationships and signed.MatchdayPlans==before.MatchdayPlans,
        "An answer spent money or claimed attendance"):return false
    if not await reload_career() or not check(signed==await read_pointer_save(),"The response changed on reload"):return false
    if not await click("campaign-advance-week",true):return false
    var final:=await read_pointer_save()
    for i in 9:
        if final.CurrentDate>="2029-07-09":break
        if not await click("campaign-advance-day",true):return false
        final=await read_pointer_save()
    var result:Dictionary=final.InternationalPrograms[-1].Festival.Result
    print("SPOKEN ",final.CurrentDate," ",result.State," ",result.Home," / ",result.Away)
    if not check(final.CurrentDate=="2029-07-09" and result.State==(1 if refusal else 0) and
        (result.Sources.is_empty() and result.Hosts.is_empty() and result.Guests.is_empty() if refusal else
        result.Sources==[first.Record] and result.Hosts==first.Hosts and result.Guests==first.Guests and
        result.Home==3 and result.Away==3) and
        final.Transactions.filter(func(t):return t.Category=="Supporter festival").size()==2,"False speaker or cost"):return false
    if not await reload_career() or not check(final==await read_pointer_save(),"The session changed on reload"):return false
    if not await exchange_page(last.FixtureId):return false
    var outcome:=platform_control("festival-result")
    status=platform_control("reunion-status")
    if not check(not platform_control("festival-previous") and not platform_control("festival-last-played")
        and not platform_control("reunion-party") and status and outcome and outcome.get_meta("state")==("Declined" if refusal else "Held") and
        (choose("No joint","не записали") if refusal else choose("Both groups","Обе группы")) in status.text,
        "Status contradicts the exchange outcome"):return false
    if not await capture_folio("02-result.png",outcome):return false
    if not await click("reunion-source",true):return false
    var proof:=platform_control("archive-open-document")
    if not check(proof!=null and proof.get_meta("history_id","")==source.replace("-",""),"Wrong 2026 meeting"):return false
    if not await capture_folio("03-first.png",proof):return false
    print("GODOT REUNION REPLY PASS ",refusal," ",result.Record.Value)
    return true
