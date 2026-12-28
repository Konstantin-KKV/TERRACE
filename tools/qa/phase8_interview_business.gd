extends "phase8_platform_route.gd"

func minutes_view(stage:String)->bool:
    if not await click("nav-group",true) or not await click("read-minutes",true):return false
    var folder:=platform_control("interview-file")
    var label:=platform_control("interview-terms") as Label
    return check(folder!=null and folder.get_meta("stage","")==stage and label!=null and
        "Mikhail Orlov" in label.text and "2026" in label.text,"Wrong author, window or decision "+stage)

func opened(ref:String)->bool:
    var link:=platform_control("archive-open-document")
    return check(link!=null and str(link.get_meta("history_id","")).replace("-","")==ref.replace("-",""),"Wrong signed record")

func capacity(before:Dictionary)->bool:
    var outcome:String=OS.get_cmdline_user_args()[-1]
    var missed:=outcome=="Missed"
    var funded:=missed or outcome=="Delivered"
    if not await minutes_view("AwaitingCrew" if missed else "Open"):return false
    if not await capture_folio("01-agenda.png",platform_control("interview-file")):return false
    if not missed:
        if not await click("interview-vote",true):return false
        if not await click("recording-call-2" if outcome=="Declined" else "recording-call-1",true):return false
    var paid:=await read_pointer_save()
    var night:Dictionary=paid.CommunityEvents[0]
    var terms:Dictionary=night.Team.Recording
    var minutes:String=paid.History.filter(func(h):return h.Type=="StoryRecordingBallot")[0].Id
    if not check(terms.On==before.CurrentDate and (terms.Payment!=null)==funded and
        paid.Transactions.size()==before.Transactions.size()+int(funded and not missed) and
        (not funded or paid.Transactions.filter(func(t):return t.Id==terms.Payment and t.Amount==-8).size()==1),
        "Payment does not follow vote"):return false
    if not await reload_career() or not await minutes_view("AwaitingCrew" if funded else outcome):return false
    if not check(platform_control("interview-vote")==null and platform_control("interview-delivery")==null and
        (platform_control("interview-receipt")!=null)==funded,"Voting replay or premature delivery"):return false
    if not await capture_folio("02-filed.png",platform_control("interview-file")):return false
    if not await click("campaign-advance-day",true):return false
    var done:=await read_pointer_save()
    if not check(done.CommunityEvents[0].Outcome!=null and done.CommunityEvents[0].Team.Recording==terms and
        done.History.filter(func(h):return h.Type=="StoryRecordingResult").size()==int(funded),"Missing event or altered terms"):return false
    if not await reload_career() or not await minutes_view(outcome):return false
    if not await capture_folio("03-final.png",platform_control("interview-file")):return false
    if funded:
        var status:=platform_control("interview-status") as Label
        if not check(status!=null and ("0/1" if missed else "1/1") in status.text,"Missed work counted"):return false
        var report:String=done.History.filter(func(h):return h.Type=="StoryRecordingResult")[0].Id
        if not await click("interview-delivery",true) or not opened(report):return false
        if not await minutes_view(outcome) or not await click("interview-receipt",true):return false
        var bill:=platform_control("cashbook-receipt")
        if not check(bill!=null and bill.get_meta("receipt_kind","")=="interviews" and
            bill.get_meta("transaction_id","")==str(terms.Payment).replace("-",""),"Wrong or missing receipt"):return false
        if not await capture_folio("04-receipt.png",bill) or not await click("ledger-open-record",true):return false
    else:
        if not check(platform_control("interview-delivery")==null,"Refusal became an assignment"):return false
        if not await click("interview-minutes",true):return false
    if not opened(minutes):return false
    print("GODOT INTERVIEW BUSINESS PASS ",choose("EN","RU")," ",outcome," minutes=",minutes)
    return await capture_folio("05-minutes.png",platform_control("archive-open-document"))
