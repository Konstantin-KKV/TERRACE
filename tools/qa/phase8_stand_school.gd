extends "phase8_stand_intro.gd"

func register_page()->bool:
    if not await click("nav-group",true):return false
    var book:=node("group-register") as FoldableContainer
    book.folded=false
    for frame in 4:await process_frame
    return await click("group-register-page-0",true)

func contribution(before:Dictionary)->bool:
    if not await click("read-membership",true) or not await show_stand("North Stand Collective"):return false
    var public_goal:=platform_control("career-school") as Label
    if not check(public_goal!=null and choose("Year goal","Цель на год") in public_goal.text and
        not "Orlov" in public_goal.text and not "Karimova" in public_goal.text and
        platform_control("school-choose")==null,"Guest can see the roster or set the goal"):return false
    if not await capture_folio("01-public.png",public_goal):return false
    if not await show_stand("Railway Terrace Group") or not check(platform_control("career-school")==null,
        "Another club group acquired the same training project"):return false
    return check(before==await read_pointer_save(),"Looking at goals changed the career")

func capacity(before:Dictionary)->bool:
    var begin:=OS.get_cmdline_user_args().has("--start")
    var early:=OS.get_cmdline_user_args().has("--early")
    if not await register_page():return false
    if begin:
        var terms:=platform_control("school-terms") as Label
        if not check(terms!=null and "Karimova" in terms.text and "Orlov" in terms.text,
            "Missing actual shift and learner"):return false
        if not await capture_folio("01-pair.png",terms) or not await click("school-choose",true):return false
        var signed_goal:=await read_pointer_save()
        if not check(signed_goal.StandSchools.size()==1 and int(signed_goal.FormatVersion)==270 and
            signed_goal.Transactions==before.Transactions and platform_control("school-choose")==null,
            "Signing created a fee or another simultaneous goal"):return false
        if not await reload_career() or not await register_page():return false
        var notice:=platform_control("register-school") as Label
        if not check(notice!=null and "Karimova" in notice.text and "2027" in notice.text and
            signed_goal==await read_pointer_save(),"The terms did not persist"):return false
        return await capture_folio("02-signed.png",notice)
    if not await click("campaign-advance-day",true) or not await register_page():return false
    var report:=platform_control("register-school") as Label
    if not check(report!=null and (choose("Year goal met","Цель года выполнена") in report.text)!=early,
        "Incorrect training interval"):return false
    if not await capture_folio("01-progress.png",report):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var picker:=platform_control("community-programme-kind") as OptionButton
    picker.select(2)
    picker.item_selected.emit(2)
    var days:=platform_control("community-programme-days") as SpinBox
    days.value=6
    for frame in 6:await process_frame
    var names:=platform_control("programme-volunteer") as OptionButton
    var index:=-1
    if names!=null:
        for i in names.item_count:
            if "Karimova" in names.get_item_text(i):index=i
    if not check((index>=0)!=early,"Wrong booking permissions"):return false
    if early:return check((await read_pointer_save()).get("ProgrammeOrders")==null,"The early group paid")
    names.select(index)
    names.item_selected.emit(index)
    if not await capture_folio("02-orders.png",names) or not await click("programme-delegate",true):return false
    if not await click("campaign-advance-day",true):return false
    var paid:=await read_pointer_save()
    var order:Dictionary=paid.ProgrammeOrders[0]
    if not check(order.Worker==paid.StandSchools[0].Learner and int(order.Answer.Reply)==0 and
        order.Limit==65 and paid.CommunityEvents.any(func(e):return e.Id==order.Answer.Booking.Value and e.Cost==65),
        "Temporary organizer did not book the tournament"):return false
    return await reload_career() and check(paid==await read_pointer_save(),"The paid event changed after reload")
