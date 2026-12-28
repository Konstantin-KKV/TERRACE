extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var surrender:=OS.get_cmdline_user_args().has("--refund")
    var sunday:=OS.get_cmdline_user_args().has("--sunday")
    var tickets:Array=before.PersonalCareer.Trips
    var who:String=before.PersonalCareer.CharacterId.Value
    var game:String=tickets[1].FixtureId.Value
    if not await click("post-"+game,true):return false
    var action:=platform_control("return-morning") as Button
    var terms:=platform_control("return-morning-hours") as Label
    if not check(action!=null and action.disabled==sunday and terms!=null,"Missing terms or time conflict"):return false
    if not await capture_folio("01-terms.png",platform_control("itinerary-receipt")):return false
    if sunday:
        var still:=await read_pointer_save()
        return check(still.Transactions==before.Transactions and still.PersonalCareer.Trips==tickets,"Blocked change wrote data")
    if not await click("return-morning",true):return false
    var signed:=await read_pointer_save()
    var booked:Array=signed.PersonalCareer.Trips
    var revised:Dictionary=booked[1]
    var order:Dictionary=revised.Morning
    if not check(signed.FormatVersion==246 and signed.Transactions.size()==before.Transactions.size()+1 and
        signed.Transactions.back().Id==order.Payment and signed.Transactions.back().Amount==-order.Lodging and
        tickets[0]==booked[0] and tickets[1].TransactionId==revised.TransactionId and order.Moved==1 and
        revised.Hours==4 and signed.Organizations==before.Organizations,"Changed the original booking or wrong payment"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    var receipt:=platform_control("return-morning-paid")
    if not check(receipt!=null and platform_control("return-morning")==null,"Paid trip allowed another change"):return false
    if not await capture_folio("02-rebooked.png",platform_control("itinerary-receipt")):return false
    if surrender:
        if not await click("ticket-return",true) or not await click("ticket-return-confirm",true):return false
        var refunded:=await read_pointer_save()
        if not check(refunded.PersonalCareer.Trips[1].Morning==order and refunded.Transactions.size()==signed.Transactions.size()+1 and
            refunded.Transactions.back().Amount>0 and refunded.Transactions.back().Amount<revised.Cost,
            "The hotel or the wrong admission was refunded"):return false
        if not await capture_folio("03-refund.png",platform_control("ticket-returned")):return false
        if not await reload_career():return false
    if not await click("campaign-advance-week",true):return false
    var settled:=await read_pointer_save()
    var attended:Array=settled.PassportStamps.filter(func(s):return s.CharacterId==who)
    if not check(attended.size()==(1 if surrender else 2) and settled.PersonalCareer.Trips[1].Morning==order and
        settled.Transactions.filter(func(t):return t.Id==order.Payment).size()==1,"Wrong number of stamps or lodging debits"):return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    var rows:=platform_control("career-path-events") as ItemList
    for i in mini(12,rows.item_count):
        rows.select(i)
        rows.item_selected.emit(i)
        for t in 4:await process_frame
        if platform_control("morning-change-record")!=null:break
    var movement:=platform_control("morning-change-record")
    if not check(movement!=null,"Private amendment missing"):return false
    print("MORNING night=",order.Lodging," shifted=",order.Moved," stamps=",attended.size())
    return await capture_folio("04-change.png",movement)
