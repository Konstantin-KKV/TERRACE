extends "matchday_pointer_route.gd"

func run() -> void:
    var isolated := "terrace-culture-city-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Private profile missing."): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Start scene unavailable."): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")): return
    if not await click(choose("Personal career","Личная карьера")): return
    var circles := OS.get_cmdline_user_args().has("--circle")
    var who := "Nikita Lebedev" if circles else "Aida Karimova"
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(who):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as ","Начать за: ") + who): return
    if OS.get_cmdline_user_args().has("--civil"):
        await civil_route(OS.get_cmdline_user_args().has("--parcels"))
        return
    if not await click("read-city-life",true): return
    if circles:
        await run_circle()
        return
    var agenda := current_scene.find_child("city-calendar",true,false) as ItemList
    if not check(agenda != null and agenda.item_count == 6,"Two-week city programme missing."): return
    var filter := current_scene.find_child("city-type",true,false) as OptionButton
    filter.select(1)
    filter.item_selected.emit(1)
    await process_frame
    await process_frame
    filter = current_scene.find_child("city-type",true,false) as OptionButton
    agenda = current_scene.find_child("city-calendar",true,false) as ItemList
    if not check(agenda.item_count == 2,"Activity filter lost the weekly slots."): return
    filter.select(0)
    filter.item_selected.emit(0)
    await process_frame
    await process_frame
    if not await capture("01-print.png") or not await click("city-attend",true): return
    if not check(not find_button("city-attend",true) and current_scene.find_child("city-speaker",true,false),
        "A second expense was offered or no print host stayed."): return
    if not await capture("02-visit.png") or not await click("city-stay",true): return
    if not await capture("02b-shift.png") or not await click("city-payment",true): return
    if not await capture("03-charge.png") or not await click("read-city-life",true): return
    if not await click("city-meeting",true) or not await capture("04-meeting.png"): return
    if not await click("city-follow-up",true) or not await capture("04b-work.png"): return
    var detail := current_scene.find_child("career-path-detail",true,false)
    var work_id := str(detail.get_meta("history_id",""))
    if not check(not work_id.is_empty() and current_scene.find_child("city-follow-up",true,false) == null,
        "The shift link did not leave the introductory meeting."): return
    for day in 3:
        if not await click(choose("+1 day","+1 день")): return
    if not await click("read-city-life",true) or not await capture("05-park.png"): return
    if not await click("city-attend",true): return
    if not await capture("05b-class.png") or not await click("city-leave",true): return
    var snapshot := await read_pointer_save()
    var visits: Array = snapshot.PersonalCareer.CityVisits
    if not check(visits.size() == 2 and visits[0].Payment != visits[1].Payment,"Unexpected city visit trail."): return
    var fees: Array = snapshot.Transactions.filter(func(t): return t.Category=="Personal: City session")
    if not check(fees.size() == 2 and fees[0].Amount == -3 and fees[1].Amount == -5,"Missing personal receipt."): return
    if not await click(choose("Load","Загрузить")) or not await click("read-city-life",true): return
    var loaded := await read_pointer_save()
    if not check(loaded.PersonalCareer.CityVisits == visits and not find_button("city-attend",true) and
        not find_button("city-stay",true) and current_scene.find_child("city-answer",true,false),
        "A loaded visit was lost or could be repeated."): return
    var responses: Array = loaded.History.filter(func(h): return h.Type in ["CityInvitationAccepted","CityInvitationDeclined"])
    if not check(responses.size() == 2 and loaded.PersonalCareer.Activities.size() == 1 and
        responses[0].Type == "CityInvitationAccepted" and responses[1].Type == "CityInvitationDeclined" and
        str(responses[0].RelatedEntityIds[3]) == work_id,
        "Unexpected host replies or personal work."): return
    if not await click(choose("+1 day","+1 день")): return
    if not find_button("city-attend",true) and not await click("read-city-life",true): return
    if not check(find_button("city-attend",true).disabled,"No exhibition was opened."): return
    if not await capture("06-closed.png"): return
    print("GODOT PHASE8 CITY PASS ",choose("EN","RU"), " ",DisplayServer.window_get_size(),
        " sessions=",visits.size()," spent=",fees[0].Amount + fees[1].Amount)
    root.close_requested.emit()

