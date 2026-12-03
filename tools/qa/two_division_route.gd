extends SceneTree

var russian: bool
var snapshot_path: String

func _initialize() -> void:
    run.call_deferred()

func check(condition: bool, message: String) -> bool:
    if not condition:
        printerr(message)
        quit(1)
    return condition

func press(english: String, translated: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text == (translated if russian else english):
            button.pressed.emit()
            return true
    return check(false, "Campaign action unavailable: " + english)

func state() -> Dictionary:
    var saved: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    return saved if saved is Dictionary else {}

func run() -> void:
    var isolated := "terrace-codex-two-divisions-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(snapshot_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(snapshot_path),
        "The two-division route could not isolate its save."):
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    if not check(change_scene_to_file(menu) == OK, "Startup scene is unavailable."):
        return
    await scene_changed
    var setup := current_scene.find_child("start-format", true, false) as OptionButton
    if not check(setup != null and setup.item_count == 2 and setup.get_item_text(1) == ("Два дивизиона" if russian else "Two divisions"),
        "The two-division campaign option was missing."):
        return
    setup.select(1)
    if not press("New campaign", "Новая кампания"):
        return
    await scene_changed
    for round_index in range(6):
        if not press("To next fixture", "К матчу"):
            return
    if not press("Save", "Сохранить") or not press("Load", "Загрузить") or not press("World & calendar", "Мир и календарь"):
        return
    var report := current_scene.find_child("table-season-report", true, false) as Label
    var division := current_scene.find_child("table-competition", true, false) as OptionButton
    if not check(report != null and division != null and division.item_count == 2
        and report.text.contains("Red Stars"), "The player did not see the movement between the two divisions."):
        return

    var snapshot := state()
    var seasons: Array = snapshot.get("Seasons", [])
    var history: Array = snapshot.get("History", [])
    var decisions := history.filter(func(entry: Dictionary) -> bool: return entry["Type"] == "DivisionPlacesDecided")
    if not check(snapshot.get("FormatVersion") == 16 and seasons.size() == 4 and snapshot.get("Fixtures", []).size() == 48
        and decisions.size() == 1, "The save did not contain two founding seasons, two new seasons and one transition."):
        return
    var upper: Array = seasons.filter(func(entry: Dictionary) -> bool: return entry["CompetitionId"] == "50000000-0000-0000-0000-000000000001" and entry["Name"] == "2027")
    var lower: Array = seasons.filter(func(entry: Dictionary) -> bool: return entry["CompetitionId"] == "50000000-0000-0000-0000-000000000002" and entry["Name"] == "2027")
    var own_club := "10000000-0000-0000-0000-000000000001"
    if not check(upper.size() == 1 and lower.size() == 1 and not upper[0]["ParticipantClubIds"].has(own_club)
        and lower[0]["ParticipantClubIds"].has(own_club), "The player's club was not relegated into the next lower season."):
        return
    for row in division.item_count:
        if str(division.get_item_metadata(row)) == upper[0]["CompetitionId"]:
            division.select(row)
            division.item_selected.emit(row)
            break
    if not check(report.text.contains(("Покидает дивизион · " if russian else "Leaving the division · ") + "Red Stars"),
        "The original division's table lost its dated transition."):
        return
    var captures := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not captures.is_empty() and DisplayServer.get_name() != "headless":
        var tabs := report.get_parent().get_parent() as TabContainer
        var viewport := report.get_parent().get_parent().get_parent()
        if tabs != null:
            var scroll := viewport.get_parent().get_parent().get_parent()
            if scroll is ScrollContainer:
                await process_frame
                scroll.ensure_control_visible(tabs)
        await process_frame
        await RenderingServer.frame_post_draw
        if not check(root.get_texture().get_image().save_png(captures.path_join("division-transition.png")) == OK,
            "The division report could not be captured."):
            return
    if not press("Ledger & archive", "Касса и архив"):
        return
    var search := current_scene.find_child("archive-search", true, false) as LineEdit
    var archive := current_scene.find_child("archive-records", true, false) as ItemList
    if not check(search != null and archive != null, "Archive search is unavailable."):
        return
    search.text = "Повышение и вылет" if russian else "Promotion and relegation"
    search.text_changed.emit(search.text)
    if not check(archive.item_count == 1 and archive.get_item_text(0).contains("Red Stars"), "The public movement record was missing from the archive."):
        return
    change_scene_to_file(menu)
    await scene_changed
    if not press("Continue campaign", "Продолжить кампанию"):
        return
    await scene_changed
    if not press("To next fixture", "К матчу") or not press("Save", "Сохранить"):
        return
    snapshot = state()
    var played := false
    for fixture in snapshot.get("Fixtures", []):
        var involves_player: bool = fixture["HomeClubId"] == own_club or fixture["AwayClubId"] == own_club
        if involves_player and lower[0]["FixtureIds"].has(fixture["Id"]) and fixture.get("Result") != null:
            played = true
            break
    if not check(played, "Advancing did not play the player's club in its new division."):
        return
    print("GODOT DIVISIONS PASS: two tables, recorded relegation, save and reload, played in the new division.")
    quit()
