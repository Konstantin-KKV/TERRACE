extends "phase73_balance_route.gd"

func desk()->bool:
    if node("end-line")!=null and node("end-line").is_visible_in_tree():return true
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    return check(node("end-line")!=null,"No home end")

func capacity(before:Dictionary)->bool:
    if not await desk():return false
    var choose_end:=OS.get_cmdline_user_args().has("--choose")
    var fold:=node("end-history") as FoldableContainer
    fold.folded=false
    for i in 4:await process_frame
    var pick:=node("end-picker") as OptionButton
    if not check(pick.item_count==(2 if choose_end else 4) and node("end-crew")!=null and node("end-imprint")!=null,"Wrong section count or crew"):return false
    if not await capture_folio("01-sections.png",node("end-ground")):return false
    if choose_end:
        if not await click("end-choose-home-centre",true):return false
        if not check(node("end-choose-home-lower")!=null and root.gui_get_focus_owner()==node("end-choose-home-lower") and
            (node("end-line") as Label).text.contains(
            choose("Centre","Центр")),"Petition didn't move"):return false
        if not await click("end-goal-PreserveGate",true) or not await click("end-guarantee",true):return false
        if not await click("end-review",true):return false
        if not await capture_folio("02-proposal.png",node("end-ground")):return false
        if not await click("end-cancel",true):return false
        if not check(before==await read_pointer_save(),"Selecting a sector changed the campaign"):return false
        if not await click("end-review",true) or not await click("end-submit",true):return false
        var sent:=await read_pointer_save()
        if not check(sent.OldEnd.First.Sector=="home-centre" and sent.OldEnd.First.Report.Value==before.Choreographies.back().Outcome.HistoryId and
            sent.Transactions.size()==before.Transactions.size()+1 and sent.Transactions.back().Amount==-12,
            "Wrong petition subject or fee"):return false
        if not await reload_career() or not await desk():return false
        if not check((node("end-line") as Label).text.contains(choose("Centre","Центр")) and
            node("end-choose-home-lower")==null and sent==await read_pointer_save(),"Changed petition at load"):return false
        return await capture_folio("03-filed.png",node("end-ground"))
    pick.select(1)
    pick.item_selected.emit(1)
    for i in 4:await process_frame
    if not check(node("end-empty")!=null and node("end-crew")==null and node("end-imprint")==null,"New end inherited old attendance"):return false
    var witnesses:=node("end-witnesses")
    var expected:=node("end-expected")
    var first:Array=before.Choreographies[0].Outcome.OrganizerParticipantIds
    var again:Array=before.Choreographies[1].Outcome.OrganizerParticipantIds
    var veterans:=PackedStringArray()
    for person in first:
        if person in again:veterans.append(person.replace("-",""))
    if not check(witnesses!=null and expected!=null and veterans.size()>0 and
        witnesses.get_meta("holders")==veterans and expected.get_meta("holders")==veterans,
        "Expected the actual veteran crew of the first edition"):return false
    if not await capture_folio("02-new.png",node("end-line")):return false
    if not await click("end-carry",true):return false
    if not check(before==await read_pointer_save(),"Preview charged or changed a design"):return false
    if not await click("matchday-choreography-commit",true):return false
    var paid:=await read_pointer_save()
    var order:Dictionary=paid.Choreographies.back()
    if not check(order.Design.Revision==1 and paid.StandDesigns==before.StandDesigns and
        paid.Choreographies.size()==before.Choreographies.size()+1 and order.Cost>0 and
        paid.Transactions.size()==before.Transactions.size()+1 and paid.Transactions.back().Amount==-order.Cost,
        "Expected the original edition and one debit"):return false
    if not await reload_career() or not await desk():return false
    if not check(node("end-carried")==null,"An order is not a performance"):return false
    for i in 4:
        if not await click("campaign-advance-fixture",true):return false
        if not await desk():return false
        if node("end-carried")!=null:break
    var shown:=await read_pointer_save()
    if not check(node("end-carried")!=null and node("end-carry")==null and shown.OldEnd==before.OldEnd and
        shown.Choreographies[0]==before.Choreographies[0] and shown.Choreographies[1]==before.Choreographies[1],
        "Missing return or changed old service"):return false
    if not await reload_career() or not await desk():return false
    var restored:=node("end-history") as FoldableContainer
    restored.folded=false
    pick=node("end-picker") as OptionButton
    pick.select(1)
    pick.item_selected.emit(1)
    for i in 4:await process_frame
    if not check(node("end-crew")!=null and node("end-imprint")!=null and (node("end-days") as OptionButton).item_count==1,
        "The new end should have one appearance"):return false
    var actual:=PackedStringArray()
    for person in shown.Choreographies.back().Outcome.OrganizerParticipantIds:
        if person.replace("-","") in veterans:actual.append(person.replace("-",""))
    if not check(node("end-witnesses").get_meta("holders")==actual and node("end-expected")==null,
        "Named carriers do not match the return receipt"):return false
    if not await capture_folio("03-return.png",node("end-line")):return false
    if not await click("end-day",true) or not await capture("04-match.png"):return false
    print("END RETURN ",shown.CurrentDate," revision ",order.Design.Revision," paid ",order.Cost)
    return check(shown==await read_pointer_save(),"Reading the first visit changed state")
