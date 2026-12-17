extends "phase73_balance_route.gd"

func capacity_view(paid:bool,used:int,reserved:int,filename:String)->bool:
    if not await click("read-personal-profile",true) or not await click("profile-home-books",true):return false
    var line:=node("home-book-summary") as Label
    if not check(line!=null and int(line.get_meta("attended"))==used and int(line.get_meta("held"))==reserved
        and node("home-book-receipt")!=null and (node("home-book-purchase")!=null)==paid,
        "Profile mixed reservations with turnstile records"):return false
    if not await capture_folio(filename,node("home-book-season")):return false
    if not check(node("home-book-previous").disabled and not node("home-book-later").disabled,"Page one bounds"):return false
    if not await click("home-book-later",true):return false
    var end:=node("home-date-8d000000-0001-000f-07ea-0000000000b4") as Label
    if not check(end!=null and "06.12" in end.text and node("home-book-later").disabled,"Missing final home date"):return false
    if not await click("home-book-previous",true):return false
    return true

func contribution(before:Dictionary)->bool:
    var paid:=OS.get_cmdline_user_args().has("--season")
    var who:String=before.PersonalCareer.CharacterId.Value
    if not check(before.FormatVersion==149 and before.PersonalCareer.Trips.is_empty(),"Unexpected admission history"):return false
    var dates:Array=before.Fixtures.filter(func(f):return f.HomeClubId==before.CircuitOrigin.Club)
    if not check(dates.size()==10 and dates[0].Date=="2026-07-19","Missing home games"):return false
    if not await click("post-"+dates[0].Id,true):return false
    var join:=node("home-book-join") as Button
    if not check(join!=null and not join.disabled and choose("5.58","5,58") in join.text and
        choose("20.46","20,46") in node("trip-HomeTicket").text,"Missing card fee or standard price"):return false
    if not await capture_folio("01-shop.png",node("trip-terms-HomeTicket")) or not await click_button(join):return false
    var upgrade:=node("home-book-prepay") as Button
    if not check(upgrade!=null and not upgrade.disabled and choose("18.6","18,6") in node("trip-HomeTicket").text and
        "10" in node("home-book-terms").text and "7" in node("home-book-terms").text,
        "Card did not unlock the member price or remaining season"):return false
    if not await capture_folio("02-upgrade.png",node("trip-terms-HomeTicket")):return false
    if paid:
        if not await click_button(upgrade):return false
        if not check(choose("already paid","оплачено") in node("trip-HomeTicket").text and node("home-book-prepay")==null,
            "Pass requests another payment"):return false
    if not await click("trip-HomeTicket",true):return false
    if paid:
        if not await click("post-"+dates[1].Id,true) or not await click("trip-HomeTicket",true):return false
    if not await click("campaign-save-command",true):return false
    var pending:=read_slot()
    var c:Dictionary=pending.PersonalCareer
    var entries:=2 if paid else 1
    if not check(pending.FormatVersion==153 and c.HomeBooks.size()==1 and c.Trips.size()==entries and c.HomeBooks[0].Holder.Value==who and
        c.Trips.all(func(t):return t.Result==null and t.Hours==3 and t.ClubCard!=null and abs(t.Cost-(0.0 if paid else 18.60))<0.001),
        "Bad owner, cost or advance stamp"):return false
    var invoices:Array=pending.Transactions.filter(func(t):return t.Source==who and t.Category in ["Personal: Club supporter card","Personal: Home ticket","Personal: Home season book"])
    if not check(invoices.size()==2 and abs(invoices[0].Amount+5.58)<0.001 and
        abs(invoices[1].Amount+(120.90 if paid else 18.6))<0.001,"Repeated debit or wrong tariff"):return false
    if not await reload_career() or not await capacity_view(paid,0,entries,"03-pending.png"):return false
    for i in (3 if paid else 1):
        if not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    if not await capacity_view(paid,entries,0,"04-used.png"):return false
    var end:=read_slot()
    if not check(end.Transactions.filter(func(t):return t.Source==who and t.Category in ["Personal: Club supporter card","Personal: Home ticket","Personal: Home season book"])==invoices and
        end.PersonalCareer.HomeBooks==c.HomeBooks,"Card or original bill drifted on reload"):return false
    print("GODOT HOME BOOK PASS ",choose("EN","RU")," ",root.size," visits=",entries," debits=2 reload=2")
    return true
