extends "phase73_balance_route.gd"

# Load a completed three-season run. The old book may or may not have suspended
# already. Its old cash and original entries must not be revised on load.
func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var source:Dictionary=before.Organizations.filter(func(o):return o.Id==owner)[0]
    var expected:String="Peta skela" if OS.get_cmdline_user_args().has("--promoted") else "Die Klappstühle"
    var years:Array=before.Seasons.filter(func(s):return s.get("CompletedOn")!=null and source.ClubId in s.ParticipantClubIds)
    var stayed:bool=years.size()==3 and years[0].CompetitionId==years[1].CompetitionId
    var older:Array=before.History.filter(func(r):return r.Type=="MembershipDuesPaused" and owner in r.RelatedEntityIds)
    if not check(source.Name==expected and years.size()==3 and stayed==(expected=="Die Klappstühle") and
        before.CurrentDate=="2029-06-30" and older.size()<=1,"Wrong country, division or review date"):return false
    if not await click("nav-records",true) or not await click("read-audit",true):return false
    var label:=node("budget-projection") as Label
    if not check(label!=null and label.is_visible_in_tree() and choose("Collection paused","Сбор приостановлен") in label.text and
        "01.07.2029" in label.text and choose("Dues 0","Взносы 0") in label.text and
        node("budget-expense-options").get_child_count()==0,"No reserve decision in the budget"):return false
    for frame in 5:await process_frame
    # The window may downscale a 1920-wide canvas. Compare controls in
    # canvas coordinates with the actual clipping parent, before any scroll.
    var clip:=label.get_parent()
    while clip!=null and not clip is ScrollContainer:clip=clip.get_parent()
    if not check(clip!=null,"Missing records viewport"):return false
    var bounds:Rect2=clip.get_global_rect().intersection(root.get_visible_rect())
    if not await capture("01-forecast.png"):return false
    if not check(bounds.encloses(label.get_global_rect()) and bounds.encloses(node("match-grant-receipt").get_global_rect()),
        "Budget opens below the fold"):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    var cash:Dictionary=after.Organizations.filter(func(o):return o.Id==owner)[0]
    var paused:Array=after.History.filter(func(r):return r.Type=="MembershipDuesPaused" and owner in r.RelatedEntityIds)
    if not check(after.CurrentDate=="2029-07-01" and is_equal_approx(cash.Cash,source.Cash) and
        after.Transactions.slice(0,before.Transactions.size())==before.Transactions and paused.size()==1 and paused[0].RestrictedTo==[owner] and
        ((older.size()==1 and paused==older) or (older.is_empty() and paused[0].Date=="2029-07-01")) and
        after.Transactions.filter(func(t):return t.Date=="2029-07-01" and t.Category=="Membership dues" and t.Destination==owner).is_empty(),
        "The review changed the past, lost the original decision or moved money"):return false
    if not await click("nav-records",true) or not await click("read-audit",true) or not await click("match-grant-receipt",true):return false
    var receipt:=node("archive-selected-detail") as Label
    if not check(receipt!=null and choose("reimbursed ","возмещено ")+"45" in receipt.text,"Lost 2026 receipt"):return false
    if not await capture_folio("02-receipt.png",receipt):return false
    print("GODOT CIRCUIT DUES PASS ",choose("EN","RU")," ",root.size," stayed=",stayed," years=3 old=1 pause=1 paid=0 reload=1")
    return true
