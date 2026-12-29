extends "phase8_programme_order.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var exact:="--exact" in flags
    var local:="--local" in flags
    var stable:="--stable" in flags
    var fallback:=not exact and not local
    var moved:=fallback and not stable
    var wanted:="2026-10-08" if moved else "2026-10-05"
    var group:String=before.SelectedOrganizationId
    if not check(before.CurrentDate=="2026-09-30","Wrong filing eve"):return false
    if not await page():return false
    var scope:=platform_control("community-programme-scale") as OptionButton
    var days:=platform_control("community-programme-days") as SpinBox
    if not check(scope and days and days.value==4,"Missing story scale or days"):return false
    scope.grab_focus()
    for i in 4:await process_frame
    await step(KEY_SPACE)
    var popup:=scope.get_popup()
    for i in 24:
        if popup.visible and popup.has_focus():break
        await process_frame
    if not check(popup.visible and popup.has_focus(),"No focused event scale"):return false
    if popup.get_focused_item()!=1:await step(KEY_DOWN)
    await step(KEY_ENTER)
    for i in 6:await process_frame
    if not check(scope.selected==1,"Open reading not selected"):return false
    days.get_line_edit().grab_focus()
    for i in 4:await process_frame
    days.get_line_edit().select_all()
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.unicode=53
        event.keycode=KEY_5
        event.pressed=down
        root.push_input(event,true)
        await process_frame
    print("READING DATE ",days.get_line_edit().text)
    await step(KEY_ENTER)
    for i in 8:await process_frame
    var risk:=platform_control("programme-filing-risk") as Label
    var later:=platform_control("programme-reserve") as Button
    if not check(days.value==5 and risk and "7" in risk.text and "4" in risk.text and later and
        "8" in later.text and not later.disabled,"No choice or warning for "+str(days.value)+" days"):return false
    if not await capture_folio("01-instruction.png",later):return false
    if not await click("programme-reserve" if fallback else ("programme-smaller" if local else "programme-delegate"),true):return false
    var issued:=await read_pointer_save()
    if not check(issued.Transactions==before.Transactions and issued.ProgrammeOrders.size()==1,"Early debit or repeated instruction"):return false
    var first:Dictionary=issued.ProgrammeOrders[0]
    if not check(first.Answer==null and first.AllowLocal==local and first.Day=="2026-10-05" and
        (first.get("Reserve")!=null)==fallback and (not fallback or first.Reserve.Day=="2026-10-08" and issued.FormatVersion==321),
        "Wrong permission"):return false
    if not await reload_career() or not check(issued==await read_pointer_save(),"The pending date changed on reopening"):return false
    if not await click("campaign-advance-day",true) or not await page():return false
    var note:=platform_control("programme-filing-result") as Label
    var reply:=platform_control("programme-answer") as Label
    var date:=platform_control("programme-event-date") as Label
    var lead:="6" if "--six" in flags else "7"
    if not check(note and reply and date and not platform_control("community-reading-bulletin") and ("8" if moved else "5") in date.text and
        (stable or lead in note.text) and (not moved or "→" in note.text) and
        (("35" if local else "52") in reply.text if not exact else choose("Filing closed","Срок подачи истёк") in reply.text),
        "Wrong filing response"):return false
    if not await capture_folio("02-reply.png",note):return false
    var final:=await read_pointer_save()
    var answer:Dictionary=final.ProgrammeOrders[0].Answer
    var events:Array=final.CommunityEvents.filter(func(m):return m.OrganizationId==group)
    var result:=4 if exact else (1 if local else (7 if moved else 0))
    if not check(int(answer.Reply)==result and events.size()==int(not exact) and
        (exact or events[0].EventDate==wanted and events[0].Cost==(35 if local else 52.5)
            and final.Transactions.filter(func(t):return t.Id==events[0].TransactionId).size()==1),
        "Wrong permission, price, day or duplicated transaction"):return false
    if not stable:
        if not await click("programme-ruling",true):return false
        var bulletin:=platform_control("civic-publication")
        var papers:Array=final.CivicLife.filter(func(e):return e.On=="2026-10-01")
        if not check(bulletin and papers.any(func(p):return p.Record.Value==bulletin.get_meta("source","")),
            "No dated source for the new limit"):return false
        if not await capture_folio("03-notice.png",bulletin):return false
    if not await reload_career() or not check(final==await read_pointer_save(),"The booking or charge changed after reloading"):return false
    print("GODOT FILING DATE PASS ",root.size," reply=",result," meetings=",events.size()," day=",wanted)
    return true
