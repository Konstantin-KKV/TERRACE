extends "phase8_self_route.gd"

func atlas_point(city: String, offered: bool) -> bool:
    if not await click("world-atlas-city-" + city, true): return false
    for frame in 5: await process_frame
    var place := node("world-atlas-city-title") as Label
    var expected := choose("Moscow", "Москва") if city == "Moscow" else choose("Kazan", "Казань")
    var link := find_button("atlas-city-life", true)
    return check(place != null and expected in place.text and ((link != null and not link.disabled) if offered else link == null),
        "Wrong atlas locality or link offered to the wrong person in " + city)

func search_town(term: String) -> bool:
    var input := node("city-search") as LineEdit
    if not check(input != null and input.is_visible_in_tree() and input.editable, "Missing calendar search"): return false
    input.grab_focus()
    await step(KEY_END)
    for i in input.text.length():
        await step(KEY_BACKSPACE)
    if not check(is_instance_valid(input) and input.text.is_empty() and input.has_focus(),
        "Clearing the query lost input focus or left stale text"): return false
    if not term.is_empty() and not await fill_field("city-search", term): return false
    for frame in 5: await process_frame
    return check(is_instance_valid(input) and input.text == term and input.has_focus(),
        "Filtering the programme replaced the search field or stole focus")

func town_rows() -> Array:
    var list := node("city-calendar") as ItemList
    var rows := []
    if list != null:
        for i in list.item_count: rows.append(list.get_item_text(i))
    return rows

func no_town_cost(base: Dictionary, state: Dictionary) -> bool:
    return check(state.CurrentDate == base.CurrentDate and state.SelectedOrganizationId == base.SelectedOrganizationId
        and state.PersonalCareer.IsPersonalMode and state.PersonalCareer.CharacterId == base.PersonalCareer.CharacterId
        and state.PersonalCareer.get("CityVisits", []) == [] and state.Transactions == base.Transactions,
        "Using the map or search switched group, advanced time, charged a visit or changed the person")

func run() -> void:
    var profile := "terrace-atlas-town-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == profile and not FileAccess.file_exists(save_path),
        "Unsafe city test slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    if not await wait_for("start-new") or not await click("start-new", true): return
    if not await wait_for("nav-world") or not await click("nav-world", true): return
    if not await atlas_point("Moscow", false): return
    if not await click("campaign-career-mode", true): return
    var candidates := node("career-candidate") as OptionButton
    if not check(candidates != null, "Missing career candidates"): return
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with(choose("Aida Karimova","Аида Каримова")):
            candidates.select(i)
            candidates.item_selected.emit(i)
            for frame in 3: await process_frame
            break
    if not await click(choose("Begin as Aida Karimova", "Начать за: Аида Каримова")): return
    if not await click("campaign-career-mode", true): return
    var base := await read_pointer_save()
    if not check(base.CurrentDate == "2026-07-01" and not base.PersonalCareer.IsPersonalMode,
        "Expected organization mode at the start of Aida's career"): return
    if not await click("nav-world", true) or not await atlas_point("Kazan", false): return
    if not await atlas_point("Moscow", true) or not await capture_folio("01-moscow.png", node("atlas-city-life")): return
    if not await click("atlas-city-life", true) or not await wait_for("city-calendar"): return
    var group := node("city-group") as OptionButton
    var full := town_rows()
    if not check(group != null and group.is_visible_in_tree() and not group.text.is_empty() and full.size() == 6,
        "The map did not open the actual two-week city programme"): return
    var owner := group.text
    if not no_town_cost(base, await read_pointer_save()) or not await capture_folio("02-programme.png", node("city-search")): return

    if not await search_town("Orlov"): return
    var print_name := choose("At the print table", "За печатным столом")
    if not check(town_rows().any(func(row): return print_name in row) and text_visible("Orlov"),
        "Host search lost the print table or showed an unrelated host"): return
    if not await capture_folio("03-host.png", node("city-search")): return
    if not await search_town("NoMeetingZzz"): return
    var empty := node("city-no-results") as Label
    if not check(town_rows().is_empty() and empty != null and empty.is_visible_in_tree() and not empty.text.is_empty()
        and find_button("city-attend", true) == null, "Empty query retained the previous booking"): return
    if not await capture_folio("04-empty.png", node("city-search")): return
    if not await search_town("White Borough"): return
    var fixture := find_button("city-next-match", true)
    if not check(fixture != null and not fixture.disabled and "White Borough" in fixture.text
        and find_button("city-attend", true) == null, "Fixture search exposed an unrelated city payment"): return
    if not await capture_folio("05-match.png", node("city-search")): return
    if not await search_town("") or not check(town_rows() == full, "Clearing search lost calendar entries"): return
    if not await click("city-open-only", true): return
    var available := town_rows()
    if not check(available.size() > 0 and available.size() < full.size() and
        available.all(func(row): return row in full and not choose("Exhibition tour", "Экскурсия по выставке") in row)
        and available.any(func(row): return print_name in row) and (node("city-group") as OptionButton).text == owner,
        "Open filter retained a closed exhibition, lost all printing or changed the host group"): return
    if not await capture_folio("06-open.png", node("city-search")): return
    if not await click("city-open-only", true) or not check(town_rows() == full, "Filter did not restore full register"): return
    if not no_town_cost(base, await read_pointer_save()): return
    if not await click("city-attend", true): return
    var attended := await read_pointer_save()
    var visits: Array = attended.PersonalCareer.get("CityVisits", [])
    var fees: Array = attended.Transactions.filter(func(t): return t.Category == "Personal: City session")
    if not check(visits.size() == 1 and visits[0].On == base.CurrentDate and visits[0].Activity == 0
        and fees.size() == 1 and fees[0].Amount == -3 and visits[0].Payment == fees[0].Id
        and attended.Transactions.size() == base.Transactions.size() + 1 and attended.SelectedOrganizationId == base.SelectedOrganizationId
        and attended.History.any(func(h): return h.Type == "CityVisit" and h.Id == visits[0].Receipt.Value and fees[0].Id in h.RelatedEntityIds),
        "Missing or duplicate personal charge for the actual visit"): return
    if not await reload_career() or not await click("read-city-life", true): return
    if not check(find_button("city-attend", true) == null and await read_pointer_save() == attended,
        "Duplicate admission offered or paid visit changed on reload"): return
    if not await click("city-payment", true): return
    var charge := node("career-cash-highlight")
    if not check(charge != null and charge.is_visible_in_tree() and str(charge.get_meta("transaction_id", "")) == fees[0].Id,
        "Loaded visit points at a different receipt"): return
    if not await capture_folio("07-charge.png", charge): return
    print("GODOT ATLAS CITY PASS ", choose("EN", "RU"), " ", root.size, " rows=6 open=", available.size(),
        " paid=3 visit=", visits[0].Receipt.Value)
    root.close_requested.emit()
