extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    if not check(before.CurrentDate=="2076-07-01" and before.PersonalCareer.EducationSessions==0,
        "Expected the next generation in year 50"):return false
    var votes:Array=before.ClubTransitions[0].AccessReviews
    for inquiry in votes:
        if inquiry.get("Decision")!=null and inquiry.Decision.Implemented!=null and inquiry.Decision.After>=4:
            return check(false,"Expected uninterrupted restrictions")
    if not await capture_folio("01-study.png",node("act-Study")):return false
    if not await click("act-Study",true):return false
    var after:=await read_pointer_save()
    var pupil:Dictionary=after.PersonalCareer
    if not check(after.Organizations==before.Organizations and after.CivicLife==before.CivicLife
        and after.ClubTransitions==before.ClubTransitions and pupil.EducationSessions==1 and
        pupil.Activities.size()==1 and after.Transactions.back().Id==pupil.Activities.back().TransactionId
        and after.Transactions.back().Amount==-12,"Personal tuition reached the wrong account"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Study was lost"):return false
    if not await click("jump-career-path",true):return false
    if not await capture("02-path.png"):return false
    print("GODOT GENERATION STUDY PASS ",choose("EN","RU")," year=50 hearings=",votes.size()," payment=12")
    return true
