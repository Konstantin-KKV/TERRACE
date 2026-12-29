extends "phase73_balance_route.gd"

# Compare the same stamp, people and proposal with different live permissions.
func capacity(before:Dictionary)->bool:
    var spoken:=OS.get_cmdline_user_args().has("--open")
    if not await open_local_plate():return false
    if find_button("motif-Submit",true) and not await click("motif-Submit",true):return false
    if not await click("motif-Programme",true):return false
    var vote:=await read_pointer_save()
    var record:Dictionary=vote.MotifReviews.back()
    var actor:String=before.PersonalCareer.CharacterId.Value
    var member:Array=record.Voices.filter(func(v):return v.Voter.Value==actor)
    var pay:=node("matchday-choreography-commit") as Button
    if not check(member.size()==1 and member[0].Position==(2 if spoken else 0) and pay.disabled==spoken and
        vote.Transactions==before.Transactions and record.Voices.size()==4 and vote.PersonalCareer.Descriptions==before.PersonalCareer.Descriptions,
        "An old declaration overrode current permission or a free vote took money"):return false
    if not await capture_folio("01-verdict.png",node("motif-hearing")):return false
    if not spoken:
        if not await click("matchday-choreography-commit",true):return false
        var paid:=await read_pointer_save()
        if not check(paid.Transactions.size()==vote.Transactions.size()+1 and paid.Choreographies.size()==1,
            "The accepted artwork was not ordered once"):return false
        vote=paid
    if not await reload_career() or not check(vote==await read_pointer_save(),"Minutes or order changed"):return false
    print("GODOT DISCLOSURE PASS ",root.size," open=",spoken," orders=",vote.Choreographies.size())
    return true

func open_local_plate()->bool:
    if not await click("nav-culture",true):return false
    if not find_button("workshop-review-saved-design",true):
        if not await click("design-projects",true):return false
        var projects:=current_scene.find_child("project-register",true,false) as Window
        var opener:=node("project-open") as Button
        if not check(projects!=null and opener!=null and not opener.disabled,"Missing workshop project"):return false
        opener.grab_focus()
        for i in 6:await process_frame
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.keycode=KEY_ENTER
            event.pressed=down
            projects.push_input(event)
            await process_frame
        for i in 12:await process_frame
    if not await click("workshop-review-saved-design",true):return false
    return true
