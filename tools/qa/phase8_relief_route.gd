extends "phase8_debate_route.gd"

func bench() -> bool:
    if not await click("nav-culture",true):return false
    var tabs:=node("workshop-tabs") as TabContainer
    if not tabs.is_visible_in_tree() and not await click("read-bench",true):return false
    tabs.current_tab=1
    for frame in 6:await process_frame
    return check(node("banner-name-input").is_visible_in_tree(),"The banner workshop did not open")

func order() -> bool:
    if not await bench():return false
    var field:=node("banner-name-input") as LineEdit
    field.text=choose("Wharf gate","Ворота причала")
    field.text_changed.emit(field.text)
    field=node("banner-lettering-input") as LineEdit
    field.text=choose("WHARF","ПРИЧАЛ")
    field.text_changed.emit(field.text)
    (node("banner-width-metres") as SpinBox).value=6
    if not await click("banner-make",true) or not await click("banner-open-booking",true):return false
    if not await click("matchday-book-on-ticket-home-banner",true):return false
    if not await bench() or not await click("banner-book",true):return false
    if not await click("nav-matchday",true):return false
    for frame in 6:await process_frame
    if not await click(choose("24 Jul","24 июля"),false,true):return false
    if not await click("travel-preview-away-rail",true) or not await click("travel-pay-away-rail",true):return false
    if not await dossier() or not await click("relationship-meeting",true):return false
    if not await click("programme-Invite",true) or not await click("programme-Sport",true):return false
    var paid:=await read_pointer_save()
    if not check(not paid.has("StandBreaks") and paid.Banners.size()==1 and paid.Banners[0].WidthMetres==6
        and paid.Banners[0].Bookings.size()==1 and paid.MatchdayPlans.size()==2,"Missing original purchase"):return false
    if not await capture_folio("01-paid.png",node("programme-title")):return false
    return await click("campaign-advance-week",true)

func personal(cover:bool) -> bool:
    if not await click("campaign-career-mode",true):return false
    var pick:=node("career-candidate") as OptionButton
    for i in pick.item_count:
        if pick.get_item_text(i).begins_with(choose("Mikhail Orlov","Михаил Орлов")):
            pick.select(i)
            pick.item_selected.emit(i)
            await process_frame
            break
    if not await click(choose("Begin as Mikhail Orlov","Начать за: Михаил Орлов")):return false
    if not await click("read-day",true):return false
    var before:=await read_pointer_save()
    if not await capture_folio("03-volunteer.png",node("act-cover")):return false
    if cover:
        if not await click("act-cover",true):return false
        var helped:=await read_pointer_save()
        var duty:Dictionary=helped.StandBreaks[0]
        if not check(valid_shift(helped,before,duty),"Incorrect workshop cost"):return false
    var posts:=current_scene.find_children("post-*","Button",true,false)
    if not check(posts.size()>=2,"Missing away match"):return false
    if not await click_button(posts[1]) or not await click("away-day-WithGroup",true,true):return false
    if not await click("campaign-career-mode",true):return false
    return true

func valid_shift(state:Dictionary,before:Dictionary,duty:Dictionary)->bool:
    var work:Dictionary=state.PersonalCareer.Activities.back()
    return (duty.Cover!=null and state.Transactions==before.Transactions and
        state.PersonalCareer.Health==before.PersonalCareer.Health-6 and
        work.Hours==3 and work.RecordId==duty.Cover.Activity)

