extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var away:=OS.get_cmdline_user_args().has("--away")
    var owner:String=before.SelectedOrganizationId
    var source:Dictionary=before.Organizations.filter(func(o):return o.Id==owner)[0]
    var expected:=106.20 if away else 73.60
    var purpose:="away-travel" if away else "local-banner"
    var invoice:="match-grant-away-20260724" if away else "match-grant-home-20260710"
    if not await click("nav-records",true) or not await click("read-audit",true):return false
    var book:=node("match-grant-book")
    if not check(book!=null and book.is_visible_in_tree() and node("budget-expense-options").get_child_count()==0 and
        node(invoice)==null,"Unfunded receipt or wrong region"):return false
    if not await capture_folio("01-before.png",book) or not await click("budget-collect-"+purpose,true):return false
    for frame in 4:await process_frame
    var button:=node(invoice) as Button
    if not check(button!=null and button.is_visible_in_tree() and "60" in button.text and
        (("106" in button.text) if away else ("73" in button.text)),"Missing quotation"):return false
    var terms:=node("match-grant-line-"+("20260724" if away else "20260710")) as Label
    if not check(terms!=null and terms.size.x>400 and terms.size.y<80 and button.size.y<80 and
        book.size.y<root.size.y*0.48,"Claim terms wrapped vertically or overflow the page"):return false
    if not await capture_folio("02-claim.png",button) or not await click(invoice,true):return false
    for frame in 4:await process_frame
    if not check(node(invoice)==null and node("match-grant-receipt")!=null,"Duplicate reimbursement available"):return false
    if not await capture_folio("03-settled.png",book):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    var group:Dictionary=after.Organizations.filter(func(o):return o.Id==owner)[0]
    var payments:Array=after.Transactions.filter(func(t):return t.Category=="Matchday reimbursement" and t.Destination==owner)
    var receipts:Array=after.History.filter(func(r):return r.Type=="MatchdayGrantSettled")
    if not check(after.FormatVersion==100 and is_equal_approx(group.Cash,source.Cash+60) and
        payments.size()==1 and payments[0].Amount==60 and receipts.size()==1 and receipts[0].RestrictedTo==[owner] and
        after.Transactions.slice(0,before.Transactions.size())==before.Transactions and after.MatchdayPlans==before.MatchdayPlans,
        "Release, privacy or original invoice did not reconcile"):return false
    if not await click("nav-records",true) or not await click("read-audit",true) or not await click("match-grant-receipt",true):return false
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and detail.is_visible_in_tree() and choose("reimbursed 60","возмещено 60") in detail.text and
        choose("Attended ","Пришли ")+("3" if away else "4") in detail.text and ("46" if away else "13") in detail.text,
        "No original payment or net expense in receipt "+str(detail.text if detail else "none")):return false
    if not await capture_folio("04-receipt.png",detail):return false
    print("GODOT MATCH GRANT PASS ",choose("EN","RU")," ",root.size," away=",away," cost=",expected," moved=60 receipts=1 reload=1")
    return true
