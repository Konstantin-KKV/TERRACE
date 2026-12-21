extends "phase8_alternatives_route.gd"

func public_calendar(index: int) -> bool:
    if not await click("read-city-life", true): return false
    var owners := city_control("group") as OptionButton
    if not check(owners != null and owners.is_visible_in_tree(), "Missing activity groups"): return false
    for i in owners.item_count:
        if owners.get_item_text(i) != "North Stand Collective": continue
        if owners.selected != i:
            owners.select(i)
            owners.item_selected.emit(i)
            for frame in 5: await process_frame
        break
    var filter := city_control("type") as OptionButton
    if not check((city_control("group") as OptionButton).text == "North Stand Collective" and filter != null
        and filter.item_count > index and not filter.get_item_text(index).is_empty(), "Missing activity or group"): return false
    if filter.selected != index:
        filter.select(index)
        filter.item_selected.emit(index)
        for frame in 5: await process_frame
    return check((city_control("type") as OptionButton).selected == index, "Activity selection lost")

func public_board(kind: String, capacity: int, count: int, frame_name: String) -> bool:
    var photo := current_scene.find_child("local-activity", true, false) as Control
    var tab := find_button("city-place-open", true)
    if not check(photo != null and tab != null and photo.is_ancestor_of(tab)
        and photo.get_global_rect().encloses(tab.get_global_rect()), "Missing notice on the actual photograph"): return false
    if not await click("city-place-open", true): return false
    for frame in 5: await process_frame
    var details := city_control("place-condition") as Label
    if not check(details != null and details.is_visible_in_tree() and not details.text.is_empty()
        and details.get_meta("kind", "") == kind and details.get_meta("capacity", -1) == capacity
        and details.get_meta("visits", -1) == count, "Wrong capacity, place or prior visit count for " + kind): return false
    if not await capture_folio(frame_name, photo): return false
    return await click("city-place-open", true)

func run() -> void:
    var isolated := "terrace-public-" + Crypto.new().generate_random_bytes(12).hex_encode()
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
    var who := "Aida Karimova"
    var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(who):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    if not await click(choose("Begin as ","Начать за: ") + who): return
    var args := OS.get_cmdline_user_args()
    var index := 6 if args.has("--square") else 5 if args.has("--shop") else 4
    var kind := str(["SupportersPub", "ClubShop", "Square"][index - 4])
    var day := int([6, 7, 3][index - 4])
    var cost := int([2, 3, 1][index - 4])
    var capacity := int([10, 8, 16][index - 4])
    var date := "2026-07-%02d" % day
    var base := await read_pointer_save()
    if not check(base.CurrentDate == "2026-07-01", "Expected opening Wednesday") or not no_city_charge(base): return
    if not await public_calendar(index): return
    var list := city_control("calendar") as ItemList
    var location := city_control("visit-place") as Label
    var attend := find_button("city-attend", true)
    if not check(list != null and (list.item_count == 2 or (index == 6 and list.item_count == 1))
        and list.get_item_text(0).begins_with("%02d.07" % day)
        and location != null and not location.text.is_empty() and attend != null and attend.disabled,
        "Expected an upcoming local date, never prepaid admission"): return
    if list.item_count == 2 and not check(list.get_item_text(1).begins_with("%02d.07" % (day+7)),
        "Second week lost the correct activity date"): return
    var place := location.text
    var note := list.get_item_tooltip(0)
    var hosts: Array = base.Characters.filter(func(c): return not c.Name.is_empty() and c.Name in note)
    if not check(hosts.size() == 1 and text_visible(hosts[0].Name), "No named host on the selected date"): return
    var host: Dictionary = hosts[0]
    if not await public_board(kind, capacity, 0, "01-board.png"): return
    if not check(await read_pointer_save() == base, "Reading the notice booked a visit or changed the campaign"): return
    for i in day - 1:
        if not await click("campaign-advance-day", true): return
    if not await public_calendar(index): return
    var ready := await read_pointer_save()
    attend = find_button("city-attend", true)
    if not no_city_charge(ready) or not check(ready.CurrentDate == date and attend != null and not attend.disabled
        and (city_control("visit-place") as Label).text == place and text_visible(host.Name),
        "The host or place changed, or admission opened on the wrong day"): return
    if not await capture_folio("02-today.png", city_control("visit-place")) or not await click("city-attend", true): return
    var speaker := city_control("speaker") as Label
    if not check(speaker != null and speaker.text == host.Name and find_button("city-attend", true) == null,
        "Wrong person at the venue or duplicate admission"): return
    if not await capture_folio("03-invitation.png", speaker): return
    var paid := await read_pointer_save()
    var visits: Array = paid.PersonalCareer.get("CityVisits", [])
    var fees: Array = paid.Transactions.filter(func(t): return t.Category == "Personal: City session")
    if not check(paid.FormatVersion == 183 and visits.size() == 1 and fees.size() == 1
        and paid.Transactions.size() == ready.Transactions.size() + 1, "Expected one v183 payment and visit"): return
    var visit: Dictionary = visits[0]
    if not check(visit.On == date and visit.Activity == index - 1 and visit.City == "Moscow"
        and paid.Organizations.any(func(o): return o.Id == visit.Group.Value and o.Name == "North Stand Collective")
        and visit.Host.Value == host.Id and visit.Capacity == capacity and visit.get("Tenancy") == null
        and visit.get("Venue") != null and visit.Venue != "00000000-0000-0000-0000-000000000000"
        and fees[0].Date == date and fees[0].Amount == -cost and fees[0].Id == visit.Payment
        and paid.History.any(func(h): return h.Type == "CityVisit" and h.Id == visit.Receipt.Value and visit.Venue in h.RelatedEntityIds and visit.Payment in h.RelatedEntityIds),
        "The venue, personal debit and visit receipt do not reconcile"): return
    var stay := index == 4
    if not await click("city-stay" if stay else "city-leave", true): return
    var final := await read_pointer_save()
    var reply := "CityInvitationAccepted" if stay else "CityInvitationDeclined"
    if not check(final.History.filter(func(h): return h.Type == reply and visit.Receipt.Value in h.RelatedEntityIds).size() == 1
        and final.Transactions.filter(func(t): return t.Category == "Personal: City session") == fees,
        "Missing answer or duplicate fee"): return
    if not await click("campaign-load-command", true) or not await public_calendar(index): return
    if not check(city_control("answer") != null and find_button("city-attend", true) == null
        and find_button("city-stay", true) == null and (city_control("visit-place") as Label).text == place,
        "Reopening duplicated admission or lost the host's answer"): return
    if not await public_board(kind, capacity, 1, "04-reloaded.png"): return
    if not check(await read_pointer_save() == final, "Reload changed the paid visit, fee or date"): return
    print("GODOT PUBLIC PLACE PASS ", choose("EN","RU"), " ", root.size, " kind=", kind, " date=", date,
        " fee=", cost, " host=", host.Name, " venue=", visit.Venue)
    root.close_requested.emit()
