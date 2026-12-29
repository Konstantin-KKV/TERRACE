extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var coach:=flags.has("--road")
    var home:=flags.has("--home")
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    if not await click("read-day",true):return false
    var reserve:=platform_control("act-FamilySundays") as Button
    var state:=before
    if home:
        var target:String=before.Fixtures.filter(func(f):return f.Date=="2026-08-15")[0].Id
        if not await click("post-"+target,true):return false
        var ride:=platform_control("away-day-WithGroup-"+before.SelectedOrganizationId) as Button
        if not check(ride and ride.disabled and choose("Another commitment","День в пути") in ride.tooltip_text,
            "Same Sunday was offered twice"):return false
        if not await capture_folio("01-prepaid.png",ride):return false
    elif coach:
        for kind in ["Family","Volunteer","Housework"]:
            var action:=platform_control("act-"+kind) as Button
            if not check(action and action.disabled and choose("In transit","Вы в дороге") in action.tooltip_text,
                "Local activity in transit "+kind):return false
        if not await capture_folio("01-travel.png",platform_control("act-Rest")):return false
        if not await click("act-Rest",true):return false
        state=await read_pointer_save()
        if not check(state.Transactions==before.Transactions and state.PersonalCareer.Activities.size()==
            before.PersonalCareer.Activities.size()+1 and state.PersonalCareer.Activities.back().Kind==0,
            "Rest changed transport, payment or activity"):return false
    else:
        if not check(reserve and reserve.disabled and "2026-08-16" in reserve.tooltip_text and
            choose("travel day","в дороге") in reserve.tooltip_text,"No travel date on the family plan"):return false
        if not await capture_folio("01-reserved.png",reserve):return false
    if not check(state==await read_pointer_save(),"Inspecting availability mutated state"):return false
    if not await reload_career():return false
    if not coach:return check(state==await read_pointer_save(),"Dates changed on reload")
    for day in 3:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-day",true):return false
    var restored:=platform_control("act-Family") as Button
    if not check(restored and not restored.disabled,"Activity unavailable back at home"):return false
    if not await capture_folio("02-back.png",restored):return false
    if not await click("act-Family",true):return false
    var end:=await read_pointer_save()
    if not check(end.CurrentDate=="2026-08-17" and end.PersonalCareer.AwayDays.back().Result==0 and
        end.PersonalCareer.Activities.back().Kind==1 and end.PersonalCareer.Activities.back().On==end.CurrentDate,
        "Expected an arrival and a family visit"):return false
    return check(await reload_career() and end==await read_pointer_save(),"Home visit changed on reload")
