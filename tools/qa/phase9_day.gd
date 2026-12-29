extends "phase8_platform_route.gd"

func condition_fits()->bool:
    var health:=platform_control("day-condition") as Label
    return check(health!=null and health.get_line_count()==1 and health.get_global_rect().end.x<=root.get_visible_rect().end.x,
        "Health collapsed or clipped")

func contribution(before:Dictionary)->bool:
    if "--veteran" in OS.get_cmdline_user_args():
        if not await click("read-career-path",true):return false
        var expected:=choose("147 total · needed 2","всего 147 · порог 2")
        var present:=false
        for line in current_scene.find_children("*","Label",true,false):
            if line.is_visible_in_tree() and line.text==expected:present=true
        if not check(present,"Lifetime trips confused with threshold"):return false
        if not await capture("00-history.png"):return false
        if not await click("read-day",true) or not await capture("01-day.png"):return false
        if not condition_fits() or not await click("campaign-save-command",true):return false
        return check(read_slot()==before,"Inspecting a veteran changed history")
    if not await click("read-day",true):return false
    if not await capture("01-day.png"):return false
    if "--baseline" in OS.get_cmdline_user_args():
        return check(find_button("day-review-option",true)==null,"Already offers the shortcut")
    if not condition_fits():return false
    var choice:=find_button("day-review-option",true)
    var hours:=platform_control("career-day-hours")
    if not check(choice!=null and not choice.disabled and choice.text.count("→")==1 and hours!=null and choice.text.contains(choose("print table","печатным столом"))
        and choice.get_global_rect().end.y<root.get_visible_rect().end.y,"No visible print meeting"):return false
    var initial:int=hours.get_meta("free")
    var caption:=choice.text
    var projection:=platform_control("day-option-forecast") as Label
    if not check(projection!=null and projection.text.contains(str(initial-2)),"Wrong expected hours"):return false
    if not await click("day-review-option",true):return false
    var proposed:=find_button("city-attend",true)
    if not check(proposed!=null and not proposed.disabled and
        (platform_control("city-type") as OptionButton).selected==1,"Did not open actual host"):return false
    if not await capture("02-review.png"):return false
    if not await click("read-day",true):return false
    if not check(before==await read_pointer_save() and find_button("day-review-option",true).text==caption,
        "Back spent funds, time or changed host"):return false
    if not await click("day-review-option",true) or not await click("city-attend",true):return false
    var attended:=await read_pointer_save()
    var visits:Array=attended.PersonalCareer.get("CityVisits",[])
    var fees:Array=attended.Transactions.filter(func(t):return t.Category=="Personal: City session")
    if not check(visits.size()==1 and visits[0].On==before.CurrentDate and visits[0].Activity==0 and
        fees.size()==1 and fees[0].Amount<0 and visits[0].Payment==fees[0].Id and
        attended.Transactions.size()==before.Transactions.size()+1 and
        attended.History.any(func(h):return h.Type=="CityVisit" and h.Id==visits[0].Receipt.Value and fees[0].Id in h.RelatedEntityIds)
        and find_button("city-attend",true)==null,"Visit missing or duplicated"):return false
    if not await capture("03-met.png"):return false
    if not await reload_career() or not await click("read-day",true):return false
    var next:=find_button("day-review-option",true)
    if not check((next==null or next.text!=caption) and platform_control("career-day-hours").get_meta("free")==initial-2 and
        attended==await read_pointer_save(),"Meeting or time changed after reload"):return false
    if not await capture("04-diary.png"):return false
    print("P9 DAILY PASS ",before.CurrentDate," ",initial," -> ",initial-2," cost ",fees[0].Amount)
    return true
