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
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == (translated if russian else english):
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
    if not check(setup != null and setup.get_item_index(1) >= 0
        and setup.get_item_text(setup.get_item_index(1)) == ("Два дивизиона" if russian else "Two divisions"),
        "The two-division campaign option was missing."):
        return
    setup.select(setup.get_item_index(1))
    if not press("New campaign", "Новая кампания"):
        return
    await scene_changed
    for round_index in range(6):
        if not press("To next fixture", "К матчу"):
            return
    if not press("Save", "Сохранить") or not press("Load", "Загрузить") or not press("World & calendar", "Мир и календарь"):
        return
    if not press("League table", "Таблица лиги"): return
    var report := current_scene.find_child("table-season-report", true, false) as Label
    var division := current_scene.find_child("table-competition", true, false) as OptionButton
    if not check(report != null and report.is_visible_in_tree() and division != null and division.is_visible_in_tree() and division.item_count == 2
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
    if not play_as_new_group(snapshot) or not press("Group Room", "Штаб"):
        return
    if not captures.is_empty() and DisplayServer.get_name() != "headless":
        await process_frame
        await RenderingServer.frame_post_draw
        if not check(root.get_texture().get_image().save_png(captures.path_join("division-group-room.png")) == OK,
            "The new supporters' room could not be captured."):
            return
    if not book_and_play_away_trip():
        return
    print("GODOT DIVISIONS PASS: recorded relegation and a new group's paid away trip after reload.")
    quit()

func play_as_new_group(snapshot: Dictionary) -> bool:
    var picker := current_scene.find_child("campaign-group", true, false) as OptionButton
    var target: Dictionary = {}
    for group in snapshot.get("Organizations", []):
        if group["ClubId"] == "10000000-0000-0000-0000-000000000008":
            target = group
            break
    if not check(picker != null and not target.is_empty() and target["Members"].size() >= 3,
        "A new club's supporter group could not be found."):
        return false
    for row in picker.item_count:
        if str(picker.get_item_metadata(row)) == target["Id"]:
            picker.select(row)
            picker.item_selected.emit(row)
            break
    if not check(picker.get_item_text(picker.selected) == target["Name"], "The new group could not be selected."):
        return false
    if not press("To next fixture", "К матчу") or not press("Save", "Сохранить") or not press("Load", "Загрузить"):
        return false
    var updated := state()
    var fixture_played := false
    for fixture in updated.get("Fixtures", []):
        if fixture["Date"] == updated["CurrentDate"] and fixture.get("Result") != null and target["ClubId"] in [fixture["HomeClubId"], fixture["AwayClubId"]]:
            fixture_played = true
            break
    return check(fixture_played and updated.get("SelectedOrganizationId") == target["Id"]
        and picker.get_item_text(picker.selected) == target["Name"], "The new group could not play and resume its own campaign.")

func book_and_play_away_trip() -> bool:
    var before := state()
    var group_id: String = before.get("SelectedOrganizationId")
    var rail_caption := "Групповые билеты на поезд" if russian else "Group rail tickets"
    var chosen := false
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.toggle_mode and not button.disabled and button.text == rail_caption:
            button.button_pressed = true
            chosen = true
            break
    if not check(chosen, "Expected a payable rail alternative for the new group."):
        return false
    if not press("Pay 90 and book Group rail tickets", "Оплатить 90 и забронировать «Групповые билеты на поезд»"):
        return false
    if not press("Save", "Сохранить") or not press("Load", "Загрузить"):
        return false
    var booked := state()
    var plans: Array = booked.get("MatchdayPlans", [])
    var reservations := plans.filter(func(plan: Dictionary) -> bool:
        return plan["OrganizationId"] == group_id and plan.get("Outcome") == null and plan["Cost"] == 90)
    if not check(reservations.size() == 1, "The new group's paid rail booking was not saved once."):
        return false
    if not press("To next fixture", "К матчу") or not press("Save", "Сохранить"):
        return false
    var played := state()
    for plan in played.get("MatchdayPlans", []):
        if plan["Id"] == reservations[0]["Id"]:
            var outcome: Variant = plan.get("Outcome")
            return check(outcome is Dictionary and not outcome.get("AttendeeIds", []).is_empty(),
                "The saved booking had no recorded supporters at the away fixture.")
    return check(false, "The paid away booking disappeared from the saved campaign.")
