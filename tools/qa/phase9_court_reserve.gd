extends "phase9_week.gd"

func contribution(before:Dictionary)->bool:
    var baseline:=OS.get_cmdline_user_args().has("--baseline")
    var label:=platform_control("day-protected-funds") as Label
    if not check(label!=null and label.get_meta("margin")==2 and label.get_meta("price")==5 and
        label.get_meta("saving")==0,"No budget warning on the opening spread"):return false
    if not await capture("01-advice.png"):return false
    if not await open_book():return false
    var entry:=find_button("week-review-visit",true)
    if not check(entry and not entry.disabled,"An affordable meeting was cancelled"):return false
    var weekly:=platform_control("week-visit-reserve") as Label
    if not check((not weekly if baseline else weekly and weekly.get_meta("margin")==2),"Unexpected weekly reserve"):return false
    var comparison:String=weekly.text if weekly else ""
    if not await capture_folio("02-week.png",entry):return false
    if not await click("week-review-visit",true):return false
    var join:=find_button("city-attend",true)
    var warning:=platform_control("city-visit-reserve") as Label
    if not check(join and not join.disabled and (not warning if baseline else warning and
        warning.get_meta("price")==5 and warning.text==comparison),"Different commitment at the venue"):return false
    if not await capture_folio("03-court.png",join):return false
    if not check(before==await read_pointer_save(),"Review spent personal funds"):return false
    if baseline:return true
    if not await click("city-attend",true):return false
    var paid:=await read_pointer_save()
    var record:Dictionary=paid.Transactions.back()
    if not check(paid.Transactions.size()==before.Transactions.size()+1 and record.Amount==-5 and
        record.Source==paid.PersonalCareer.CharacterId.Value and paid.PersonalCareer.CityVisits.size()==1,
        "An intentional visit has no receipt"):return false
    if not await reload_career():return false
    var margin:=platform_control("career-next-payday") as Label
    if not check(margin and margin.get_meta("margin")==-3 and paid==await read_pointer_save(),"Lost obligation"):return false
    if not await capture("04-followup.png"):return false
    print("P9 CITY BUDGET PASS ",root.size," ",choose("EN","RU")," paid ",record.Amount," gap 3")
    return true
