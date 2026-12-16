extends "phase8_circuit_route.gd"

# Generate a linked seed-99 year-five slot with Terrace.CityStudy --linked and use its copy only.
func run() -> void:
    var source := OS.get_environment("TERRACE_COHORT_FIXTURE")
    var dir := "terrace-cohort-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Isolated slot required"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate checkpoint"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    await process_frame
    if not await click("start-continue",true):return
    for tick in 1600:
        if named_control("read-day") != null and named_control("campaign-loading") == null:break
        await process_frame
    if not await click(choose("+1 day","+1 день")):return
    if not await click("nav-world",true):return
    for tick in 8:await process_frame
    var find := named_control("atlas-find") as LineEdit
    for city in [choose("Dresden","Дрезден"),choose("Nis","Ниш")]:
        find.grab_focus()
        find.edit()
        find.select_all()
        await type_query(root,city)
        if not check(find.text == city,"Repeated search input was lost "+find.text):return
        await key_in(root,KEY_ENTER)
        for tick in 8:await process_frame
        var paper := named_control("atlas-registration") as Label
        var first: bool = city == choose("Dresden","Дрезден")
        var person := "Dorothea Roth" if first else "Anja Jovanović"
        if not await capture("01-dresden.png" if first else "02-nis.png"):return
        if not check(paper != null and paper.is_visible_in_tree() and paper.text.contains(person)
            and paper.text.contains(choose("New on the stand","Новый болельщик")), "Arrival lost for "+person+" / "+paper.text):return
    if not check(checksum == FileAccess.get_sha256(source), "Source changed"):return
    print("GODOT COHORT PASS ", choose("EN","RU"), " ", root.size)
    root.close_requested.emit()
