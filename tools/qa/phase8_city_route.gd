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
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Aida Karimova"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as Aida Karimova","Начать за: Aida Karimova")): return
    if not await click("read-city-life",true): return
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
