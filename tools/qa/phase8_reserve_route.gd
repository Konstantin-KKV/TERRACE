extends "phase73_balance_route.gd"

# The same pre-review saves can exercise current rules and prove that the
# September balances and already-filed transaction history are preserved.
func contribution(before:Dictionary)->bool:
    var low:=OS.get_cmdline_user_args().has("--spend")
    var group:String=before.SelectedOrganizationId
    var person:String=before.PersonalCareer.CharacterId.Value
    if not check(before.CurrentDate=="2028-09-30","Wrong campaign day"):return false
    if not await click("read-day",true):return false
    var quote:=node("career-member-dues") as Label
    if not check(quote!=null and quote.is_visible_in_tree() and
        (choose("Collection paused","Сбор приостановлен") in quote.text)!=low and
        (("9,2" in quote.text or "9.2" in quote.text)==low),"Wrong assessment "+str(quote.text if quote else "none")):return false
    if not await capture_folio("01-household.png",node("career-work-register")):return false
    if not await click("campaign-career-mode",true) or not await click("nav-records",true) or not await click("read-audit",true):return false
    var plan:=node("budget-projection") as Label
    if not check(plan!=null and plan.is_visible_in_tree() and (choose("Collection paused","Сбор приостановлен") in plan.text)!=low
        and (("36.8" in plan.text or "36,8" in plan.text)==low) and "9.2" not in plan.text and "9,2" not in plan.text,
        "Incorrect or private group forecast "+str(plan.text if plan else "none")):return false
    if not await capture_folio("02-budget.png",plan):return false
    if not await click("campaign-career-mode",true) or not await click("campaign-advance-day",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var settled:=await read_pointer_save()
    var personal:Array=settled.Transactions.filter(func(t):return t.Date=="2028-10-01" and t.Category=="Personal: Member contribution" and t.Source==person)
    var combined:Array=settled.Transactions.filter(func(t):return t.Date=="2028-10-01" and t.Category=="Membership dues" and t.Destination==group)
    var pauses:Array=settled.History.filter(func(r):return r.Type=="MembershipDuesPaused" and group in r.RelatedEntityIds)
    if not check(settled.CurrentDate=="2028-10-01" and settled.Transactions.slice(0,before.Transactions.size())==before.Transactions,
        "Rewrote prior payments"):return false
    if low:
        if not check(personal.size()==1 and is_equal_approx(personal[0].Amount,-9.2) and combined.size()==1 and
            is_equal_approx(combined[0].Amount,36.8) and pauses.is_empty(),"Unpaired personal and group payments"):return false
    elif not check(personal.is_empty() and combined.is_empty() and pauses.size()==1 and pauses[0].RestrictedTo==[group],
        "A protected month moved money or lost its minute"):return false
    if not await click("read-day",true) or not await capture_folio("03-reload.png",node("career-work-register")):return false
    print("GODOT RESERVE PASS ",choose("EN","RU")," ",root.size," spend=",low," private=",personal.size(),
        " combined=",combined.size()," pause=",pauses.size()," reload=1")
    return true
