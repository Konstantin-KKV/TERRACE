extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var credential:=flags.has("--register")
    var miss:=flags.has("--decline")
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var first:Dictionary=before.PersonalCareer.Trips[0]
    var owner:String=before.PersonalCareer.CharacterId.Value
    var game:String=first.FixtureId.Value
    var price:=13 if first.Cost==0 else int(first.Cost)
    var stopped:=before
    for loaded in [false,true]:
        if loaded and not await reload_career():return false
        if not await click("campaign-advance-decision",true):return false
        for i in 12:await process_frame
        var state:=node("campaign-status") as Label
        var terms:=platform_control("home-access-changed") as Label
        var receipt:=platform_control("ticket-return-terms") as Label
        print("HOME STOP ",state.text," ",terms.text if terms else "-"," ",terms.get_global_rect() if terms else "-")
        if not await capture("01-stop.png"):return false
        var viewport:=platform_control("campaign-scroll").get_global_rect()
        for key in ["home-access-changed","ticket-return","fan-id"]:
            var control:=platform_control(key)
            if not check(control and viewport.encloses(control.get_global_rect()),"Clipped choice "+key):return false
        if not check(node("campaign-advance-decision").get_meta("stop_reason","")=="HomeAccess" and
            choose("Fan ID or refund","Fan ID или возврат") in state.text and str(price) in state.text and
            terms and terms.has_focus() and "04.07.2026" in terms.text and choose("9 Jul","9 июля") in terms.text and
            root.get_visible_rect().encloses(terms.get_global_rect()) and receipt and str(price) in receipt.text,
            "Wrong amount, stop, date or notice focus"):return false
        var saved:=await read_pointer_save()
        if not check(saved.CurrentDate=="2026-07-09" and saved.PersonalCareer.Trips==before.PersonalCareer.Trips and
            (not loaded or stopped==saved),"Wrong cutoff or changed booking on reload"):return false
        stopped=saved
    if not await click("ticket-return",true) or not await click("ticket-return-keep",true):return false
    if not check(stopped==await read_pointer_save(),"Backing out changed the booking"):return false
    if credential:
        if not await click("fan-id",true):return false
    elif not miss:
        if not await click("ticket-return",true) or not await click("ticket-return-confirm",true):return false
    var acted:=await read_pointer_save()
    var category:="Personal: Fan ID registration" if credential else "Personal: Ticket refund"
    var payments:Array=acted.Transactions.filter(func(t):return t.Category==category)
    if not check((acted==stopped if miss else payments.size()==1 and payments[0].Amount==(-8 if credential else price)
        and acted.Transactions.size()==stopped.Transactions.size()+1),"Wrong transaction"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check((platform_control("home-access-changed")!=null)==miss,"Stale refund notice"):return false
    if not await capture_folio("02-choice.png",platform_control("career-fixture-page")):return false
    # A returned booking no longer has a match result to wait for.
    if not await click("campaign-advance-decision" if credential else "campaign-advance-day",true):return false
    var result:=await read_pointer_save()
    var scans:Array=result.PassportStamps.filter(func(s):return s.FixtureId==game and s.CharacterId==owner)
    print("HOME RESULT ",result.CurrentDate," stamps=",scans.size()," ticket=",result.PersonalCareer.Trips[0].Result)
    if not check(result.CurrentDate=="2026-07-10" and scans.size()==int(credential) and
        result.Transactions.filter(func(t):return t.Category==category)==payments and
        result.PersonalCareer.Trips[0].Result!=null,"Missing settlement, extra credit, false stamp or stale stop"):return false
    if not await reload_career() or not check(result==await read_pointer_save(),"Changed after match reload"):return false
    print("GODOT HOME CLOCK PASS ",price," registered=",credential," deliberate miss=",miss)
    return true
