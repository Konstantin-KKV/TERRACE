extends "phase8_gate_review.gd"

func contribution(before:Dictionary)->bool:
    var price:=13 if OS.get_cmdline_user_args().has("--pass-refund") else (20 if OS.get_cmdline_user_args().has("--card-refund") else 22)
    var person:String=before.PersonalCareer.CharacterId.Value
    var first:Dictionary=before.PersonalCareer.Trips[0]
    var game:String=first.FixtureId.Value
    if not await click("post-"+game,true):return false
    var terms:=node("home-access-changed") as Label
    if not check(terms!=null and "04.07.2026" in terms.text and "Fan ID" in terms.text and
        str(price) in node("ticket-return-terms").text,"No dated admission change or wrong price"):return false
    if not await capture_folio("01-terms.png",node("career-fixture-page")):return false
    if not await click("ticket-return",true) or not await click("ticket-return-keep",true):return false
    var kept:=await read_pointer_save()
    if not check(kept.Transactions==before.Transactions and kept.PersonalCareer.Trips==before.PersonalCareer.Trips,
        "Keeping admission spent or returned money"):return false
    if OS.get_cmdline_user_args().has("--personal-credential"):
        if not await click("fan-id",true) or not await click("campaign-save-command",true) or not await reload_career():return false
        if not await click("post-"+game,true):return false
        var valid:=read_slot()
        var fees:Array=valid.Transactions.filter(func(t):return t.Category=="Personal: Fan ID registration")
        if not check(fees.size()==1 and fees[0].Amount==-8 and fees[0].Source==person and
            node("ticket-return")==null and node("home-access-changed")==null and valid.PersonalCareer.Trips==before.PersonalCareer.Trips,
            "Registration lost booking or still offers refund"):return false
        if not check(node("fan-id")==null and node("fan-id-issued")!=null and
            choose("Personal funds","Личные средства") in node("fan-id-issued").text,"Missing private registration receipt"):return false
        if not await capture_folio("02-valid.png",node("career-fixture-page")):return false
        if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true) or not await reload_career():return false
        var after:=read_slot()
        if not check(after.Transactions.all(func(t):return t.Category!="Personal: Ticket refund") and
            after.PassportStamps.filter(func(s):return s.FixtureId==game and s.CharacterId==person).size()==1,
            "Failed pass after registering"):return false
        if not await click("read-personal-profile",true) or not await click("profile-home-books",true):return false
        if not check(int(node("home-book-summary").get_meta("attended"))==1,"Profile lost paid entry"):return false
        if not await capture_folio("03-history.png",node("home-book-season")):return false
        print("GODOT HOME ACCESS PASS ",choose("EN","RU")," ",root.size," fee=8 stamps=1 reload=2")
        return true
    if not await click("ticket-return",true) or not await click("ticket-return-confirm",true):return false
    var returned:=await read_pointer_save()
    var cash:Array=returned.Transactions.filter(func(t):return t.Category=="Personal: Ticket refund")
    if not check(returned.FormatVersion==154 and returned.PersonalCareer.Trips[0].Result==5 and cash.size()==1 and
        cash[0].Amount==price and cash[0].Destination==person and returned.Transactions.size()==before.Transactions.size()+1,
        "Missing one private credit or whole pass returned"):return false
    if not await reload_career() or not await click("post-"+game,true):return false
    if not check(node("ticket-return")==null and node("ticket-returned")!=null and
        str(price) in node("ticket-returned").text,"Return not final"):return false
    if not await capture_folio("02-receipt.png",node("career-fixture-page")):return false
    if not await click("campaign-advance-week",true):return false
    var settled:=await read_pointer_save()
    if not check(settled.CurrentDate=="2026-07-11" and settled.PersonalCareer.Trips==returned.PersonalCareer.Trips and
        settled.Transactions.filter(func(t):return t.Category=="Personal: Ticket refund")==cash and
        settled.PassportStamps.all(func(s):return s.FixtureId!=game or s.CharacterId!=person),
        "Cancelled home visit was used or refunded twice"):return false
    if not await reload_career():return false
    if price<22:
        if not await click("read-personal-profile",true) or not await click("profile-home-books",true):return false
        if not check(int(node("home-book-summary").get_meta("attended"))==0 and
            int(node("home-book-summary").get_meta("held"))==0 and ("+"+str(price)) in node("home-date-"+game).text and
            (node("home-book-purchase")!=null)==(price==13),"Profile lost refund or printed a stamp"):return false
        if not await capture_folio("03-history.png",node("home-book-season")):return false
    if OS.get_cmdline_user_args().has("--gate-stand") and not await stand_gate(true,false):return false
    if OS.get_cmdline_user_args().has("--review") and not await gate_review(true,false):return false
    print("GODOT HOME ACCESS PASS ",choose("EN","RU")," ",root.size," credit=",price," stamps=0 reload=2")
    return true
