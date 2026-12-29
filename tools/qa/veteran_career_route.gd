extends "career_path_route.gd"

# A real 50-year handover, not a bulk-injected contact list. Use --career-horizon 50 2026 ... handover.
var incumbent: String

func read_veteran() -> Dictionary:
    var bytes := FileAccess.get_file_as_bytes(save_path)
    if bytes.size() > 2 and bytes[0] == 31 and bytes[1] == 139:
        bytes = bytes.decompress_dynamic(128 * 1024 * 1024, FileAccess.COMPRESSION_GZIP)
    return JSON.parse_string(bytes.get_string_from_utf8())

func live_leader() -> bool:
    var row := node("career-current-leader")
    return check(row != null and row.is_visible_in_tree() and row.find_children("*", "Label", true, false).any(
        func(label): return label.text == incumbent) and not text_visible(choose(
            "Elena Sokolova holds office", "должность занимает Elena Sokolova")), "Prior mandate overwrote the current leader")

func run() -> void:
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir := "terrace-veteran-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source)
        and save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path), "Unsafe senior career slot"): return
    var checksum := FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK
        and DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate veteran career"): return
    var initial := read_veteran()
    for entry in initial.Organizations:
        if entry.Id == initial.SelectedOrganizationId:
            for person in initial.Characters:
                if person.Id == entry.LeaderId: incumbent = person.Name
    if not check(not incumbent.is_empty() and incumbent != "Elena Sokolova", "The veteran did not hand over office"): return
    initial = {}
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing menu"): return
    await scene_changed
    await process_frame
    var start := Time.get_ticks_msec()
    if not await click(choose("Continue campaign", "Продолжить кампанию")): return
    var until := Time.get_ticks_msec() + 60000
    while node("read-membership") == null and Time.get_ticks_msec() < until: await process_frame
    if not check(node("read-membership") != null, "Missing personal diary"): return
    print("VETERAN CONTINUE ms=", Time.get_ticks_msec()-start)
    if not await click("read-membership", true): return
    if not live_leader() or not await capture("01-veteran.png") or not await click("career-people-toggle", true): return
    var page := node("career-people-range") as Label
    if not check(page != null and page.visible, "No contact index"): return
    var first := page.text
    if not await click("career-people-next", true): return
    if not check(page.text != first, "Page did not advance"): return
    if not await capture_folio("02-page.png", node("career-people-grid")): return
    var search := node("career-people-search") as LineEdit
    search.text = "Nazarova"
    search.text_changed.emit(search.text)
    await process_frame
    if not check(text_visible("Margarita Nazarova"), "The first generation of trainees cannot be found by surname."): return
    if OS.get_cmdline_user_args().has("--archive-prints"):
        var portraits := node("career-people-grid").find_children("*", "TextureRect", true, false)
        var first_generation := false
        for portrait in portraits:
            var identity: String = portrait.get_meta("portrait_id","")
            if not identity.begins_with("31000000-"): continue
            var year := int(identity.get_slice("-", 3))
            if year > 2066: continue
            if not check(portrait.get_meta("portrait_kind", "") == "photograph"
                and portrait.get_meta("intake_photo_year", 0) == year, "Wrong intake on the archived print"): return
            first_generation = true
        if not check(first_generation, "No dated intake print in the filtered register"): return
        print("GODOT ARCHIVE PRINT PASS · dates match generated contact IDs")
    if not await capture_folio("03-contact.png", node("career-people-grid")): return
    if not await click("read-career-path", true) or not await capture("04-diary.png"): return
    if OS.get_cmdline_user_args().has("--chronology"):
        if not await click("biography-toggle",true):return
        var rows:=node("career-path-events") as ItemList
        var years:=node("biography-year") as OptionButton
        if not check(rows!=null and rows.item_count>0 and years!=null and years.item_count>25,
            "Incomplete longitudinal diary"):return
        rows.grab_focus()
        await step(KEY_HOME)
        if not check(rows.item_count>=50 and rows.is_selected(0) and current_record()==str(rows.get_item_metadata(0)),
            "Home did not select the opening record on the first page"):return
        var opening:=(node("biography-date") as Label).text
        var opening_record:=current_record()
        if not check("2026" in opening and opening.ends_with("25") and (node("biography-holder") as Label).text=="Elena Sokolova",
            "Wrong opening year, age or person: "+opening):return
        if not await capture_folio("04a-first.png",node("career-path")):return
        await step(KEY_END)
        var tail:=rows.item_count-1
        if not check(tail>=0 and rows.is_selected(tail) and current_record()==str(rows.get_item_metadata(tail)) and
            (node("career-path-next") as Button).disabled, "End did not open the final visible record"):return
        var latest:=(node("biography-date") as Label).text
        var named:=OS.get_cmdline_user_args().has("--identity")
        var holder:="Nora Рыбина" if named else "Elena Sokolova"
        if not check(current_record()!=opening_record and (latest.ends_with("74") or latest.ends_with("75")) and
            (node("biography-holder") as Label).text==holder,"Lost the aging holder: "+latest):return
        if named and not check((node("biography-portrait") as Label).text.ends_with("P-266") and
            (node("biography-alias") as Label).text.ends_with("Jetty") and
            (node("biography-birth") as Label).text.ends_with("Recife"),"Lost personal records in retirement"):return
        if not await capture_folio("04b-recent.png",node("career-path")):return
        print("GODOT LONG BIOGRAPHY PASS ",opening," -> ",latest," years including All=",years.item_count," rows on last page=",rows.item_count)
    if not await click("campaign-advance-week", true) or not await click("campaign-save-command", true): return
    if not await reload_career(): return
    if not await click("read-membership", true) or not live_leader() or not await capture("05-reopened.png"): return
    var data := read_veteran()
    if not check(data.CurrentDate == "2076-07-08" and data.PersonalCareer.IsRetired and data.PersonalCareer.IsPersonalMode
        and data.PersonalCareer.Commitments.filter(func(c): return c.Kind == 13).size() > 0
        and FileAccess.get_sha256(source) == checksum, "Reload lost veteran history or touched the original checkpoint"): return
    print("GODOT VETERAN PASS ", choose("EN", "RU"), " 2076 diary, contact pagination, name, next week, restart-safe save")
    root.close_requested.emit()