func civil_route(parcels:bool)->void:
    if not await click("read-day",true):return
    var label:="ParcelCounter" if parcels else "LibraryDesk"
    var pick:=find_button("civil-"+label,true)
    var pay:=38 if parcels else 24
    if not check(pick!=null and not pick.disabled and pick.get_meta("first_pay_cents")==pay*100 and
        pick.get_meta("wed")==(5 if parcels else 9) and pick.get_meta("fri")==(5 if parcels else 8),
        "Bad shift offer"):return
    if not await capture_folio("01-terms.png",pick) or not await click("civil-"+label,true):return
    if not check(current_scene.find_child("civil-active",true,false)!=null and
        not find_button("civil-"+label,true),"Could sign the same assignment twice"):return
    if not await click("campaign-advance-week",true) or not await click("read-day",true):return
    var present:=find_button("work-PartTime",true)
    if not check(present!=null and present.get_meta("pay_cents")==pay*100 and
        present.get_meta("health_delta")== (1 if parcels else 3),"Forecast missed current occupation"):return
    if not await capture_folio("02-shift.png",present):return
    if not await click("act-Study",true) or not await click("read-city-life",true):return
    if not await click("city-attend",true):return
    var work:=find_button("city-stay",true)
    if not check(work!=null and work.disabled==parcels,"Class and shift did not lead to different options"):return
    if not await capture_folio("03-table.png",work) or not await click("city-leave" if parcels else "city-stay",true):return
    if not await click("campaign-advance-week",true):return
    var paid:=await read_pointer_save()
    var receipts:Array=paid.Transactions.filter(func(t):return t.Category=="Personal: Weekly pay")
    if not check(paid.CurrentDate=="2026-07-15" and paid.FormatVersion==125 and
        paid.PersonalCareer.Postings.size()==1 and paid.PersonalCareer.Postings[0].Job==int(not parcels)
        and paid.PersonalCareer.Activities.size()==(1 if parcels else 2) and receipts.size()==2
        and receipts[0].Amount==30 and receipts[1].Amount==pay and
        paid.History.filter(func(r):return r.Type=="CivilianPostAccepted").size()==1,"Mispriced pay period"):return
    if not await click("campaign-load-command",true):return
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if current_scene.find_child("campaign-status",true,false).text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(current_scene.find_child("campaign-status",true,false).text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return
    if not await click("read-personal-money",true) or not await capture("04-paid.png"):return
    var readback:=await read_pointer_save()
    if not check(readback.PersonalCareer==paid.PersonalCareer and readback.Transactions==paid.Transactions,
        "Posting or payroll changed in transit"):return
    for week in 3:
        if not await click("campaign-advance-week",true):return
    if not await click("read-day",true):return
    var offer:=find_button("civil-"+label,true)
    var expired:=await read_pointer_save()
    var ledger:Array=expired.Transactions.filter(func(t):return t.Category=="Personal: Weekly pay")
    if not check(offer!=null and expired.CurrentDate=="2026-08-05" and ledger.size()==5 and
        ledger.slice(1).all(func(t):return t.Amount==pay) and find_button("work-PartTime",true).get_meta("pay_cents")==3000,
        "Temporary job failed to end cleanly"):return
    if not await capture_folio("05-expired.png",offer):return
    print("GODOT CIVIL JOB PASS ",choose("EN","RU")," ",root.size," job=",label," weeks=4 rate=",pay," stayed=",int(not parcels)," reload=1")
    root.close_requested.emit()

func run_circle() -> void:
    for week in 2:
        if not check(current_scene.find_child("city-regular",true,false) == null,
            "An unearned regular was offered."): return
        if not await click("city-attend",true) or not await click("city-leave",true): return
        if not await click(choose("+7 days","+7 дней")) or not await click("read-city-life",true): return
    var before := await read_pointer_save()
    var previous: Array = before.PersonalCareer.CityVisits
    if not check(previous.size() == 2 and previous[0].Host != previous[1].Host,"Two distinct hosts expected."): return
    if not await click(choose("Load","Загрузить")) or not await click("read-city-life",true): return
    var faces := current_scene.find_child("city-regular",true,false) as OptionButton
    if not check(faces != null and faces.item_count >= 2,"Missing regulars after reload."): return
    if not check(faces.size.y <= 72,"The host selector has grown past two lines."): return
    if not await capture("07-regulars.png") or not await click("city-last-together",true): return
    var source := current_scene.find_child("career-path-detail",true,false)
    if not check(source != null and source.get_meta("history_id","") == previous[1].Meeting.Value and
        current_scene.find_child("city-others",true,false),"Shared receipt lost a participant."): return
    if not await capture("08-shared.png") or not await click("read-city-life",true): return
    faces = current_scene.find_child("city-regular",true,false) as OptionButton
    var expected_name := faces.get_item_text(1)
    faces.select(1)
    faces.item_selected.emit(1)
    await process_frame
    await process_frame
    if not await capture("09-choice.png") or not await click("city-attend",true): return
    var host := current_scene.find_child("city-speaker",true,false) as Label
    if not check(host != null and host.text == expected_name,"Host selection was lost on arrival."): return
    if not await capture("10-return.png"): return
    var after := await read_pointer_save()
    var final_visits: Array = after.PersonalCareer.CityVisits
    var fees: Array = after.Transactions.filter(func(t): return t.Category=="Personal: City session")
    if not check(final_visits.size() == 3 and fees.size() == 3 and final_visits[2].Host == previous[1].Host and
        final_visits[2].Participants[0] == final_visits[2].Host,"Repeated entry or wrong host in the final visit."): return
    if not await click(choose("Load","Загрузить")) or not await click("read-city-life",true): return
    if not check(not find_button("city-attend",true) and current_scene.find_child("city-speaker",true,false).text == expected_name,
        "An already paid meeting was offered twice after loading."): return
    print("GODOT PHASE8 CITY PASS ",choose("EN","RU"), " ",DisplayServer.window_get_size(),
        " sessions=3 circle=",previous[1].Participants.size()," host=",expected_name)
    root.close_requested.emit()
