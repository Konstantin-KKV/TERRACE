extends "phase9_week.gd"

func read_current()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var road:=flags.has("--road")
    var miss:=flags.has("--skip")
    var gap:=243 if flags.has("--gap") else 0
    var expected:="2026-08-21" if road else "2026-11-01"
    var due:="2026-08-24" if road else "2026-11-02"
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var last:Dictionary
    for attempt in 2:
        if attempt>0 and not await reload_career():return false
        if not await click("campaign-advance-decision",true):return false
        for frame in 9:await process_frame
        var hint:=platform_control("home-window") as Label
        var line:=(node("campaign-status") as Label).text
        var cook:=find_button("act-Housework",true)
        print("HOME SLOT ",line," ",hint.text if hint else "-")
        if not await capture("01-stop.png"):return false
        var view:=platform_control("campaign-scroll").get_global_rect()
        if not check(cook and not cook.disabled and hint and hint.has_focus() and
            view.encloses(hint.get_global_rect()) and view.encloses(cook.get_global_rect()) and
            hint.get_meta("saving")== (700 if road else 2000) and hint.get_meta("gap")==gap and
            choose("Last slot today","Сегодня последний срок") in hint.text and
            choose("Last day at home","Последний день дома") in line and
            (("2.43" in hint.text.replace(",",".")) if gap else (choose("bill covered","на счёт хватит") in hint.text)),
            "No visible action, wrong saving or projected gap"):return false
        var saved:=await read_current()
        if not check(saved.CurrentDate==expected and saved.PersonalCareer.Activities==before.PersonalCareer.Activities
            and (attempt==0 or last==saved),"Second review consumed a day or settled a choice"):return false
        last=saved
    if not miss:
        if not await click("act-Housework",true):return false
        var changed:=await read_current()
        var a:Dictionary=changed.PersonalCareer.Activities.back()
        if not check(a.Kind==4 and a.Hours==3 and a.On==expected and last.Transactions==changed.Transactions and
            not platform_control("home-window"),"Cook took cash, wrong time or stale calendar"):return false
        if not await reload_career() or not check(changed==await read_current(),"Housework lost on reload"):return false
    for i in (3 if road else 1):
        if not await click("campaign-advance-day",true):return false
    var after:=await read_current()
    var bills:Array=after.Transactions.filter(func(t):return t.Date==due and t.Category=="Personal: Household essentials")
    var cover:Array=after.Transactions.filter(func(t):return t.Date==due and t.Category=="Personal: Home help")
    var cost:=27.0 if miss else 20.0-gap/100.0
    if not check(after.CurrentDate==due and bills.size()==1 and abs(bills[0].Amount+cost)<0.001 and
        (cover.size()==1 and cover[0].Amount==-13 if miss else cover.is_empty()) and
        (not road or after.PersonalCareer.Trips.back().Result==0),"Payroll, receipts or attendance changed"):return false
    if not await capture("02-monday.png") or not await reload_career():return false
    print("GODOT HOME WINDOW PASS ",due," paid ",cost," gap ",gap," cover ",cover.size())
    return check(after==await read_current(),"Settlement repeated on reload")
