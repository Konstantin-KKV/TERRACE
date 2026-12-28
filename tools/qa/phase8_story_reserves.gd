extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var small:bool=before.Opening.Kind==1
    var dues:int=20 if small else 190
    var cost:int=0 if small else 99
    var day:String="2028-10-01" if small else "2030-03-01"
    var initial:int=before.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not await click("nav-records",true) or not await click("read-audit",true):return false
    var label:=platform_control("budget-projection") as Label
    if not check(label!=null and choose("Dues paused","Сбор приостановлен") in label.text and
        str(18*dues+12*cost) in label.text and str(12*dues+12*cost) in label.text,
        "Expected pause and thresholds, got "+str(label.text if label!=null else "missing")):return false
    if not await capture_folio("01-forecast.png",label):return false
    if not await click("campaign-advance-day",true):return false
    var result:=await read_pointer_save()
    var cash:int=result.Organizations.filter(func(o):return o.Id==owner)[0].Cash
    if not check(result.CurrentDate==day and cash==initial-cost and
        result.Transactions.filter(func(t):return t.Date==day and t.Destination==owner and t.Category=="Membership dues").is_empty()
        and result.History.filter(func(h):return h.Type=="MembershipDuesPaused" and owner in h.RelatedEntityIds).size()==1,
        "Payment or record did not match forecast"):return false
    if not await reload_career():return false
    var saved:=await read_pointer_save()
    if not check(result==saved,"Books diverged on reload"):return false
    if not await click("nav-records",true) or not await click("read-audit",true):return false
    print("RESERVES ",day," opening=",initial," cost=",cost," closing=",cash)
    return await capture_folio("02-paid.png",platform_control("budget-projection"))
