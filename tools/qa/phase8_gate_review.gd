extends "phase73_balance_route.gd"

func gate_review(refund:bool,alone:bool)->bool:
    for i in 2:
        if not await click("campaign-advance-week",true):return false
    var state:=await read_pointer_save()
    var decision:Dictionary=state.ClubTransitions[0].AccessReviews[0].Decision
    var data:Dictionary=decision.Indicators
    var gate:Dictionary=data.Gate
    var paid:=13 if refund else 20
    var inside:=1 if alone else 0
    var back:=paid if refund else 0
    if not check(state.FormatVersion==157 and state.CurrentDate=="2026-07-25" and
        decision.EffectiveOn=="2026-08-05" and gate.Charged==paid and gate.Credits==back and
        gate.Tickets==1 and gate.Independent==inside and gate.Shared==0 and
        gate.Returned==int(refund) and gate.Unused==1-inside-int(refund) and
        data.Attendance==(0 if refund else 1+inside),"Wrong reviewed admissions or credited share"):
        print(data)
        return false
    var docs:Array=state.History.filter(func(r):return r.Id==decision.Record.Value)
    if not check(docs.size()==1 and docs[0].RelatedEntityIds.size()==5 and
        docs[0].RelatedEntityIds[4]==gate.Seal and state.PersonalCareer.CharacterId.Value not in docs[0].RelatedEntityIds,
        "Broken public evidence or personal reference"):return false
    if not await reload_career() or not await click("campaign-career-mode",true):return false
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var totals:=node("access-attendance") as Label
    var amount:=choose("retained ","осталось у клуба ")+str(paid-back)
    var visit:=choose("alone ","отдельно ")+str(inside)
    if not check(totals!=null and visit in totals.text and amount in totals.text and
        "Mikhail" not in totals.text and (choose("Refunds strengthened","Возвраты стали") in totals.text)==refund,
        "Missing public result or private details in it"):return false
    if not await capture_folio("04-review.png",totals):return false
    if not await click("access-ruling",true):return false
    for i in 5: await process_frame
    var note:=node("archive-selected-detail") as Label
    if not check(note!=null and amount in note.text and visit in note.text and "Mikhail" not in note.text and
        node("archive-open-document").get_meta("history_id","")==decision.Record.Value.replace("-",""),
        "Decision did not open its original evidence"):return false
    if not await capture_folio("05-archive.png",note):return false
    print("GODOT GATE REVIEW PASS ",choose("EN","RU")," ",root.size," visits=",int(data.Attendance)," net=",paid-back," reload=3")
    return true
