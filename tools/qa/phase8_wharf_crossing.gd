extends "phase8_welcome_route.gd"

func contribution(before:Dictionary)->bool:
    var bus:=OS.get_cmdline_user_args().has("--bus")
    var who:String=before.PersonalCareer.CharacterId.Value
    var game:String=before.Fixtures.filter(func(f):return f.Date=="2026-09-04" and f.HomeClubId==before.Fixtures[0].HomeClubId)[0].Id
    if not await click("post-"+game,true):return false
    if not check(platform_control("wharf-bus")!=null and platform_control("trip-HomeTicket")!=null,
        "Expected two routes for a transferred pass"):return false
    if not await capture_folio("01-journey.png",platform_control("career-fixture-page")):return false
    if OS.get_cmdline_user_args().has("--commuter"):
        if not check((platform_control("trip-HomeTicket") as Button).disabled and
            (platform_control("wharf-bus") as Button).disabled and before.PersonalCareer.Health<25,
            "The shuttle should not bypass fatigue"):return false
        if not await click("act-Rest",true) or not await click("post-"+game,true):return false
        if not await capture_folio("01-rested.png",platform_control("career-fixture-page")):return false
        if not check((platform_control("trip-HomeTicket") as Button).disabled and
            not (platform_control("wharf-bus") as Button).disabled,"Three hours should require the shuttle"):return false
        if not await click("wharf-bus",true):return false
        var ride:=await read_pointer_save()
        var seat:Dictionary=ride.PersonalCareer.Trips.back()
        if not check(seat.Hours==3 and seat.Cost==22 and ride.Transactions.size()==before.Transactions.size()+2 and
            ride.Transactions.back().Amount==-4,"The ride needs a separate debit"):return false
        if not await reload_career() or not await click("campaign-advance-day",true):return false
        var entered:=await read_pointer_save()
        if not check(entered.PassportStamps.filter(func(t):return t.FixtureId==game and t.CharacterId==who and t.Ground=="Wharf Park").size()==1,
            "The commuter did not attend"):return false
        if not await click("read-career-path",true) or not await click("career-path-Matches",true) or not await welcome_entry(seat.BookedId.Value):return false
        return await capture_folio("02-commuter.png",platform_control("career-path-detail"))
    if not await click("wharf-bus" if bus else "trip-HomeTicket",true):return false
    if not await click("interval-invite",true):return false
    var paid:=await read_pointer_save()
    var booked:Dictionary=paid.PersonalCareer.Trips.back()
    if not check(paid.FormatVersion==237 and paid.PersonalCareer.HomeBooks==before.PersonalCareer.HomeBooks and
        booked.Hours==(3 if bus else 4) and booked.Cost==0 and (booked.Crossing.Payment!=null)==bus and
        booked.TransactionId==before.PersonalCareer.Trips.front().TransactionId and
        paid.Transactions.size()==before.Transactions.size()+int(bus) and
        (not bus or paid.Transactions.back().Amount==-4),"Wrong travel time, fare or pass ownership"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check((platform_control("wharf-neighbours")==null)==bus and platform_control("wharf-receipt")!=null,
        "The journey or meeting forecast did not survive load"):return false
    if not await capture_folio("02-booked.png",platform_control("wharf-receipt")):return false
    if not await click("campaign-advance-day",true):return false
    var end:=await read_pointer_save()
    var result:Dictionary=end.PersonalCareer.Trips.back().Interval.End
    var entries:Array=end.History.filter(func(e):return e.Type=="IntervalClosed")
    if not check(result.Result==0 and entries.size()==1 and end.PersonalCareer.HomeBooks==before.PersonalCareer.HomeBooks and
        end.PassportStamps.filter(func(t):return t.FixtureId==game and t.CharacterId==who and t.Ground=="Wharf Park").size()==1,
        "Wrong admission or meeting"):return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    if not await welcome_entry(entries[0].Id):return false
    if not check((platform_control("wharf-reunion")==null)==bus,"Unwitnessed homecoming"):return false
    if not await capture_folio("03-meeting.png",platform_control("career-path-detail")):return false
    if not await welcome_entry(booked.BookedId.Value):return false
    if not check(platform_control("wharf-diary")!=null and end==await read_pointer_save(),"The booking lost its route"):return false
    print("WHARF ",bus," hours=",booked.Hours," fare=",4 if bus else 0)
    return await capture_folio("04-receipt.png",platform_control("career-path-detail"))
