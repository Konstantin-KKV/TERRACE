extends SceneTree

var scene: Node
var snapshot_path: String
var destination: String
var russian := false

func local(en: String, ru: String) -> String:
    return ru if russian else en

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func action(label: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and action_text == label:
            if button.disabled:
                fail("Disabled: " + label)
                return false
            button.pressed.emit()
            return true
    fail("Missing: " + label)
    return false

func save_state() -> Dictionary:
    if not action(local("Save", "Сохранить")):
        return {}
    var saved := FileAccess.get_file_as_string(snapshot_path)
    var state: Variant = JSON.parse_string(saved)
    return state if state is Dictionary else {}

func visible_label(fragment: String) -> bool:
    for label in scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.contains(fragment):
            return true
    return false

func verify_archive_years() -> bool:
    if not action(local("Ledger & archive", "Касса и архив")):
        return false
    for dropdown in scene.find_children("*", "OptionButton", true, false):
        if not dropdown.is_visible_in_tree() or dropdown.item_count != 3 or dropdown.get_item_text(0) != local("All years", "Все годы"):
            continue
        if dropdown.get_item_text(1) != "2027" or dropdown.get_item_text(2) != "2026":
            return false
        dropdown.select(2)
        dropdown.item_selected.emit(2)
        for field in scene.find_children("*", "LineEdit", true, false):
            if field.is_visible_in_tree() and field.name == "archive-search":
                field.text = "Pilot League 2026 completed"
                field.text_changed.emit(field.text)
                return visible_label(local("Showing 1 of ", "Найдено: 1 из ")) and visible_label("2026-09-18")
        return false
    return false

func run() -> void:
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var isolated := "terrace-codex-season-continuation-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if snapshot_path.get_base_dir().get_file() != isolated or FileAccess.file_exists(snapshot_path):
        fail("Save destination failed isolation check.")
        return
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    for round_index in range(6):
        if not action(local("To next fixture", "К матчу")):
            return
    var first := save_state()
    if first.get("Seasons", []).size() != 2 or first.get("Fixtures", []).size() != 24:
        fail("The home calendar did not expose a following season.")
        return
    if not action(local("World & calendar", "Мир и календарь")) or not action(local("League table", "Таблица лиги")): return
    if not visible_label(local("FINAL RESULT", "ИТОГ СЕЗОНА")) or not visible_label("Pilot League 2027"):
        fail("The league table must show the finished season and the next season's opening together.")
        return
    destination = OS.get_environment("TERRACE_CAPTURE_DIR")
    if not await capture("season-continuation"):
        return
    if not seed_handover_boundary():
        return
    if not action(local("Load", "Загрузить")) or not action(local("+1 day", "+1 день")):
        return
    var reloaded := save_state()
    if first["Seasons"] != reloaded["Seasons"]:
        fail("Reload/advance changed the season registration.")
        return
    for round_index in range(6):
        if not action(local("To next fixture", "К матчу")):
            return
    var second := save_state()
    if second.get("Seasons", []).size() != 3 or second.get("Fixtures", []).size() != 36:
        fail("Season three is not scheduled after playing season two.")
        return
    if second["Seasons"][0] != first["Seasons"][0]:
        fail("The first season changed.")
        return
    if not verify_new_supporters(first, second):
        return
    if not await capture("career-intake"):
        return
    if not action(local("Organization mode", "Режим группы")):
        return
    if not await verify_npc_admission(second):
        return
    if not await capture("npc-admission"):
        return
    if not verify_npc_handover(second):
        return
    if not await capture("npc-succession"):
        return
    if not select_organization("North Stand Collective"):
        return
    var champions := 0
    for event in second["History"]:
        if event["Type"] == "SeasonCompleted":
            champions += 1
    if champions != 2:
        fail("Expected exactly two separate completed seasons in history.")
        return
    if not await compare_books(first, second): return
    if not verify_archive_years():
        fail("The archive year index did not restore the 2026 record.")
        return
    if not verify_archive_standings(first, second):
        return
    if not verify_veteran_career() or not await capture("npc-veteran-career"):
        return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT CONTINUATION PASS: 2 completed seasons, 36 distinct fixtures, supporter intake, NPC admission and leadership handover.")
    quit()

func compare_books(first: Dictionary, second: Dictionary) -> bool:
    if not action(local("Ledger & archive", "Касса и архив")) or not action(local("Season book", "Книга сезонов")): return false
    await process_frame
    var seasons := scene.find_child("comparison-seasons", true, false) as ItemList
    if seasons == null or not seasons.is_visible_in_tree() or seasons.item_count != 3:
        fail("Missing three-season comparison")
        return false
    var months := scene.find_child("cash-months", true, false) as ItemList
    if months == null or months.item_count < 2:
        fail("Missing cash history across months")
        return false
    for i in [1, 2]:
        seasons.select(i)
        seasons.item_selected.emit(i)
        var title := scene.find_child("comparison-current", true, false) as Label
        var season: Dictionary = first.Seasons[0] if i == 2 else second.Seasons[1]
        if str(seasons.get_item_metadata(i)) != str(season.Id) or title == null or not title.text.contains(str(season.Name)):
            fail("Season drill-down lost its record")
            return false
        months.select(i-1)
        months.item_selected.emit(i-1)
        await process_frame
        if not await capture("seasons-" + str(i)): return false
    if not action(local("Archive", "Архив")) or not action(local("Season book", "Книга сезонов")): return false
    seasons = scene.find_child("comparison-seasons", true, false) as ItemList
    months = scene.find_child("cash-months", true, false) as ItemList
    if not seasons.is_selected(2) or not months.is_selected(1):
        fail("Returning to the book lost the season or month")
        return false
    return true

func verify_archive_standings(first: Dictionary, second: Dictionary) -> bool:
    if not action(local("World & calendar", "Мир и календарь")) or not action(local("League table", "Таблица лиги")):
        return false
    var picker := scene.find_child("table-season", true, false) as OptionButton
    var report := scene.find_child("table-season-report", true, false) as Label
    if picker == null or report == null or not report.is_visible_in_tree() or not picker.is_visible_in_tree() or picker.item_count != 4:
        fail("The table did not offer the latest season and all three dated seasons.")
        return false
    if not report.text.contains(second["Seasons"][1]["CompletedOn"]):
        fail("The latest standings did not retain the recently completed season.")
        return false
    for row in picker.item_count:
        if str(picker.get_item_metadata(row)) != first["Seasons"][0]["Id"]:
            continue
        picker.select(row)
        picker.item_selected.emit(row)
        if report.text.contains(first["Seasons"][0]["CompletedOn"]) and report.text.contains(local("FINAL RESULT", "ИТОГ СЕЗОНА")):
            return true
    fail("The earlier completed table did not restore its own final result.")
    return false

func capture(name: String) -> bool:
    if destination.is_empty() or DisplayServer.get_name() == "headless":
        return true
    if not destination.is_absolute_path() or not DirAccess.dir_exists_absolute(destination):
        fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
        return false
    await process_frame
    if OS.get_cmdline_user_args().has("--qa-draw"):
        RenderingServer.force_draw(false)
    else:
        await RenderingServer.frame_post_draw
    if root.get_texture().get_image().save_png(destination.path_join(name + ".png")) != OK:
        fail("Could not save " + name)
        return false
    return true

func verify_new_supporters(first: Dictionary, second: Dictionary) -> bool:
    var originals := {}
    for character in first["Characters"]:
        originals[character["Id"]] = true
    var names: Array[String] = []
    for character in second["Characters"]:
        if not originals.has(character["Id"]):
            names.append(character["Name"])
    if names.size() != 4 or not action(local("Personal career", "Личная карьера")):
        fail("The second season must introduce four supporters without changing the first year's roster.")
        return false
    for field in scene.find_children("*", "OptionButton", true, false):
        if field.is_visible_in_tree() and field.name == "career-candidate":
            var found := 0
            for index in field.item_count:
                for name in names:
                    if field.get_item_text(index).begins_with(name + " ·"):
                        found += 1
            if found == 4:
                return verify_career_filter()
    fail("The new supporters were missing from the personal career chooser.")
    return false

func verify_career_filter() -> bool:
    var filter := scene.find_child("career-club", true, false) as OptionButton
    if filter != null:
        for index in filter.item_count:
            if filter.get_item_text(index) == "Volga Rovers":
                filter.select(index)
                filter.item_selected.emit(index)
                var shortlist := scene.find_child("career-candidate", true, false) as OptionButton
                if shortlist != null and shortlist.item_count == 1 and shortlist.get_item_text(0).ends_with(" · Volga Rovers"):
                    return true
                break
    fail("The club shortlist should isolate the new Volga Rovers supporter.")
    return false

func select_organization(name: String) -> bool:
    for dropdown in scene.find_children("*", "OptionButton", true, false):
        if not dropdown.is_visible_in_tree() or dropdown.item_count != 2:
            continue
        if dropdown.get_item_text(0) != "North Stand Collective" or dropdown.get_item_text(1) != "Railway Terrace Group":
            continue
        var index := 0 if name == "North Stand Collective" else 1
        dropdown.select(index)
        dropdown.item_selected.emit(index)
        return true
    fail("Could not switch organization.")
    return false

func verify_npc_admission(state: Dictionary) -> bool:
    var bids: Array = state.get("MembershipCandidacies", [])
    for bid in bids:
        if bid["Status"] != 1 or bid["OrganizationId"] == state["SelectedOrganizationId"]:
            continue
        for character in state["Characters"]:
            if character["Id"] == bid["CharacterId"]:
                if not select_organization("Railway Terrace Group") or not action(local("Assembly", "Собрание")):
                    return false
                var register := scene.find_child("assembly-administration", true, false) as FoldableContainer
                if register == null or not register.is_visible_in_tree():
                    fail("Missing assembly membership register.")
                    return false
                register.folded = false
                await process_frame
                var roster := register.find_child("assembly-member-list", true, false) as ItemList
                if roster == null or not roster.is_visible_in_tree():
                    fail("Opening membership did not reveal the roster.")
                    return false
                for index in roster.item_count:
                    if roster.get_item_text(index) == character["Name"] + local(" - Regular member", " - Участник"):
                        return true
    fail("The NPC admission was not recorded as ordinary membership in the assembly.")
    return false

func seed_handover_boundary() -> bool:
    # Move the existing leader's 65th birthday to the second season's opening in this isolated QA save.
    var original := FileAccess.get_file_as_string(snapshot_path)
    var earlier_birth_date := RegEx.create_from_string('"BirthDate"\\s*:\\s*"(1995-02-20)"')
    var matches := earlier_birth_date.search_all(original)
    if matches.size() != 1:
        fail("The isolated handover fixture failed its birth date check.")
        return false
    var file := FileAccess.open(snapshot_path, FileAccess.WRITE)
    if file == null:
        fail("Could not stage the isolated handover snapshot.")
        return false
    var date_match := matches[0]
    file.store_string(original.substr(0, date_match.get_start(1)) + "1962-07-10" + original.substr(date_match.get_end(1)))
    file.close()
    return true

func verify_npc_handover(state: Dictionary) -> bool:
    var historical_handover := false
    for event in state["History"]:
        if event["Type"] == "NpcLeaderSteppedBack" and event["Date"] == "2027-07-10":
            historical_handover = true
    if not historical_handover or not visible_label(local("Led by Elena Sokolova", "Руководитель — Elena Sokolova")):
        fail("The assembly did not show the successor elected after the recorded handover.")
        return false
    for list in scene.find_children("*", "ItemList", true, false):
        if not list.is_visible_in_tree():
            continue
        for index in list.item_count:
            if list.get_item_text(index) == local("Pavel Morozov - Veteran", "Pavel Morozov - Ветеран"):
                list.select(index)
                list.item_selected.emit(index)
                if visible_label(local("Stepped back from office on 2027-07-10", "Передал должность 2027-07-10")):
                    return true
    fail("The predecessor and the date he stepped back were missing from the assembly profile.")
    return false

func verify_veteran_career() -> bool:
    if not action(local("Personal career", "Личная карьера")):
        return false
    var club := scene.find_child("career-club", true, false) as OptionButton
    if club != null:
        for index in club.item_count:
            if club.get_item_text(index) == "Red Stars":
                club.select(index)
                club.item_selected.emit(index)
                break
    var supporters := scene.find_child("career-candidate", true, false) as OptionButton
    if supporters == null:
        fail("The veteran career chooser was missing.")
        return false
    for index in supporters.item_count:
        if supporters.get_item_text(index) == "Pavel Morozov · Red Stars":
            supporters.select(index)
            supporters.item_selected.emit(index)
            if not action(local("Begin as Pavel Morozov", "Начать за: Pavel Morozov")):
                return false
            if not visible_label(local("stepped back 10 July 2027", "дата перехода 10 июля 2027")):
                fail("Personal career did not recognize the veteran's past handover.")
                return false
            if not action(local("Mentor", "Помочь освоиться")):
                return false
            for record in save_state().get("History", []):
                if record["Type"] == "CareerCommitment" and record["Description"].contains("mentored Dmitri Fedorov"):
                    return true
            fail("The saved career did not record the veteran's mentorship.")
            return false
    fail("Could not begin a career as the veteran.")
    return false
