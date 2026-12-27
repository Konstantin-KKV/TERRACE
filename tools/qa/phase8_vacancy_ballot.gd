extends "phase73_balance_route.gd"

func read_handover(path:String)->bool:
    if not await click("nav-group",true):return false
    var book:=node("group-register") as FoldableContainer
    if not check(book!=null,"Missing group register"):return false
    book.folded=false
    for frame in 4:await process_frame
    if not await click("group-register-page-0",true):return false
    var vote:=node("office-handover") as Label
    if not check(vote!=null and vote.text.contains(choose("2 candidates","Кандидатов 2")),"Missing election count"):return false
    return await capture_folio(path,vote)

func capacity(before:Dictionary)->bool:
    var backed:=OS.get_cmdline_user_args().has("--backed")
    var holder:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0]
    var outcome:Dictionary=before.LeadershipDecisions.back().Outcome
    var expected:="30000000-0000-0000-0000-000000000005" if backed else "30000000-0000-0000-0000-000000000004"
    if not check(outcome.LeaderId==expected and holder.LeaderId==expected,"Wrong winner or officeholder"):return false
    if not await read_handover("01-charter.png"):return false
    var record:=""+(node("office-handover") as Label).text
    var seats:=int(outcome.Ballots.size())
    if not check(seats in [2,3,5] and (seats==2)==record.contains(choose("tied vote","поровну")) and
        (seats==3)==record.contains(choose("Weighted votes","С учётом веса голосов")),"Wrong ballot rule"):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await read_handover("02-reload.png"):return false
    var after:=read_slot()
    var row:Array=after.History.filter(func(r):return r.Type=="VacancyShortlist")
    if not check(row.size()==1 and row[0].RestrictedTo==[after.SelectedOrganizationId] and
        after.LeadershipDecisions==before.LeadershipDecisions and after.CurrentDate=="2027-07-11" and
        record==(node("office-handover") as Label).text,"Reopened election, changed holder or exposed shortlist"):return false
    print("GODOT HANDOVER PASS ",record)
    return true
