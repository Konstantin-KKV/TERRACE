extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var live:=OS.get_cmdline_user_args().has("--start")
    var firm:=OS.get_cmdline_user_args().has("--firm")
    var half:=OS.get_cmdline_user_args().has("--half")
    if not await click("nav-group",true) or not await click("read-branches",true):return false
    if live:
        if not check(node("peace-half")==null,"Instant reconciliation"):return false
        if not await click("peace-meet",true) or not await click("peace-display",true):return false
        if not check(node("peace-booked")!=null and node("peace-full")==null,"Missing joint booking"):return false
        if not await capture_folio("01-booking.png",node("peace-booked")):return false
        if not await click("campaign-advance-week",true):return false
        for i in 3:
            if not await click("campaign-advance-day",true):return false
        if not await click("nav-group",true) or not await click("read-branches",true):return false
    var founding:=node("branch-founder-requirements") as Label
    if not check(founding==null or not founding.is_visible_in_tree(),"Offered a second branch at the same seat"):return false
    var offer:=node("peace-half") as Button
    var other:=node("peace-full") as Button
    if not check(offer!=null and offer.disabled==firm and other!=null and not other.disabled and
        "100" in offer.text and "200" in other.text,"Wrong terms or consent"):return false
    if not await capture_folio("02-terms.png",other):return false
    if not await click("peace-half" if half else "peace-full",true) or not await click("campaign-save-command",true):return false
    var saved:=read_slot()
    var split:String=before.RegionalBranches[0].Split.HistoryId
    var cash:=100 if half else 200
    var claim:Dictionary=saved.RelationshipFacts.filter(func(f):return f.SourceHistoryId==split)[0]
    var ledger:Array=saved.Transactions.filter(func(t):return t.Category=="Voluntary settlement after separation")
    var receipt:Array=saved.History.filter(func(h):return h.Type==("SeparationCompromise" if half else "SeparationRepaid"))
    if not check(saved.FormatVersion==223 and saved.RegionalBranches==before.RegionalBranches and
        claim.ResolvedOn==saved.CurrentDate and receipt.size()==1 and receipt[0].RestrictedTo.size()==2 and
        ledger.size()==2 and ledger[0].Amount==-cash and ledger[1].Amount==cash and
        saved.Choreographies[0].Outcome.HistoryId in receipt[0].RelatedEntityIds,
        "Lost ballot, recipients, claim, transfer or joint performance"):return false
    if not await reload_career() or not await click("campaign-save-command",true):return false
    if not check(saved==read_slot(),"Settlement changed after reload"):return false
    if not await click("nav-group",true) or not await click("read-branches",true):return false
    if not check(node("peace-full")==null and node("peace-half")==null,"A second payment is possible"):return false
    if not await click("peace-receipt-",true,true):return false
    for i in 8:await process_frame
    if not check(node("peace-talk")!=null and node("peace-match")!=null,"Missing meeting or performance"):return false
    if not await capture_folio("03-agreement.png",node("archive-selected-detail")):return false
    if not await click("peace-split",true):return false
    for i in 7:await process_frame
    return check(node("split-terms")!=null and node("split-refusal")!=null,"Previous dispute lost")
