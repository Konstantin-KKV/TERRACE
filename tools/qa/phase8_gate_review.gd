extends "phase73_balance_route.gd"

func gate_button(window:Window,key:String)->bool:
    var button:=node(key) as Button
    if not check(button!=null and button.is_visible_in_tree() and not button.disabled,"Missing "+key):return false
    button.grab_focus()
    await process_frame
    var called:=[false]
    button.pressed.connect(func():called[0]=true,CONNECT_ONE_SHOT)
    for pressed in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_SPACE
        event.pressed=pressed
        window.push_input(event)
        await process_frame
    return check(called[0],"Did not activate "+key)

func stand_gate(refund:bool,alone:bool)->bool:
    var initial:=read_slot()
    var game:String=initial.PersonalCareer.Trips[0].FixtureId.Value.replace("-","")
    if not await click("campaign-career-mode",true) or not await click("nav-matchday",true):return false
    var buttons:=node("fixture-binding").find_children("*","Button",true,false)
    var found:=false
    for b in buttons:
        if b.has_meta("fixture_id") and b.get_meta("fixture_id")==game:
            found=true
            if not b.button_pressed and not await click_button(b):return false
            break
    if not check(found,"Played fixture missing"):return false
    var stage:=node("matchday-stand-stage")
    var label:=node("stand-gate-record") as Label
    var place:=0 if refund else (1 if alone else -1)
    var ballot:=0 if refund else (1 if alone else 2)
    if not check(stage!=null and label!=null and stage.get_meta("known_group")==(-1 if refund else 1)
        and stage.get_meta("known_independent")==int(alone) and stage.get_meta("known_abstentions")==ballot
        and stage.get_meta("known_pledged")==(0 if refund else 2),"Missing group, ordinary entry or vote"):return false
    if not await capture_folio("04-gate.png",label):return false
    if not await click("stand-open-review",true):return false
    for i in 5:await process_frame
    var window:=current_scene.find_child("stand-review",true,false) as Window
    var row:=node("review-gate-record") as Label
    if not check(window!=null and window.visible and window.size==Vector2i(root.get_visible_rect().size) and row!=null and row.text==label.text
        and (choose("Separate entries ","Прошли отдельно ")+str(int(alone))) in row.text,"Stand lost admission evidence"):return false
    var bounds:=Rect2(Vector2.ZERO,window.size)
    for id in ["review-light","review-close","review-play","review-moment","review-previous","review-next","review-gate-record"]:
        if not check(bounds.encloses(node(id).get_global_rect()),"Off-screen review control "+id):return false
    if not await gate_button(window,"review-next"):return false
    for i in 6:await process_frame
    if not check(stage.get_meta("ordinary_place",99)==place and stage.get_meta("background_marks",0)>0 and
        stage.get_meta("crowd_is_illustrative",false),"Unaccounted public place"):return false
    print("STAND ILLUSTRATION ",stage.get_meta("background_marks")," fraction=",stage.get_meta("public_fraction"))
    if not await capture("05-entrance.png"):return false
    if not await gate_button(window,"review-next"):return false
    for i in 4:await process_frame
    if not check(stage.get_meta("ordinary_place",99)==place,"Paid position lost during play"):return false
    if not await capture("06-play.png") or not await gate_button(window,"review-close"):return false
    for i in 4:await process_frame
    var after:=await read_pointer_save()
    if not check(after.Transactions==initial.Transactions and after.PassportStamps==initial.PassportStamps and
        after.ClubTransitions==initial.ClubTransitions and after.MatchdayPlans==initial.MatchdayPlans,
        "Replay rewrote admission or ballot"):return false
    print("GODOT STAND GATE PASS ",choose("EN","RU")," ",root.size," place=",place," protest=",ballot)
    return true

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
