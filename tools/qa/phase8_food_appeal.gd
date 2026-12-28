extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var collect:="budget-collect-food-drive-only"
    if not await click("nav-records",true) or not await click("read-audit",true):return false
    if not await capture_folio("01-gifts.png",platform_control(collect)):return false
    if not await click(collect,true):return false
    var gifts:=await read_pointer_save()
    var cash:int=before.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not check(gifts.FormatVersion==243 and gifts.RestrictedFunds.size()==1 and gifts.RestrictedFunds[0].PurposeId=="food-drive-only" and
        gifts.RestrictedFunds[0].Movements[0].Amount==300 and gifts.Organizations.filter(func(o):return o.Id==owner)[0].Cash==cash,
        "Donations credited to wrong account"):return false
    if not await reload_career():return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var kind:=platform_control("community-programme-kind") as OptionButton
    var money:=platform_control("community-programme-payment") as OptionButton
    if not check(kind!=null and money!=null,"Missing funding controls"):return false
    for i in [0,2,1]:
        kind.select(i)
        kind.item_selected.emit(i)
        for t in 4:await process_frame
        if not check(money.item_count==(2 if i==1 else 1),"Wrong payment choices for "+str(i)):return false
    if not check(choose("Food drives only","Только продукты") in money.get_item_text(1),"Unlabelled restricted gift"):return false
    money.select(1)
    money.item_selected.emit(1)
    for t in 5:await process_frame
    if not await capture_folio("02-drive.png",money):return false
    if not await click("community-reserve",true):return false
    var booked:=await read_pointer_save()
    if not check(booked.CommunityEvents.size()==1 and booked.CommunityEvents[0].FundId==gifts.RestrictedFunds[0].Id,
        "Booking did not draw on the chosen account"):return false
    if not await click("campaign-advance-week",true):return false
    var result:=await read_pointer_save()
    var moves:Array=result.RestrictedFunds[0].Movements
    if not check(moves.size()==2 and moves[1].Amount==60 and result.CommunityEvents[0].Outcome!=null and
        result.CommunityEvents[0].Outcome.Impact>0 and result.Organizations.filter(func(o):return o.Id==owner)[0].Cash==cash,
        "Drive did not settle with isolated funds"):return false
    if not await reload_career():return false
    var loaded:=await read_pointer_save()
    if not check(loaded==result,"Accounts changed on reload"):return false
    if not await click("nav-records",true) or not await click("read-audit",true):return false
    print("FOOD DRIVE received=300 paid=60 cash=",cash," impact=",result.CommunityEvents[0].Outcome.Impact)
    return await capture_folio("03-balance.png",platform_control(collect))
