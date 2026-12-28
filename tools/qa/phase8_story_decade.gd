extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    if not check(before.CurrentDate.begins_with("2036-"),"Wrong decade slot"):return false
    for target in ["nav-group","nav-matchday","nav-museum","nav-world","nav-records","nav-culture","read-programme"]:
        if not await click(target,true):return false
    var reserve:=platform_control("community-reserve") as Button
    if not check(reserve!=null,"Missing programme after ten seasons"):return false
    if reserve.disabled and platform_control("community-other-date")!=null:
        if not await click("community-other-date",true):return false
    if not check(not reserve.disabled,"No date for the next event"):return false
    if not await click("community-reserve",true):return false
    var booked:=await read_pointer_save()
    if not check(booked.CommunityEvents.size()==before.CommunityEvents.size()+1 and
        booked.CommunityEvents.back().OrganizationId==before.SelectedOrganizationId and
        booked.Opening==before.Opening,"Wrong organizer or rewritten handover"):return false
    if not await capture_folio("01-decade.png",platform_control("community-event-archive")):return false
    if not await reload_career():return false
    var after:=await read_pointer_save()
    if not check(booked==after and after.Opening==before.Opening,"Lost the new booking"):return false
    print("DECADE ",before.Opening.Kind," through ",after.CurrentDate," entries=",after.History.size())
    return true
