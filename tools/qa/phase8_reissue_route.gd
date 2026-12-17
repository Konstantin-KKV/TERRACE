extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var extra:=OS.get_cmdline_user_args().has("--extra")
    var orders:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==owner and p.OptionId=="away-charter" and p.Outcome==null)
    if not check(orders.size()==1,"Expected a paid charter"):return false
    var game:String=orders[0].FixtureId
    if not await click("nav-matchday",true):return false
    var choice:=find_button("guest-change-7",true)
    if not check(choice!=null and "Rosa Brito" in choice.text and find_button("guest-change-6",true)!=null and
        "Dora Chaves" in node("guest-change-terms").text,"No eligible name change"):return false
    var rosa:String=choice.get_meta("recipient")
    if not await capture_folio("01-list.png",node("guest-change-terms")):return false
    if not await click_button(choice):return false
    var record:=node("guest-change-record") as Label
    if not check(record!=null and "Rosa Brito" in record.text and "Dora Chaves" in record.text and
        find_button("guest-change-6",true)==null,"Name change was not final"):return false
    if not await capture_folio("02-reissued.png",record):return false
    var filed:=await read_pointer_save()
    var sector:Dictionary=filed.GuestSectors.filter(func(g):return g.Match.Value==game)[0]
    var slip:Dictionary=sector.Orders[0].Change
    var dora:String=slip.Roster[4].Value
    var proofs:Array=filed.History.filter(func(r):return r.Type=="GuestNameChange")
    if not check(filed.FormatVersion==159 and filed.Transactions==before.Transactions and filed.MatchdayPlans==before.MatchdayPlans and
        slip.Quota==5 and slip.Roster.size()==7 and slip.Recipient.Value==rosa and proofs.size()==1 and
        proofs[0].RestrictedTo.size()==1 and proofs[0].RelatedEntityIds[4]==dora and proofs[0].RelatedEntityIds[5]==rosa,
        "Quota, confirmation, evidence or bill changed"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    if extra and not await click("guest-review-1",true):return false
    if not await click("campaign-advance-week",true):return false
    var result:=await read_pointer_save()
    var arrived:Array=result.MatchdayPlans.filter(func(p):return p.Id==orders[0].Id)[0].Outcome.AttendeeIds
    var people:Array=result.PassportStamps.filter(func(t):return t.FixtureId==game and t.OrganizationId==owner)
    var total:=7 if extra else 6
    if not check(arrived.size()==total and people.size()==total and rosa in arrived and (dora in arrived)==extra and
        people.any(func(s):return s.CharacterId==rosa) and people.any(func(s):return s.CharacterId==dora)==extra and
        result.History.filter(func(h):return h.Type=="GuestNameChange")==proofs and
        result.Transactions.filter(func(t):return t.Category=="Guest allocation petition").size()==int(extra),
        "Wrong stamp, payment or missing replacement"):return false
    if not await reload_career() or not await click("nav-matchday",true):return false
    var found:=false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==game.replace("-",""):
            found=true
            if not b.button_pressed and not await click_button(b):return false
            break
    record=node("guest-change-record") as Label
    if not check(found and record!=null and record.get_meta("entered") and
        (choose("Both entered","Прошли оба") in record.text)==extra and find_button("guest-change-7",true)==null,
        "Wrong charter after loading"):return false
    if not await capture_folio("03-arrival.png",record):return false
    if not await click("guest-change-note",true):return false
    for i in 4:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and "Rosa Brito" in detail.text and "Dora Chaves" in detail.text and
        choose("no extra charge","без доплаты") in detail.text,"Missing names or cost on file"):return false
    if not await capture_folio("04-file.png",detail):return false
    print("GODOT REISSUE PASS ",choose("EN","RU")," ",root.size," entered=",total," both=",int(extra)," reload=2")
    return true
