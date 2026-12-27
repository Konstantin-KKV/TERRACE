extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var jobs:=["SportsHall","CommunityDesk","ArchiveRoom","CopyDesk"]
    var job:=""
    for field in jobs:
        if "--"+field in flags:job=field
    var i:=jobs.find(job)
    if not check(i>=0,"Missing field"):return false
    var pay:int=[32,34,32,36][i]
    if not await click("read-day",true):return false
    var button:=find_button("civil-"+job,true)
    if not check(button!=null and button.get_meta("first_pay_cents")==pay*100 and
        button.get_meta("wed")==[5,6,8,6][i] and button.get_meta("fri")==[8,6,5,5][i],"Wrong quote "+job):return false
    if not await capture_folio("01-terms.png",button) or not await click("civil-"+job,true):return false
    if not await capture_folio("02-assignment.png",node("civil-examples")):return false
    if not await click("campaign-save-command",true):return false
    var signed:=read_slot()
    if not check(signed.FormatVersion==209 and signed.Transactions==before.Transactions and
        signed.PersonalCareer.Postings[0].Job==i+2 and signed.PersonalCareer.Postings[0].Work.First.Source!=
        signed.PersonalCareer.Postings[0].Work.Latest.Source,"Paid on signature or wrong work"):return false
    if not await reload_career():return false
    for week in 5:
        if not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true):return false
    var paid:=read_slot()
    var wages:Array=paid.Transactions.slice(before.Transactions.size()).filter(func(t):return t.Category=="Personal: Weekly pay")
    if not check(wages.size()==5 and wages.slice(1).all(func(t):return t.Amount==pay),"Four pay weeks missing"):return false
    if not await click("read-day",true) or not check(node("civil-active")==null and find_button("civil-"+job,true)==null,"Reused work or extended the job"):return false
    if not await click("read-personal-money",true) or not await capture_folio("03-pay.png",node("journal-page")):return false
    if not await reload_career() or not check(paid==read_slot(),"Payroll changed on load"):return false
    print("GODOT EARNED POST PASS ",root.size," ",choose("EN","RU")," ",job," pay ",pay)
    return true
