extends "phase8_season_album.gd"

func read_chair()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func office_book()->bool:
    return await click("nav-group",true) and await click("read-leadership",true)

func council(state:Dictionary,owner:String)->Dictionary:
    return state.Organizations.filter(func(o):return o.Id==owner)[0]

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var old:Dictionary=council(before,owner)
    var rail:Dictionary=before.MatchdayPlans.back()
    var slate:PackedStringArray
    for flag in OS.get_cmdline_user_args():
        if flag.begins_with("--slate="):slate=flag.trim_prefix("--slate=").split(",")
    if not check(slate.size()==2 and rail.OptionId=="away-rail" and old.Cash==850 and rail.Cost==90 and
        rail.OrganizationId==owner and before.Collectibles.size()>0,"Wrong campaign or slate"):return false
    if not await office_book():return false
    for nominee in slate:
        if not await click("election-name-"+nominee,true):return false
    var preview:=node("election-preview") as Label
    if not check(preview and choose("away list returns","список выезда вернётся") in preview.text and
        "Nikita Lebedev" in preview.text,"Missing conditional return"):return false
    if not await capture_folio("01-before.png",preview) or not await click("election-hold",true):return false
    for frame in 6:await process_frame
    if not await click("read-leadership",true):return false
    var term:=node("election-commitments") as Label
    if not check(term and "Mikhail Orlov" in term.text and "Nikita Lebedev" in term.text and "90" in term.text and
        node("election-return")!=null,"Missing transfer or existing paid trip"):return false
    var original:=term.text
    if not await capture("02-handover.png"):return false
    var elected:=await read_chair()
    var incoming:Dictionary=council(elected,owner)
    var count:Dictionary=elected.LeadershipDecisions[0].Outcome
    var back:Array=elected.History.filter(func(h):return h.Type=="RotaWithdrawn" and h.RelatedEntityIds[0]==owner)
    if not check(incoming.LeaderId!=old.LeaderId and incoming.LeaderId==count.LeaderId and
        count.ConcludedOn==before.CurrentDate and count.Ballots.size()==9 and count.get("SuccessionHistoryId") and
        count.Ballots.filter(func(b):return b.ChoiceId==incoming.LeaderId).size()==8 and
        back.size()==1 and back[0].RestrictedTo==[owner] and back[0].RelatedEntityIds[1]==incoming.LeaderId and
        back[0].Id==node("election-return").get_meta("record"),"Office, ballot or dated return missing"):return false
    if not check(incoming.Cash==old.Cash and elected.MatchdayPlans==before.MatchdayPlans and
        elected.Transactions==before.Transactions and elected.Collectibles==before.Collectibles,
        "Election rewrote paid terms or possessions"):return false
    var receipt:="election-paid-"+str(rail.FixtureId).replace("-","")
    if not await click(receipt,true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==rail.ConfirmationHistoryId.replace("-",""),
        "Payment link went to a different trip"):return false
    if not await capture_folio("03-receipt.png",node("archive-open-document")):return false
    if not await office_book() or not await click("election-return",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==back[0].Id.replace("-",""),
        "Return link went to the wrong assignment"):return false
    if not await reload_career() or not await office_book() or not await click("election-review-list",true):return false
    for frame in 8:await process_frame
    var contact:=node("office-contact") as Label
    var candidates:=node("office-candidates") as OptionButton
    print("LIST REVIEW ",contact.text if contact else "-", " choices=",candidates.item_count if candidates else 0," focus=",root.gui_get_focus_owner())
    if not await capture("04-arrival.png"):return false
    if not check(contact and contact.is_visible_in_tree() and choose("Council","Совет") in contact.text and candidates and candidates.has_focus(),
        "Could not review the council desk without assigning"):return false
    var clip:Rect2=node("campaign-scroll").get_global_rect()
    if not check(clip.encloses(candidates.get_global_rect()) and clip.encloses(contact.get_global_rect()),
        "Coordinator focused outside viewport "+str([clip,candidates.get_global_rect(),contact.get_global_rect()])):return false
    for i in candidates.item_count:
        if not check("Nikita Lebedev" not in candidates.get_item_text(i),"Chair eligible twice"):return false
    if not await capture_folio("04-council.png",contact):return false
    if not check(elected==await read_chair(),"Review changed council state"):return false
    if not await click("office-appoint",true):return false
    var staffed:=await read_chair()
    var order:Dictionary=staffed.History.back()
    if not check(order.Type=="RotaAppointed" and order.RelatedEntityIds[1]!=incoming.LeaderId and
        staffed.MatchdayPlans==before.MatchdayPlans and staffed.Transactions==before.Transactions and
        staffed.Collectibles==before.Collectibles,"No independent delegate or extra debit"):return false
    if not await capture_folio("05-appointed.png",node("office-contact")):return false
    if not await reload_career() or not check(staffed==await read_chair(),"Lost new appointment"):return false
    for step in 4:
        if not await click("campaign-advance-week",true):return false
    var result:=await read_chair()
    var actual:Dictionary=result.MatchdayPlans.filter(func(p):return p.Id==rail.Id)[0]
    if not check(actual.TransactionId==rail.TransactionId and actual.Outcome and actual.Outcome.ResolvedOn=="2028-07-24" and
        result.Transactions.filter(func(t):return t.Id==rail.TransactionId).size()==1,"Paid rail list did not settle once"):return false
    if not await reload_career() or not await office_book():return false
    term=node("election-commitments") as Label
    if not check(term and term.text==original and result==await read_chair(),"Later activity changed the mandate"):return false
    if not await capture("06-settled.png"):return false
    print("GODOT CHAIR PASS ",root.size," votes=",count.Ballots.size()," balance=",incoming.Cash,
        " delegate=",order.RelatedEntityIds[1]," rail=",actual.Cost," date=",actual.Outcome.ResolvedOn)
    return true
