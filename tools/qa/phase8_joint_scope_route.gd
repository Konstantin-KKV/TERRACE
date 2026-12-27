extends "phase73_balance_route.gd"

func pick_terms(menu:String,value:String)->bool:
    var picker:=node(menu) as OptionButton
    if not check(picker!=null and picker.is_visible_in_tree(),"Missing "+menu):return false
    for i in picker.item_count:
        if not value in str(picker.get_item_metadata(i)):continue
        picker.select(i)
        picker.item_selected.emit(i)
        for frame in 5:await process_frame
        return true
    return check(false,"Missing option "+value+" in "+menu)

func capacity(before:Dictionary)->bool:
    var appeal:=OS.get_cmdline_user_args().has("--appeal")
    var other:Dictionary=before.Organizations.filter(func(o):return o.Name==("Peña del Andén" if appeal else "Railway Terrace Group"))[0]
    var owner:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0]
    if not await click("nav-matchday",true):return false
    if not await click(choose("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам"),false,true):return false
    if appeal and not await pick_terms("matchday-fixture-picker",before.MotifReviews[-1].Fixture.Value):return false
    if not await pick_terms("matchday-display-partner-picker",other.Id):return false
    var terms:=node("joint-display-terms") as Label
    if not check(terms!=null and terms.is_visible_in_tree(),"No partner terms"):return false
    if appeal:
        if not await pick_terms("matchday-layout-picker",before.StandDesigns[0].Id):return false
        if not check(choose("cannot fund","не может оплатить") in terms.text,"Neutral partner was not warned: "+terms.text):return false
        if not await capture_folio("01-terms.png",terms) or not await click("matchday-choreography-commit",true):return false
        var refusal:=await read_pointer_save()
        if not check(refusal.ChoreographyProposals.size()==1 and refusal.Choreographies.is_empty() and
            refusal.Transactions==before.Transactions and "neutrality" in refusal.ChoreographyProposals[0].DeclineReason,"Refusal lost or money taken"):return false
        if not await capture_folio("02-refusal.png",terms):return false
        if not await click("joint-display-flags",true):return false
        if not check(refusal==await read_pointer_save() and not node("joint-display-flags").visible,
            "Pricing flags should keep the partner and leave all accounts untouched"):return false
    elif not await pick_terms("matchday-layout-picker","coordinated-flags"):return false
    if not check(choose("neutral","нейтралитет") in terms.text and choose("appeals by vote","обращения по решению") in terms.text and
        choose("Shared materials","Вместе готовим") in terms.text and other.Name in terms.text and owner.Name in terms.text,
        "Scope or group positions missing: "+terms.text):return false
    if not await capture_folio("03-flags.png",terms) or not await click("matchday-choreography-commit",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.Choreographies.size()==1 and paid.ChoreographyProposals.size()==1+int(appeal) and
        paid.Transactions.size()==before.Transactions.size()+2 and paid.PolicyDisputes==before.PolicyDisputes and
        paid.Choreographies[0].LayoutId=="coordinated-flags","Wrong order or changed terms"):return false
    for group in [owner,other]:
        var final:Dictionary=paid.Organizations.filter(func(o):return o.Id==group.Id)[0]
        if not check(final.Cash==group.Cash-(40 if group.Id==owner.Id else 20) and final.Principles==group.Principles,
            "Incorrect share or charter"):return false
    if not await capture_folio("04-terms.png",terms) or not await reload_career():return false
    if not check(paid==await read_pointer_save(),"Terms changed on reload"):return false
    print("GODOT JOINT SCOPE PASS ",root.size," appeal=",appeal)
    return true
