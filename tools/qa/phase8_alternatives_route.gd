extends "phase8_city_route.gd"

func city_control(key: String) -> Control:
    return current_scene.find_child("city-" + key, true, false) as Control

func no_city_charge(state: Dictionary) -> bool:
    return check(state.PersonalCareer.get("CityVisits", []) == [] and
        not state.Transactions.any(func(t): return t.Category == "Personal: City session"),
        "Viewing a date or waiting created a visit or a charge")

func room_board(kind: String,seats: int,visits: int,shot: String)->bool:
    var control := find_button("city-place-open",true)
    var photo := current_scene.find_child("local-activity",true,false) as Control
    if not check(photo != null and control != null and photo.is_ancestor_of(control)
        and photo.get_global_rect().encloses(control.get_global_rect()),"Notice is outside its photograph"):return false
    if not await click("city-place-open",true):return false
    for frame in 5: await process_frame
    var description := city_control("place-condition") as Label
    if not check(description != null and description.is_visible_in_tree() and description.get_meta("kind","")==kind
        and description.get_meta("capacity",0)==seats and description.get_meta("visits",-1)==visits
        and city_control("place-press")!=null, "Wrong place conditions for "+kind+" "+str(description)):return false
    return await capture_folio(shot,photo)

func run() -> void:
    var isolated := "terrace-alternatives-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path),"Private profile missing."): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Start scene unavailable."): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")): return
    if not await click("nav-overview", true) or not await click("hq-rent-room", true): return
    if not await click("hq-fit-out-room", true): return
    if not await click(choose("Personal career","Личная карьера")): return
    var filtered := OS.get_cmdline_user_args().has("--filtered")
    # Elena normally runs the station workshop. As the visitor, she cannot
    # host herself. Aida can visit her today instead of waiting for repairs.
    var who := "Elena Sokolova" if filtered else "Aida Karimova"
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(who):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as ","Начать за: ") + who): return
    if not await click("read-city-life", true): return
    var group_picker := city_control("group") as OptionButton
    for i in group_picker.item_count:
        if group_picker.get_item_text(i)=="North Stand Collective" and group_picker.selected!=i:
            group_picker.select(i)
            group_picker.item_selected.emit(i)
            for frame in 5: await process_frame
            break
    if filtered:
        var filter := city_control("type") as OptionButton
        if not check(filter != null and filter.item_count >= 2, "Missing activity filter"): return
        filter.select(1)
        filter.item_selected.emit(1)
        for i in 5: await process_frame
    var before := await read_pointer_save()
    if not check(before.CurrentDate == "2026-07-01" and before.HeadquartersImprovements[0].ReadyOn == "2026-07-08",
        "Expected the actual week of room repairs") or not no_city_charge(before): return
    var lease: Dictionary = before.HeadquartersDecisions[0]
    var reason := city_control("reason") as Label
    var disabled := find_button("city-attend", true)
    var option := find_button("city-alternative-0", true)
    if not check(reason != null and choose("refitted", "переоборудование") in reason.text
        and disabled != null and disabled.disabled and option != null and not option.disabled,
        "Expected the closed print table and an alternative after the refit"): return
    var day := str(option.get_meta("day", ""))
    var host := str(option.get_meta("host", ""))
    var place := str(option.get_meta("place", ""))
    var free := int(option.get_meta("seats", -1))
    if not check(day == ("2026-07-08" if filtered else "2026-07-01") and not host.is_empty() and not place.is_empty() and free > 0,
        "The first open print date omitted the host, venue or available seats"): return
    var inspect := OS.get_cmdline_user_args().has("--board")
    if not await capture_folio("01-refit.png", reason):return
    if inspect:
        if not await room_board("Renovating",30,0,"01-closed.png"):return
        var route := find_button("city-place-date-20260708",true)
        if not check(route != null and not route.disabled,"Missing actual post-renovation date"):return
        if filtered:
            if not await click("city-place-date-20260708",true):return
        else:
            if not await click("city-place-open",true) or not await click("city-alternative-0",true):return
    elif not await click("city-alternative-0",true):return
    for i in 5: await process_frame
    var agenda := city_control("calendar") as ItemList
    var kind := city_control("type") as OptionButton
    var preview := city_control("visit-place") as Label
    var later := find_button("city-attend", true)
    reason = city_control("reason") as Label
    if not check(agenda != null and agenda.get_selected_items().size() == 1 and kind.selected == int(filtered),
        "The jump cleared the activity filter or failed to select the new date"): return
    var row := agenda.get_item_text(agenda.get_selected_items()[0])
    if not check(choose("At the print table", "За печатным столом") in row
        and preview != null and preview.text == place and text_visible(host) and later != null and later.disabled==filtered,
        "Wrong occasion or premature attendance after choosing the alternative"):return
    if not check(await read_pointer_save() == before, "Reviewing an alternative changed the campaign"): return
    if filtered:
        if not check("08.07" in row and reason != null and choose("Come back on the day","Приходите в день встречи") in reason.text,
            "The print room should open next Wednesday"):return
        if not await capture_folio("02-next-week.png", preview): return
        if not await click("campaign-advance-week", true) or not await click("read-city-life", true): return
    else:
        if not check(choose("TODAY","СЕГОДНЯ") in row and host=="Elena Sokolova" and
            (city_control("group") as OptionButton).text=="Railway Terrace Group","No same-day station visit"):return
        if not await capture_folio("02-station.png", preview):return
    var ready := await read_pointer_save()
    var attend := find_button("city-attend", true)
    if not no_city_charge(ready) or not check(ready.CurrentDate == day and attend != null and not attend.disabled
        and (city_control("visit-place") as Label).text == place and text_visible(host),
        "The real first day after the fit-out did not match the preview"): return
    if inspect:
        if not await room_board("Fitted" if filtered else "Informal",42 if filtered else 12,0,"03-available.png"):return
        if not await click("city-place-open",true) or not check(await read_pointer_save()==ready,"Reading the board charged a fee"):return
    if not await capture_folio("03-open.png", city_control("visit-place")) or not await click("city-attend", true): return
    var paid := await read_pointer_save()
    var visits: Array = paid.PersonalCareer.get("CityVisits", [])
    var charges: Array = paid.Transactions.filter(func(t): return t.Category == "Personal: City session")
    if not check(visits.size() == 1 and charges.size() == 1 and paid.Transactions.size() == ready.Transactions.size() + 1,
        "Expected a single charge on explicit attendance"): return
    var visit: Dictionary = visits[0]
    var actual: Array = paid.Characters.filter(func(c): return c.Id == visit.Host.Value)
    var room:bool = (visit.Group==lease.OrganizationId and visit.Tenancy==lease.Id and visit.Capacity==42) if filtered else (
        visit.Group!=lease.OrganizationId and visit.get("Tenancy")==null)
    if not check(visit.On == day and visit.Activity == 0 and room and visit.Capacity - visit.Participants.size() == free
        and actual.size() == 1 and actual[0].Name == host and charges[0].Date == day
        and charges[0].Id == visit.Payment and charges[0].Amount == -3 and
        paid.History.any(func(h): return h.Id == visit.Receipt.Value and h.Type == "CityVisit" and visit.Payment in h.RelatedEntityIds),
        "Mismatch between the reviewed host, leased room and the charged visit"): return
    if not await click("campaign-load-command", true) or not await click("read-city-life", true): return
    if not check(find_button("city-attend", true) == null and (city_control("speaker") as Label).text == host
        and await read_pointer_save() == paid, "Reload offered a duplicate visit or changed the receipt"): return
    if not await capture_folio("04-visit.png", city_control("speaker")): return
    if inspect:
        if not await room_board("Fitted" if filtered else "Informal",42 if filtered else 12,1,"05-history.png"):return
        var next_key := "city-place-date-20260715" if filtered else "city-place-date-20260708"
        if not await click(next_key,true) or not await room_board("Fitted" if filtered else "Informal",
            42 if filtered else 12,1,"06-next.png"):return
        var record := find_button("city-place-memory",true)
        if not check(record != null and record.get_meta("receipt","")==str(visit.Receipt.Value).replace("-",""),
            "Previous visit changed when selecting next date"):return
        if not await click("city-place-memory",true):return
        var trace := current_scene.find_child("career-path-detail",true,false) as Control
        if not check(trace != null and trace.is_visible_in_tree() and trace.get_meta("history_id","")==visit.Meeting.Value
            and await read_pointer_save()==paid,"Different historical meeting or changed receipts"):return
        if not await capture_folio("07-trace.png",trace):return
    print("GODOT CITY ALTERNATIVE PASS ", choose("EN","RU"), " ", root.size, " filtered=", filtered,
        " day=", day, " host=", host, " charge=", charges[0].Amount, " visit=",visit.Receipt.Value)
    root.close_requested.emit()
