extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var pass_only:=OS.get_cmdline_user_args().has("--no-release")
    var other:=OS.get_cmdline_user_args().has("--other")
    var who:String=before.PersonalCareer.CharacterId.Value
    var initial:Dictionary=before.PersonalCareer.Trips.back()
    var game:String=initial.FixtureId.Value
    if not await click("post-"+game,true):return false
    if not check(platform_control("wharf-join-list")!=null and platform_control("end-mine-gallery")!=null and
        platform_control("end-mine-level")==null,"Expected one held step-free seat"):return false
    if not await capture_folio("01-list.png",node("career-fixture-page")):return false
    if not await click("wharf-join-list",true):return false
    var joined:=await read_pointer_save()
    var queue:Dictionary=joined.PersonalCareer.Trips.back()
    if not check(joined.FormatVersion==239 and joined.Transactions==before.Transactions and
        queue.get("Place")==null and queue.StepFree.Deadline==before.CurrentDate and
        joined.History.filter(func(h):return h.Type=="WharfStepFreeList" and h.RestrictedTo==[]).size()==1,
        "An application charged, transferred the seat or appeared in public"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check(platform_control("wharf-waiting")!=null and platform_control("wharf-join-list")==null,
        "Priority missing after loading"):return false
    if not await capture_folio("02-held.png",node("career-fixture-page")):return false
    if other and not await click("end-mine-gallery",true):return false
    if not pass_only:
        if not await click("campaign-career-mode",true) or not await click("nav-matchday",true):return false
        if not await click("end-group-release",true):return false
        if not await click("campaign-career-mode",true) or not await click("post-"+game,true):return false
    var result:=await read_pointer_save()
    var ticket:Dictionary=result.PersonalCareer.Trips.back()
    if not check(ticket.StepFree==queue.StepFree and ticket.TransactionId==initial.TransactionId and
        result.Transactions==before.Transactions and result.PersonalCareer.HomeBooks==before.PersonalCareer.HomeBooks and
        (ticket.get("Place")==null if pass_only else ticket.Place.Section==(1 if other else 2)),
        "An alternative was replaced or the transfer was lost"):return false
    if not await capture_folio("03-seat.png",node("career-fixture-page")):return false
    if not await reload_career() or not await click("campaign-advance-day",true):return false
    var after:=await read_pointer_save()
    var final:Dictionary=after.PersonalCareer.Trips.back()
    var stamps:Array=after.PassportStamps.filter(func(t):return t.FixtureId==game and t.CharacterId==who)
    if not check(stamps.size()==1 and stamps[0].Ground=="Wharf Park" and final.Result==int(pass_only)
        and final.TransactionId==initial.TransactionId,"Incorrect participation or duplicate pass"):return false
    print("WHARF TRANSFER ",pass_only," alternative ",other," group=",final.Result)
    return true
