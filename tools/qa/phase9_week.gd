extends "phase8_platform_route.gd"

func open_book()->bool:
    if not await click("read-day",true):return false
    for frame in 7:await process_frame
    var book:=platform_control("personal-week") as FoldableContainer
    if not check(book!=null,"Missing week"):return false
    if book.folded:
        if OS.get_cmdline_user_args().has("--keyboard"):
            book.grab_focus()
            await step(KEY_ENTER)
        else:
            var point:=book.get_global_rect().position+Vector2(42,12)
            for down in [true,false]:
                var event:=InputEventMouseButton.new()
                event.button_index=MOUSE_BUTTON_LEFT
                event.button_mask=MOUSE_BUTTON_MASK_LEFT if down else 0
                event.position=point
                event.global_position=point
                event.pressed=down
                root.push_input(event,true)
    for frame in 7:await process_frame
    if not check(not book.folded and platform_control("week-time")!=null,"Cannot expand week"):return false
    for i in 7:
        var button:=find_button("week-date-"+str(i),true)
        if not check(button and button.accessibility_name!="" and root.get_visible_rect().encloses(button.get_global_rect()),
            "Missing day "+str(i)):return false
    return true

func contribution(before:Dictionary)->bool:
    if not await open_book():return false
    var flags:=OS.get_cmdline_user_args()
    var family:=flags.has("--family")
    var permit:=flags.has("--permit")
    var selected:=4 if permit else (3 if family else 2)
    if not await click("week-date-"+str(selected),true):return false
    for frame in 5:await process_frame
    var cell:=find_button("week-date-"+str(selected),true)
    var hours:=platform_control("week-time") as Label
    var income:=platform_control("week-income") as Label
    if not check(cell.button_pressed and income and hours and str(cell.get_meta("free")) in hours.text
        and (permit or platform_control("week-progress")!=null),"Unclear date, aim or available hours"):return false
    print("WEEK ",hours.text," / ",income.text)
    if not await capture("01-week.png"):return false
    if not check(before==await read_pointer_save(),"Reading the week changed play"):return false
    if permit:
        var earlier:=platform_control("week-earlier") as Label
        if not check(earlier and "62" in earlier.text and find_button("week-date-1",true).get_meta("deadline"),
            "No warning about an earlier filing deadline"):return false
        if not await click("week-advance",true):return false
        var hold:=await read_pointer_save()
        if not check(hold.CurrentDate=="2026-07-10" and hold.PersonalCareer.Trips.size()==1 and
            not find_button("trip-AwayRail",true).disabled,"Protected week skipped the permit date"):return false
        return await capture_folio("02-held.png",platform_control("career-fixture-page"))
    if family:
        if not check(cell.get_meta("free")==1 and choose("Family visit","Семейная встреча") in hours.text and
            choose("household","быт") in income.text,"Missing prepaid family time"):return false
        if not await click("week-advance",true):return false
        var sunday:=await read_pointer_save()
        if not check(sunday.CurrentDate=="2026-10-04" and
            sunday.PersonalCareer.Activities.size()==before.PersonalCareer.Activities.size()+1,
            "Missing prepaid visit"):return false
        if not await reload_career() or not await open_book():return false
        return check(sunday==await read_pointer_save(),"Visit repeated on reload")
    if not await click("week-review-visit",true):return false
    var door:=find_button("city-attend",true)
    if not check(door and door.disabled and (platform_control("city-type") as OptionButton).selected==1,
        "Expected a future print session, no early fee"):return false
    if not await capture("02-future.png") or not await open_book():return false
    if not check(find_button("week-date-2",true).button_pressed and before==await read_pointer_save(),
        "Returning lost the date or charged a fee"):return false
    if not await click("week-advance",true):return false
    var arrived:=await read_pointer_save()
    if not check(arrived.CurrentDate=="2026-11-04" and not arrived.PersonalCareer.get("CityVisits",[]),
        "Week navigation booked a visit"):return false
    if not await open_book() or not await click("week-review-visit",true):return false
    if not await click("city-attend",true) or not await open_book():return false
    var attended:=await read_pointer_save()
    var visit:Dictionary=attended.PersonalCareer.CityVisits.back()
    if not check(visit.On==arrived.CurrentDate and visit.Activity==0 and
        attended.Transactions.size()==arrived.Transactions.size()+1 and
        attended.Transactions.back().Id==visit.Payment and attended.Transactions.back().Amount==-3 and
        find_button("week-date-0",true).get_meta("free")==5 and find_button("week-review-visit",true)==null,
        "Visit, ledger or spent hours disagree"):return false
    if not await capture("03-attended.png") or not await click("week-goal",true):return false
    var picker:=platform_control("career-direction-picker") as OptionButton
    if not check(picker and picker.has_focus(),"Goal link lost its target"):return false
    await step(KEY_SPACE)
    for i in picker.item_count:
        if picker.get_popup().get_focused_item()==0:break
        await step(KEY_UP)
    await step(KEY_ENTER)
    for frame in 5:await process_frame
    if not check(picker.get_selected_id()==0,"No pause selected"):return false
    if not await click("career-direction-save",true):return false
    var paused:=await read_pointer_save()
    if not check(paused.PersonalCareer.Aims.back().Aim==0 and paused.Transactions==attended.Transactions,
        "Changing goals charged a fee or failed"):return false
    if not await reload_career() or not await open_book():return false
    if not check(platform_control("week-progress")==null and paused==await read_pointer_save(),
        "Reload revived a paused goal"):return false
    print("WEEK VISIT PASS ",visit.On," payment ",attended.Transactions.back().Amount)
    return await capture("04-paused.png")
