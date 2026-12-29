extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var baseline:=args.has("--baseline")
    var direction:=platform_control("career-current-direction") as Button
    var forecast:=platform_control("career-next-payday") as Label
    if not await capture("01-cover.png"):return false
    if args.has("--december"):
        if baseline:return true
        if not check(forecast and not "October" in forecast.text and not "октября" in forecast.text,"Stale household note"):return false
        if not check(direction!=null,"Missing choice of goal"):return false
        if not await click("career-current-direction",true):return false
        for frame in 12:await process_frame
        var picker:=platform_control("career-direction-picker") as OptionButton
        if not check(picker and picker.has_focus() and picker.get_selected_id()==0,"No unfixed goal"):return false
        if not await capture_folio("02-picker.png",picker):return false
        return check(before==await read_pointer_save(),"Inspecting goals changed slot")
    if not await click("read-day",true):return false
    var lead:=find_button("day-review-option",true)
    if not check(lead!=null,"No lead"):return false
    print("PERSONAL DAY ADVICE ",lead.text)
    if not await capture("02-current.png"):return false
    if baseline:return check(before==await read_pointer_save(),"Looking changed the budget")
    var warning:=platform_control("day-protected-funds") as Label
    if not check(direction!=null and direction.get_meta("aim")==6 and forecast!=null and forecast.get_meta("margin")==7
        and forecast.get_meta("due")=="2026-08-17","Incorrect current aim or forecast"):return false
    if not check(warning and warning.get_meta("margin")==7 and warning.get_meta("price")==12 and warning.get_meta("saving")==7 and
        choose("Study logistics","Учиться логистике") in warning.text and
        choose("Cook and help","Помочь по дому") in lead.text,"Missing protection"):return false
    if not await click("day-review-option",true):return false
    if not check(platform_control("act-Housework").has_focus(),"Did not select household terms"):return false
    if not await capture_folio("03-budget.png",platform_control("act-Housework")):return false
    if not check(before==await read_pointer_save(),"The suggested alternative committed a charge"):return false
    var cook:=not args.has("--bypass")
    if cook:
        if not await click("act-Housework",true):return false
        var offer:=find_button("day-review-option",true)
        var repriced:=node("career-next-payday")
        if not check(offer and choose("Study logistics","Учиться логистике") in offer.text and
            not platform_control("day-protected-funds") and repriced and repriced.get_meta("margin")==14,
            "Offer did not change after helping"):return false
        if not await capture_folio("04-repriced.png",offer):return false
        if not await click("day-review-option",true):return false
        if not check(platform_control("act-Study").has_focus(),"Missing study terms"):return false
    if not await click("act-Study",true):return false
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    var debit:Dictionary=after.Transactions.back()
    if not check(c.EducationSessions==2 and c.Activities.size()==before.PersonalCareer.Activities.size()+(2 if cook else 1)
        and c.Activities.back().Kind==2 and c.Activities.back().TransactionId==debit.Id and debit.Amount==-12
        and debit.Category=="Personal: Study logistics" and debit.Source==c.CharacterId.Value and
        after.Transactions.size()==before.Transactions.size()+1,"Wrong personal debit or time"):return false
    if not await reload_career():return false
    var margin:=2 if cook else -5
    forecast=platform_control("career-next-payday") as Label
    if not check(forecast and forecast.get_meta("margin")==margin and after==await read_pointer_save(),
        "Forecast or original payment changed on reload"):return false
    if not await capture_folio("05-reopened.png",forecast):return false
    print("P9 PAYDAY PASS ",root.size," ",choose("EN","RU")," reserve ",margin," paid ",debit.Amount)
    return true
