extends "phase8_platform_route.gd"

func capacity_view(expected:int)->bool:
    var count:=platform_control("ground-goal-progress") as Label
    return check(count!=null and count.get_meta("count")==expected,"Wrong number of new grounds "+str(expected))

func contribution(before:Dictionary)->bool:
    var third:=OS.get_cmdline_user_args().has("--third")
    var current:=2 if third else 0
    var who:String=before.PersonalCareer.CharacterId.Value
    if not await click("read-travel-book",true) or not capacity_view(current):return false
    var jump:=platform_control("ground-goal-ticket") as Button
    if not check(jump!=null,"No feasible ground offered"):return false
    var match_id:String=jump.get_meta("fixture")
    if not await capture_folio("01-route.png",jump):return false
    if not await click("ground-goal-ticket",true):return false
    var shown:=await read_pointer_save()
    if not check(shown.Transactions==before.Transactions and shown.History==before.History,"Opening the quote spent money"):return false
    if not await click("trip-AwayRail" if third else "trip-HomeTicket",true):return false
    var booked:=await read_pointer_save()
    if not check(booked.PersonalCareer.Trips.back().FixtureId.Value==match_id and
        booked.Transactions.size()==before.Transactions.size()+1,"Wrong fixture paid"):return false
    if not await reload_career() or not await click("read-travel-book",true) or not capacity_view(current):return false
    if not await click("read-day",true):return false
    for week in 2:
        if not await click("campaign-advance-week",true):return false
    var closed:=await read_pointer_save()
    var marks:Array=closed.PassportStamps.filter(func(s):return s.CharacterId==who and s.FixtureId==match_id)
    if not check(marks.size()==1,"Expected one real entry"):return false
    if not await reload_career() or not await click("read-travel-book",true) or not capacity_view(current+1):return false
    var list:=platform_control("ground-goal-list") as OptionButton
    if not check(list.item_count==current+1,"Duplicate ground"):return false
    for item in [0,current]:
        list.select(item)
        list.item_selected.emit(item)
        if not await click("ground-goal-stamp",true):return false
        for t in 5:await process_frame
        var noted:=root.gui_get_focus_owner()
        var expected:String=before.PersonalCareer.Trips.front().FixtureId.Value if third and item==0 else match_id
        if not check(noted!=null and str(noted.get_meta("fixture_id",""))==expected,"Wrong stamp source"):return false
    return await capture_folio("02-milestone.png",list)
