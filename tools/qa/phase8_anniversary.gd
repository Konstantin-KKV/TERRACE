extends "phase8_vacancy_ballot.gd"

func charter()->bool:
    if not await click("nav-group",true):return false
    var book:=node("group-register") as FoldableContainer
    if not check(book!=null,"Missing group register"):return false
    book.folded=false
    for frame in 4:await process_frame
    return await click("group-register-page-0",true)

func capacity(before:Dictionary)->bool:
    var food:=OS.get_cmdline_user_args().has("--charity")
    var owner:String=before.SelectedOrganizationId
    var kind:="Charity" if food else "Culture"
    var fee:=60 if food else 35
    if not await charter():return false
    var origin:=node("anniversary-source") as Button
    var future:=node("anniversary-next") as Label
    if not check(origin!=null and origin.text.contains("2026") and future!=null and future.text.contains("2027") and
        node("anniversary-Culture")!=null and node("anniversary-Charity")!=null and
        future.text.contains(choose("First anniversary","Первая годовщина")),"Missing birthday offer or source"):return false
    if not await capture_folio("01-choice.png",future) or not await click("anniversary-"+kind,true):return false
    if not await click("campaign-save-command",true) or not await reload_career() or not await charter():return false
    var booked:=read_slot()
    var row:Array=booked.CommunityEvents.filter(func(s):return s.OrganizationId==owner and s.ScheduledOn==before.CurrentDate)
    var label:=node("anniversary-record") as Label
    if not check(label!=null and label.text.contains(choose("Booked","Оплачено")) and node("anniversary-Culture")==null and
        row.size()==1 and int(row[0].Cost)==fee and row[0].EventDate=="2027-07-01" and
        row[0].get("Outcome")==null,"Paid receipt or duplicate action"):return false
    if not await capture_folio("02-paid.png",label):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await charter():return false
    var after:=read_slot()
    var session:Dictionary=after.CommunityEvents.filter(func(s):return s.Id==row[0].Id)[0]
    var done:=node("anniversary-record") as Label
    if not check(done!=null and done.text.contains(choose("Attended","Пришло")) and session.get("Outcome")!=null and
        session.Outcome.Impact>0 and session.Outcome.CollectibleId!=null and
        after.Transactions.filter(func(t):return t.Id==session.TransactionId and t.Amount==-fee).size()==1,"Missing report or wrong payment"):return false
    if not await capture_folio("03-held.png",done) or not await click("anniversary-report",true):return false
    print("GODOT ANNIVERSARY PASS ",kind," fee=",fee," attendance=",session.Outcome.Participants.size()," impact=",session.Outcome.Impact)
    return true
