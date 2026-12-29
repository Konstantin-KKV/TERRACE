extends "phase8_platform_route.gd"

func save_book()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func roll()->bool:
    if platform_control("stand-active"):return true
    if not await click("nav-group",true):return false
    if not platform_control("stand-active") and not await click("council-open-roll",true):return false
    for i in 12:await process_frame
    return check(platform_control("stand-active")!=null,"Missing signed roll")

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var votes:=func(e):return e.Group.Value==owner
    var active:=func(data):return data.StandMinutes.filter(votes)
    var old:Array=active.call(before)
    var accepted:=not OS.get_cmdline_user_args().has("--no")
    var with_payment:=not before.has("VolunteerEvenings")
    if not await roll():return false
    var status:=platform_control("stand-active") as Label
    if not check(status.text.ends_with("3"),"Changed founding roll"):return false
    if with_payment:
        var terms:=platform_control("stand-invitation-terms") as Label
        if not check(terms and choose("Group cash","Касса группы") in terms.text,"Missing source of funds"):return false
        if not await capture_folio("01-terms.png",status):return false
        if not await click("stand-invitation-pay",true):return false
        for i in 10:await process_frame
    var paid:=await save_book()
    if not check(paid.FormatVersion==312 and paid.VolunteerEvenings.size()==1 and
        paid.Transactions.size()==before.Transactions.size()+(1 if with_payment else 0) and
        not platform_control("stand-invitation-pay") and active.call(paid)==old,"Double charge or mandate drift"):return false
    var invitation:Dictionary=paid.VolunteerEvenings[0]
    var evening:Dictionary=paid.CommunityEvents.filter(func(m):return m.Id==invitation.Meeting.Value)[0]
    if not check(invitation.get("Reply")==null and evening.Cost==35 and paid.Transactions.any(
        func(t):return t.Id==evening.TransactionId and t.Source==owner and t.Amount==-35),"Missing paid invitation"):return false
    if not await reload_career() or not await roll():return false
    var pending:=platform_control("stand-invitation-status") as Label
    if not check(pending and choose("No signature yet","Подписи пока нет") in pending.text,"Missing invitation after restart"):return false
    if not await capture_folio("02-booked.png",platform_control("stand-active")):return false
    var latest:=paid
    for i in 30:
        if latest.CurrentDate==evening.EventDate:break
        if not await click("campaign-advance-day",true):return false
        latest=await save_book()
    if not check(latest.CurrentDate==evening.EventDate and latest.VolunteerEvenings[0].Reply.Accepted==accepted and
        active.call(latest)==old and latest.Transactions.filter(func(t):return t.Id==evening.TransactionId).size()==1,
        "Incorrect voluntary outcome or repeated debit"):return false
    if not await reload_career() or not await roll():return false
    var answer:=platform_control("stand-invitation-status") as Label
    var expected:=choose("Signed up","Есть подпись") if accepted else choose("No signature.","Подписи нет.")
    if not check(answer and expected in answer.text and (platform_control("stand-active") as Label).text.ends_with("4" if accepted else "3")
        and not platform_control("stand-invitation-pay"),"Lost signature or altered hold"):return false
    if not await capture_folio("03-reply.png",platform_control("stand-active")):return false
    if not await click("stand-invitation-proof",true):return false
    for frame in 10:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail and detail.is_visible_in_tree() and expected in detail.text and "Ira Sianko" in detail.text and
        "Raman Malina" in detail.text and choose("Sponsor","Поручитель") in detail.text,"Missing names or wrong outcome in archive"):return false
    if not await capture_folio("04-record.png",detail):return false
    if not check(latest==await save_book(),"State changed reading the decision"):return false
    print("GODOT LATER VOLUNTEER PASS ",choose("EN","RU")," paid=",with_payment," signed=",accepted," on ",evening.EventDate)
    return true
