extends "matchday_pointer_route.gd"

func named_control(key: String) -> Node:
    return current_scene.find_child(key,true,false)

func key_in(panel: Window, code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.pressed = down
        event.keycode = code
        panel.push_input(event,true)
        await process_frame

func type_query(panel: Window, text: String) -> void:
    for letter in text:
        var event := InputEventKey.new()
        event.pressed = true
        event.keycode = letter.to_upper().unicode_at(0)
        event.unicode = letter.unicode_at(0)
        panel.push_input(event,true)
        await process_frame

func run() -> void:
    var profile := "terrace-circuit-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var inland := OS.get_cmdline_user_args().has("--inland")
    var target := "Alto Cobre" if inland else "Belvarre"
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    change_scene_to_file(menu)
    await scene_changed
    var setup := named_control("start-setup") as FoldableContainer
    setup.folded = false
    var format := named_control("start-format") as OptionButton
    format.select(format.get_item_index(5 if inland else 4))
    format.item_selected.emit(format.selected)
    (named_control("start-seed") as LineEdit).text = "99"
    for tick in 4: await process_frame
    if not await click("start-home-end",true):return
    for tick in 3: await process_frame
    var panel := named_control("start-directory") as Window
    var query := named_control("directory-filter") as LineEdit
    var rows := named_control("directory-list") as ItemList
    var submit := named_control("directory-choose") as Button
    if not check(panel != null and panel.visible and rows.item_count == (12 if inland else 8), "Circuit not open"):return
    if not await capture("01-register.png"):return
    await type_query(panel,"zzzz")
    await process_frame
    if not check(rows.item_count == 0 and submit.disabled,"An invalid city can be selected"):return
    query.select_all()
    await type_query(panel,choose(target,"Альто-Кобре" if inland else "Бельвар"))
    for tick in 4: await process_frame
    if not check(rows.item_count == 1 and not submit.disabled,"Alias does not resolve"):return
    if not await capture("02-choice.png"):return
    submit.grab_focus()
    await key_in(panel,KEY_ENTER)
    for tick in 3: await process_frame
    if not check(not is_instance_valid(panel),"Did not confirm the starting club"):return
    if not await capture("03-launch.png"):return
    if not await click("start-new",true):return
    for tick in 12: await process_frame
    if not await capture("04-headquarters.png"):return
    if not await click(choose("+1 day","+1 день")):return
    var save := await read_pointer_save()
    var origin: Dictionary = save.get("CircuitOrigin",{})
    var cities: Array = save.get("Cities",[]).filter(func(c):return c.Name == target)
    if not check(save.get("FormatVersion")==43 and save.get("CurrentDate")=="2026-07-02" and origin.get("Seed")==99 and origin.get("Inland")==inland and cities.size()==1 and cities[0].Id==origin.City and origin.Group==save.SelectedOrganizationId,"Wrong dated regional start"):return
    change_scene_to_file(menu)
    await scene_changed
    for tick in 4: await process_frame
    if not await click("start-continue",true):return
    for tick in 15: await process_frame
    if not await click(choose("+1 day","+1 день")):return
    var loaded := await read_pointer_save()
    if not check(loaded.get("CurrentDate")=="2026-07-03" and loaded.get("CircuitOrigin")==origin and loaded.SelectedOrganizationId==origin.Group, "Regional reload drift"):return
    if not await capture("05-reloaded.png"):return
    if not await click("nav-world",true):return
    for tick in 6:await process_frame
    var find := named_control("atlas-find") as LineEdit
    if not check(find != null and find.is_visible_in_tree(),"Atlas unavailable"):return
    find.grab_focus()
    await type_query(root,choose("Old Customs","Пуэрто-Каландра"))
    var matches := named_control("atlas-matches") as VBoxContainer
    if not check(matches.get_child_count()==1 and matches.get_child(0) is Button,"Atlas did not resolve the ground or alias"):return
    await key_in(root,KEY_ENTER)
    for tick in 6:await process_frame
    var link := named_control("atlas-registration") as Label
    if not check(link != null and link.is_visible_in_tree() and link.text.contains(choose("Football Union","Футбольный союз")),"Missing association after changing cities"):return
    if not await capture("06-atlas.png"):return
    print("CIRCUIT PASS ", target," ", choose("EN","RU"), " ",root.size, " ",origin.Group)
    quit(0)