func run() -> void:
    var dir := "terrace-relief-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe relief slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var cover:=not OS.get_cmdline_user_args().has("--rest")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")) or not await order():return
    var short:=await read_pointer_save()
    if not check(short.FormatVersion>=97 and short.StandBreaks.size()==1 and short.StandBreaks[0].Cover==null,
        "Expected a dated break after the cup"):return
    if not await reload_career() or not await dossier() or not await capture_folio("02-short.png",node("duty-heading")):return
    if not check(node("duty-move-20260724")==null,"An understaffed trip accepted the cloth"):return
    if not await personal(cover) or not await click("nav-matchday",true):return
    for frame in 6:await process_frame
    if find_button("ticket-duty-short",true)==null:
        if not await click(choose("10 Jul","10 июля"),false,true):return
    var target:=node("ticket-duty-short") as Button
    var stage:=node("matchday-stand-stage")
    var label:=node("stand-crew-short-"+short.Banners[0].Id.replace("-","")) as Label
    if not check(stage!=null and not stage.has_meta("rail_artifact") and label!=null and label.is_visible_in_tree() and
        choose("1 of 2","1 из 2") in label.text,"A short-handed crew displayed the cloth"):return
    for frame in 7:await process_frame
    if not check(target!=null and target.size.x>150 and target.size.y<=95,
        "Unusable ticket notice "+str(target.size if target!=null else Vector2.ZERO)):return
    var area:=target.get_parent()
    while area!=null and not area is ScrollContainer:area=area.get_parent()
    if not check(area!=null,"Missing ticket scroll"):return
    area.scroll_vertical+=roundi(target.global_position.y-area.global_position.y-area.size.y*0.68)
    for frame in 5:await process_frame
    if not check(area.get_global_rect().encloses(target.get_global_rect()),"Off-screen ticket action"):return
    if not await capture("03a-ticket.png"):return
    if not check(area.get_global_rect().encloses(label.get_global_rect()),"The carrier forecast is outside the visible spread"):return
    if not await click("ticket-duty-short",true):return
    if not await capture_folio("04-options.png",node("bench-duty-heading")):return
    var previous:=await read_pointer_save()
    if cover:
        if not await click("bench-duty-move-20260724",true):return
    elif not check(node("bench-duty-move-20260724")==null,"Not enough carriers"):return
    var selected:=await read_pointer_save()
    if not check(selected.Transactions==previous.Transactions and (selected.StandBreaks[0].Move!=null)==cover,
        "Changed the wrong order or charged twice"):return
    if not await reload_career():return
    for i in 3:
        if not await click("campaign-advance-week",true):return
    var away:=await read_pointer_save()
    var cloth:Dictionary=away.Banners[0]
    var duty:Dictionary=away.StandBreaks[0]
    var home:Dictionary=away.MatchdayPlans.filter(func(p):return p.FixtureId==duty.First.Value and p.OrganizationId==duty.Group.Value)[0]
    var trip:Dictionary=away.MatchdayPlans.filter(func(p):return p.OrganizationId==duty.Group.Value and p.OptionId=="away-rail")[0]
    if not check(home.Outcome.AttendeeIds.size()==1 and not duty.Member.Value in home.Outcome.AttendeeIds and
        trip.Outcome.AttendeeIds.has(duty.Member.Value)==cover and (duty.Closed!=null)==cover and duty.Review!=null and
        cloth.Appearances.size()==int(cover) and (cloth.Condition<100)==cover,"Attendance, wear or return mismatch"):return
    for receipt in [cloth.TransactionId,home.TransactionId,trip.TransactionId]:
        if not check(away.Transactions.filter(func(t):return t.Id==receipt).size()==1,"Repeated debit"):return
    if not await dossier() or not await capture_folio("05-review.png",node("duty-heading")):return
    if not await click("campaign-advance-week",true):return
    var saved:=await read_pointer_save()
    if not check(saved.CurrentDate=="2026-08-05","Unexpected return date "+saved.CurrentDate):return
    if not await reload_career() or not await dossier():return
    var done:=await read_pointer_save()
    if not check(done==saved,"Return lost on reload"):return
    var closed:Dictionary=done.StandBreaks[0]
    if not check(closed.Closed!=null and done.History.filter(func(h):return h.Type=="StandDutyReturn").size()==1,
        "Return missing or repeated"):return
    if not await click("duty-minutes",true):return
    var paper:=node("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==closed.Closed.Value.replace("-",""),"Wrong review record"):return
    if not await capture_folio("06-back.png",paper) or not check(await read_pointer_save()==done,"Changed after reload"):return
    print("GODOT RELIEF PASS ",choose("EN","RU")," ",root.size," cover=",cover," away=",trip.Outcome.AttendeeIds.size()," appearances=",cloth.Appearances.size())
    root.close_requested.emit()
