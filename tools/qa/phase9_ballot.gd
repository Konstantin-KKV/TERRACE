extends "phase8_platform_route.gd"

# The five-year unmodified seed-99 council save failed to open on c223eb4e.
func contribution(before:Dictionary)->bool:
    var bids:Array=before.MembershipCandidacies.filter(func(b):return b.get("Article")!=null)
    if not check(before.CurrentDate=="2031-07-01" and not bids.is_empty(),"Missing historical nomination"):return false
    var source:String=bids[0].Article.Motion.Value
    var motions:Array=before.History.filter(func(h):return h.Id==source and h.Type=="PolicySettled")
    if not check(motions.size()==1 and motions[0].RelatedEntityIds.size()==2,"Expected the members' record"):return false
    var subject:String=motions[0].RelatedEntityIds[0]
    var duty:Array=before.PersonalCareer.Duties.filter(func(d):return d.Group.Value==bids[0].OrganizationId and d.Subject==subject and d.get("Ballot")!=null and d.Day==motions[0].Date)
    if not check(duty.size()==1,"No deciding vote"):return false
    if not await click("read-duties",true) or not await capture("01-vote.png"):return false
    if not await click("read-membership",true) or not await capture("02-members.png"):return false
    if not await click("campaign-save-command",true):return false
    if not check(read_slot()==before,"Inspecting vote altered the save"):return false
    if not await reload_career() or not await click("campaign-advance-day",true):return false
    if not await click("campaign-save-command",true):return false
    var after:=read_slot()
    if not check(after.CurrentDate=="2031-07-02" and after.MembershipCandidacies.has(bids[0]) and
        after.PersonalCareer.Duties.has(duty[0]) and after.History.has(motions[0]),"Lost the source after a day"):return false
    if not await reload_career() or not await click("campaign-save-command",true):return false
    if not check(read_slot()==after,"Second load changed the campaign"):return false
    print("P9 BALLOT PASS ",after.CurrentDate," ",FileAccess.get_sha256(save_path))
    return true
