extends "assembly_table_route.gd"

# Reuse the council's isolated 200-member fixture. Only the player's available
# counterparts and known ties belong in this personal register.
func settled(name: String) -> void:
    var curl := named("paper-curl")
    for frame in 120:
        if not is_instance_valid(curl) or not curl.visible: break
        await process_frame
    if not check(not is_instance_valid(curl) or not curl.visible, "Sheet turn did not end"): return
    await shot(name)

func contacts() -> void:
    if not await select_railway() or not await press_text("Save", "Сохранить"): return
    var path := "user://campaign-save.json"
    var fixture := roster_fixture(FileAccess.get_file_as_string(path), 200)
    if fixture.is_empty(): return
    var file := FileAccess.open(path, FileAccess.WRITE)
    file.store_string(fixture)
    file.close()
    if not await activate("campaign-load-command"): return
    var status := named("campaign-status") as Label
    var deadline := Time.get_ticks_msec() + 20000
    var loaded := "Кампания загружена." if ru else "Campaign loaded."
    while status.text != loaded and Time.get_ticks_msec() < deadline: await process_frame
    if not check(status.text == loaded, "Failed to read isolated register"): return
    if not await select_railway() or not await activate("campaign-career-mode"): return
    var choices := named("career-candidate") as OptionButton
    for i in choices.item_count:
        if choices.get_item_text(i).begins_with("Elena Sokolova"):
            choices.select(i)
            choices.item_selected.emit(i)
            break
    await process_frame
    if not await press_text("Begin as Elena Sokolova", "Начать за: Elena Sokolova"): return
    if not await activate("read-membership") or not await activate("career-people-toggle"): return
    var roster := named("career-people-grid")
    var count := named("career-people-range")
    var search := named("career-people-search") as LineEdit
    if not check(search.has_focus() and count.get_meta("matches") == 199,
        "Expected 199 other available contacts and focused search"): return
    if not check(roster.get_child_count() == 12, "Expected six identity/action pairs"): return
    var first := roster.get_child(0).name
    if not await activate("career-people-next"): return
    if not check(roster.get_child_count() == 12 and first != roster.get_child(0).name, "Paging did not move six rows"): return
    if not await activate("career-people-previous"): return
    if not check(first == roster.get_child(0).name, "Register order changed"): return
    await settled("contacts-first")
    search.grab_focus()
    for digit in [KEY_2, KEY_0, KEY_0]:
        for down in [true, false]:
            var event := InputEventKey.new()
            event.keycode = digit
            event.unicode = digit
            event.pressed = down
            root.push_input(event)
            await process_frame
    var subject := participant_id(200)
    if not check(search.text == "200" and count.get_meta("matches") == 1 and roster.get_child_count() == 2,
        "Typing 200 did not narrow the people list"): return
    await settled("contacts-found")
    if not await activate("person-MeetSupporter-" + subject): return
    if not await activate("campaign-save-command") or not await activate("campaign-load-command"): return
    if not await activate("read-career-path") or not await activate("career-path-Groups"): return
    var detail := named("career-path-detail")
    var source := str(detail.get_meta("history_id", ""))
    var labels := detail.find_children("*", "Label", true, false)
    if not check(not source.is_empty() and labels.any(func(label): return label.text == participant_name(200)),
        "Acquaintance did not persist in this person's story"): return
    await settled("contact-story")
    if not await activate("career-source-membership"): return
    if not check(root.gui_get_focus_owner() == named("career-contact-" + subject), "Link missed the actual contact"): return
    if not check(named("career-people-grid").get_child_count() <= 12, "Opening a person expanded all contacts"): return
    await settled("contact-return")
    if not await activate("career-source-return"): return
    if not check(str(named("career-path-detail").get_meta("history_id", "")) == source, "Lost contact history on return"): return
    print("GODOT CAREER CONTACTS PASS ", "RU" if ru else "EN", " 200 members, six rows, lookup, meet, reload and return")

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var dir := "terrace-career-contacts-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(path.get_base_dir().get_file() == dir and not FileAccess.file_exists(path), "Unsafe contact QA slot"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    await set_scale()
    await contacts()
    quit(1 if failed else 0)
