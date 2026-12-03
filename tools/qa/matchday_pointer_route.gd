extends SceneTree

var russian: bool
var save_path: String

func _initialize() -> void:
    run.call_deferred()

func choose(english: String, translated: String) -> String:
    return translated if russian else english

func check(condition: bool, message: String) -> bool:
    if not condition:
        push_error(message)
        quit(1)
    return condition

func find_button(label: String, by_name := false, prefix := false) -> Button:
    for button in current_scene.find_children("*", "Button", true, false):
        var actual := str(button.name) if by_name else str(button.text)
        if button.is_visible_in_tree() and (actual.begins_with(label) if prefix else actual == label):
            return button
    return null

func click(label: String, by_name := false, prefix := false) -> bool:
    var button := find_button(label, by_name, prefix)
    if not check(button != null and not button.disabled, "Missing enabled control: " + label):
        return false
    var point := button.get_global_rect().get_center()
    if not check(root.get_visible_rect().has_point(point), "Control outside the viewport: " + label):
        return false
    var motion := InputEventMouseMotion.new()
    motion.position = point
    motion.global_position = point
    root.push_input(motion, true)
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = point
        event.global_position = point
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = pressed
        root.push_input(event, true)
    await process_frame
    await process_frame
    return true

func text_visible(part: String) -> bool:
    for label in current_scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.contains(part):
            return true
    return false

func capture(filename: String) -> bool:
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if destination.is_empty() or DisplayServer.get_name() == "headless":
        return true
    await RenderingServer.frame_post_draw
    return check(root.get_texture().get_image().save_png(destination.path_join(filename)) == OK, "Screenshot failed: " + filename)

func run() -> void:
    var isolated := "terrace-codex-matchday-pointer-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(save_path), "Save isolation failed."):
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Start scene was unavailable."):
        return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")):
        return
    var details := choose("Bookings, partners and designs for any fixture  →", "Бронь, партнёры и эскизы по матчам  →")
    if not await click(choose("Matchday", "День матча")) or not await click(details):
        return
    var display_payment := find_button("matchday-choreography-commit", true)
    if not check(display_payment != null and not display_payment.disabled
        and display_payment.text.contains(choose("Pay 60 · Coordinated flags · 10 July", "Оплатить 60 · Флаги по секторам · 10 июля")),
        "The detailed display payment did not name its localized layout, charge and fixture date."):
        return
    if not await click(choose("Group Room", "Штаб")):
        return
    if not await click(choose("Coordinated flags", "Флаги по секторам")):
        return
    if not await click(choose("Pay 60 and confirm Coordinated flags", "Внести 60 и утвердить «Флаги по секторам»")):
        return
    if not await click(choose("Open paid plan ·", "Открыть оплаченный план ·"), false, true):
        return

    var payment := find_button("matchday-book-on-ticket-home-banner", true)
    if not check(payment != null and payment.text.contains(choose("10 July", "10 июля")) and payment.text.contains("80")
        and text_visible(choose("Paid so far", "Уже оплачено")), "The paid display and the open booking must appear on the same dated ticket."):
        return
    if not await capture("01-inline-payment.png") or not await click("matchday-book-on-ticket-home-banner", true):
        return
    if not check(find_button("matchday-book-on-ticket-home-banner", true) == null and text_visible("860"), "The inline commitment did not settle once."):
        return

    if not await click(details) or not await click(choose("To next fixture", "К матчу")):
        return
    var title := current_scene.find_child("matchday-ticket-title", true, false) as Label
    if not check(title != null and title.is_visible_in_tree() and title.get_global_rect().position.y >= 120
        and root.get_visible_rect().has_point(title.get_global_rect().get_center()), "Advancing must bring the result ticket back into view."):
        return
    if not await capture("02-result-at-top.png") or not await click(details):
        return
    if not check(text_visible(choose("has been played. Choose an upcoming fixture", "уже сыгран. Для брони выберите предстоящую"))
        and find_button("matchday-book-in-details-", true, true) == null and text_visible(choose("2 of 2 members attended", "были 2 из 2")),
        "A played match must show its result and keep other dates' payment buttons hidden."):
        return
    if not await capture("03-played-no-payment.png"):
        return

    if not await click(choose("Back to the plan  →", "Назад к схеме  →")):
        return
    if not await click(choose("7 Aug", "7 авг"), false, true):
        return
    if not await click(choose("+1 day", "+1 день")):
        return
    var selected_title := current_scene.find_child("matchday-ticket-title", true, false) as Label
    if not check(selected_title != null and selected_title.text == choose("Red Stars v Volga Rovers", "Red Stars — Volga Rovers"),
        "Advancing a quiet day switched the explicitly selected ticket."):
        return
    if not await click(choose("24 Jul", "24 июля"), false, true):
        return
    if not await click(details):
        return
    var rail := find_button("matchday-book-in-details-away-rail", true)
    if not check(rail != null and rail.text.contains(choose("24 July", "24 июля")) and rail.text.contains("90"), "Selecting July 24 did not expose its dated rail quote."):
        return
    if not await click("matchday-book-in-details-away-rail", true) or not await click(choose("Save", "Сохранить")):
        return
    var saved: Variant = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    if not check(saved is Dictionary and saved.get("SelectedOrganizationId") != null, "The pointer route did not save."):
        return
    var plans: Array = saved.get("MatchdayPlans", []).filter(func(item: Dictionary) -> bool: return item["OrganizationId"] == saved["SelectedOrganizationId"])
    var days: Dictionary = {}
    for fixture in saved.get("Fixtures", []):
        days[fixture["Id"]] = fixture["Date"]
    var paid_home := plans.any(func(item: Dictionary) -> bool: return item["Cost"] == 80 and item.get("Outcome") != null and days[item["FixtureId"]] == "2026-07-10")
    var paid_away := plans.any(func(item: Dictionary) -> bool: return item["Cost"] == 90 and item.get("Outcome") == null and days[item["FixtureId"]] == "2026-07-24")
    if not check(plans.size() == 2 and paid_home and paid_away,
        "The two payments were not recorded on the expected played and upcoming fixtures."):
        return
    if not await click(choose("Load", "Загрузить")) or not await click(choose("Ledger & archive", "Касса и архив")):
        return
    var paid_fixture := find_button("ledger-open-paid-fixture", true)
    if not check(text_visible("770") and paid_fixture != null and paid_fixture.text.contains(choose("24 July", "24 июля"))
        and text_visible(choose("paid 90 for Group rail tickets", "оплатила «Групповые билеты на поезд» за 90")),
        "After reload, the cashbook should identify the July 24 commitment and distinguish match date from payment date."):
        return
    if not await capture("04-ledger-match-date.png") or not await click("ledger-open-paid-fixture", true):
        return
    if not check(text_visible(choose("confirmed 11 July", "бронь от 11 июля")) and find_button("matchday-book-on-ticket-home-banner", true) == null,
        "The cashbook did not reopen the booked away match."):
        return
    print("GODOT MATCHDAY POINTER PASS: inline quote, closed fixture, explicit next booking and reload.")
    quit()
