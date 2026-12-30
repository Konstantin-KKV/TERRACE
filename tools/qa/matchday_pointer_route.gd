extends SceneTree

var russian: bool
var save_path: String

func _initialize() -> void:
    run.call_deferred()

func choose(english: String, translated: String) -> String:
    return translated if russian else english

func pilot_spelling(original:String)->String:
    if not russian:return original
    var names:={"Aida Karimova":"Аида Каримова","Mikhail Orlov":"Михаил Орлов",
        "Nikita Lebedev":"Никита Лебедев","Vera Antonova":"Вера Антонова",
        "Yuri Gromov":"Юрий Громов","Pavel Morozov":"Павел Морозов",
        "Timur Rakhimov":"Тимур Рахимов","Elena Sokolova":"Елена Соколова"}
    return names.get(original,original)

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
    if by_name and label == "presentation-open" and not find_button(label, true, false):
        if not await click("campaign-tools", true): return false
    var button := find_button(label, by_name, prefix)
    if not check(button != null and not button.disabled, "Missing enabled control: " + label):
        return false
    if OS.get_cmdline_user_args().has("--keyboard"):
        return await keyboard_button(button)
    return await click_button(button)

func keyboard_button(button: Button) -> bool:
    await process_frame
    var title := button.text
    button.grab_focus()
    if not check(root.gui_get_focus_owner() == button, "Keyboard focus unavailable: " + title):
        return false
    var fired := [false]
    var observe := func() -> void: fired[0] = true
    button.pressed.connect(observe, CONNECT_ONE_SHOT)
    for pressed in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = pressed
        root.push_input(event)
        await process_frame
    if is_instance_valid(button) and button.pressed.is_connected(observe):
        button.pressed.disconnect(observe)
    await process_frame
    return check(fired[0], "Keyboard activation failed: " + title)

func click_button(button: Button) -> bool:
    await process_frame
    await process_frame
    var title := button.text
    var fired := [false]
    var observe := func() -> void: fired[0] = true
    button.pressed.connect(observe, CONNECT_ONE_SHOT)
    var scroller := button.get_parent()
    while scroller != null and not scroller is ScrollContainer:
        scroller = scroller.get_parent()
    if scroller != null:
        var viewport: Rect2 = scroller.get_global_rect()
        # A long forecast at 125% may be several viewports below the programme.
        # Use real wheel events and a bounded travel budget proportional to the document.
        var scroll := scroller as ScrollContainer
        var pages := scroll.get_v_scroll_bar().max_value / maxf(1, viewport.size.y)
        var budget := clampi(ceili(pages * 12), 18, 96)
        var stalled := 0
        for attempt in range(budget):
            var before := scroll.scroll_vertical
            var bounds := button.get_global_rect()
            if viewport.encloses(bounds):
                break
            var wheel := InputEventMouseButton.new()
            wheel.position = viewport.get_center()
            # A list inside the document can consume the wheel until its own first row.
            if stalled >= 2: wheel.position.x = viewport.position.x + 5
            wheel.global_position = wheel.position
            wheel.button_index = MOUSE_BUTTON_WHEEL_UP if bounds.position.y < viewport.position.y else MOUSE_BUTTON_WHEEL_DOWN
            wheel.pressed = true
            root.push_input(wheel, true)
            var released := wheel.duplicate() as InputEventMouseButton
            released.pressed = false
            root.push_input(released, true)
            await process_frame
            stalled = stalled + 1 if scroll.scroll_vertical == before else 0
            if attempt == 17:
                print("POINTER long scroll ", button.name, " offset=", scroll.scroll_vertical, " remaining=", button.global_position.y - viewport.position.y)
        if not check(viewport.has_point(button.get_global_rect().get_center()), "Control outside the scroll area: %s (%s in %s)" % [button.text, button.get_global_rect(), viewport]):
            return false
    # A paper turn or a delayed scroll can still be settling. Wait for the
    # actual target before pressing. Never retry a payment after mouse-down.
    for step in 8:
        var previous := button.get_global_rect()
        await process_frame
        if previous == button.get_global_rect(): break
    var point := button.get_global_rect().get_center()
    if not check(root.get_visible_rect().has_point(point), "Control outside the viewport: %s %s %s" % [button.name, button.text, button.get_global_rect()]):
        return false
    # OS pointer events may clear the hover between real frames. Confirm the
    # hit target before a single press, without ever repeating a purchase.
    var acquired := false
    for attempt in 18:
        if not is_instance_valid(button) or not button.is_visible_in_tree() or button.disabled:
            break
        point = button.get_global_rect().get_center()
        var motion := InputEventMouseMotion.new()
        motion.position = point
        motion.global_position = point
        root.push_input(motion, true)
        var hovered := root.gui_get_hovered_control()
        if hovered == button or (hovered != null and button.is_ancestor_of(hovered)):
            acquired = true
            break
        await process_frame
    if not acquired:
        if is_instance_valid(button) and button.pressed.is_connected(observe):
            button.pressed.disconnect(observe)
        return check(false, "Pointer could not acquire %s at %s. Hover %s" % [title,point,root.gui_get_hovered_control()])
    # Send a click as one input batch. A real desktop mouse-move arriving
    # between frames can turn a two-frame gesture into a drag out of the window.
    # Retain the longer gesture for separate diagnostics. Do not retry clicks.
    var held := OS.get_cmdline_user_args().has("--held-pointer")
    for pressed in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = point
        event.global_position = point
        event.button_index = MOUSE_BUTTON_LEFT
        event.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
        event.pressed = pressed
        root.push_input(event, true)
        if pressed and held:await process_frame
    await process_frame
    await process_frame
    if not held:await process_frame
    if is_instance_valid(button) and button.pressed.is_connected(observe):
        button.pressed.disconnect(observe)
    if not fired[0]:
        print("Pointer did not reach ", title, " at ", point, ". Hover: ", root.gui_get_hovered_control())
    return check(fired[0], "The click did not activate " + title)

func text_visible(part: String) -> bool:
    for label in current_scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.contains(part):
            return true
    return false

func capture(filename: String) -> bool:
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if destination.is_empty() or DisplayServer.get_name() == "headless":
        return true
    # Leave the intentional mid-replay frame alone. Printed spreads should be flat and readable.
    if filename != "04-chant.png":
        var curl := current_scene.find_child("paper-curl", true, false) as Control
        if curl != null and curl.visible:
            var deadline := Time.get_ticks_msec() + 2000
            while is_instance_valid(curl) and curl.visible and Time.get_ticks_msec() < deadline:
                await process_frame
            if not check(not is_instance_valid(curl) or not curl.visible, "Sheet turn did not finish in " + filename): return false
            await process_frame
    if OS.get_cmdline_user_args().has("--qa-draw"):
        RenderingServer.force_draw(false)
    else:
        await RenderingServer.frame_post_draw
    if OS.get_cmdline_user_args().has("--review-pause"):
        for frame in 66: await process_frame
    return check(root.get_texture().get_image().save_png(destination.path_join(filename)) == OK, "Screenshot failed: " + filename)

func run() -> void:
    var isolated := "terrace-codex-matchday-pointer-" + Crypto.new().generate_random_bytes(12).hex_encode()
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
    if OS.get_cmdline_user_args().has("--expect-window"):
        if not check(DisplayServer.get_name() != "headless", "Expected a native window."):
            return
        var target := Vector2i(1280, 720)
        for arg in OS.get_cmdline_user_args():
            if not arg.begins_with("--window-size="):
                continue
            var dimensions := arg.trim_prefix("--window-size=").split("x")
            if not check(dimensions.size() == 2 and dimensions[0].is_valid_int() and dimensions[1].is_valid_int(),
                "Use --window-size=WIDTHxHEIGHT for native evidence."):
                return
            target = Vector2i(int(dimensions[0]), int(dimensions[1]))
        if DisplayServer.window_get_size() != target:
            DisplayServer.window_set_size(target)
            await process_frame
            await process_frame
        var size := DisplayServer.window_get_size()
        var hosted := OS.get_cmdline_user_args().has("--hosted-window")
        if not check(size == target or (hosted and target == Vector2i(1280, 720) and size.x >= 1024 and size.y == 720),
            "Native pointer window did not match %s; observed %s." % [target, size]):
            return
        print("GODOT POINTER WINDOW: %d×%d" % [size.x, size.y])
    if OS.get_cmdline_user_args().has("--field-print"):
        if not await click(choose("New campaign", "Новая кампания")): return
        await process_frame
        await process_frame
        if not await click("clock-open-week", true): return
        var week := current_scene.find_child("dated-calendar", true, false) as FoldableContainer
        if not check(week.is_visible_in_tree() and not week.folded, "Clock did not open the week"): return
        if not await click("week-match-", true, true): return
        if not check(find_button("nav-matchday", true).button_pressed, "Weekly print missed matchday"): return
        if not await click("nav-overview", true) or not await click("hq-face-", true, true): return
        if not check(find_button("nav-group", true).button_pressed, "Portrait missed the council"): return
        if not await click("clock-open-match", true): return
        for down in [true, false]:
            var shortcut := InputEventKey.new()
            shortcut.keycode = KEY_6
            shortcut.alt_pressed = true
            shortcut.pressed = down
            root.push_input(shortcut)
            await process_frame
        if not check(find_button("nav-museum", true).button_pressed, "Alt+6 missed the museum"): return
        if not await click("museum-empty-editions", true): return
        var tabs := current_scene.find_child("workshop-tabs", true, false) as TabContainer
        if not check(tabs.is_visible_in_tree() and tabs.current_tab == 3, "Missing first issue editor, visible=%s tab=%s" % [tabs.is_visible_in_tree(), tabs.current_tab]): return
        if not await capture("first-issue.png"): return
        print("GODOT FIELD PRINT PASS")
        quit()
        return
    if OS.get_cmdline_user_args().has("--observer-file"):
        if not await click(choose("New campaign", "Новая кампания")): return
        await process_frame
        await process_frame
        if not await click("nav-relationships", true): return
        if not await click("iceberg-file-", true, true): return
        if not check(current_scene.find_child("iceberg-evidence-strip",true,false) != null, "No evidence mounted"): return
        if not await capture("known-contact.png"): return
        if not await click("relationship-network-back", true): return
        print("GODOT OBSERVER FILE PASS")
        quit()
        return
    if OS.get_cmdline_user_args().has("--club-files"):
        # The two opening pilot groups support the same club. Use a multi-club campaign.
        var format := current_scene.find_child("start-format",true,false) as OptionButton
        format.select(format.get_item_index(3))
        if not await click(choose("New campaign", "Новая кампания")): return
        await process_frame
        await process_frame
        var crest := current_scene.find_child("campaign-club-print", true, false) as TextureRect
        if not check(crest != null and crest.is_visible_in_tree() and crest.texture != null, "Missing club block"): return
        var club := current_scene.find_child("campaign-club-identity", true, false) as Label
        var previous := club.text
        var first := crest.texture
        var group := current_scene.find_child("campaign-group", true, false) as OptionButton
        var original := group.selected
        for i in group.item_count:
            group.select(i)
            group.item_selected.emit(i)
            await process_frame
            if previous != club.text: break
        if not check(previous != club.text and crest.texture != first, "Switched club kept old print"): return
        if not await capture("other-club.png"): return
        group.select(original)
        group.item_selected.emit(original)
        await process_frame
        if not check(crest.texture == first and club.text == previous, "First club not restored"): return
        if not await click("nav-matchday", true): return
        var pair := current_scene.find_child("fixture-club-prints",true,false)
        if not check(pair != null and pair.get_child_count() == 2, "Fixture pair missing"): return
        if not await capture("programme.png"): return
        print("GODOT CLUB FILES PASS")
        quit()
        return
    if OS.get_cmdline_user_args().has("--design-review"):
        await design_review()
        return
    if OS.get_cmdline_user_args().has("--match-journey"):
        await programme_route()
        return
    if OS.get_cmdline_user_args().has("--desk-pointer"):
        await desk_pointer_route()
        return
    if OS.get_cmdline_user_args().has("--week-paper"):
        await week_paper_route()
        return
    if OS.get_cmdline_user_args().has("--settings-check"):
        await settings_route()
        return
    if OS.get_cmdline_user_args().has("--audio-accessibility-check"):
        await audio_accessibility_route()
        return
    if OS.get_cmdline_user_args().has("--headquarters-fit-out-check"):
        await headquarters_fit_out_route()
        return
    if OS.get_cmdline_user_args().has("--headquarters-check"):
        await headquarters_route()
        return
    if OS.get_cmdline_user_args().has("--fanzine-check"):
        await fanzine_route()
        return
    if OS.get_cmdline_user_args().has("--archive-check"):
        await archive_route()
        return
    if OS.get_cmdline_user_args().has("--career-return-check"):
        await career_return_route()
        return
    if OS.get_cmdline_user_args().has("--career-check"):
        await career_route()
        return
    if OS.get_cmdline_user_args().has("--low-budget"):
        await low_budget_route()
        return
    if OS.get_cmdline_user_args().has("--assembly"):
        await assembly_route()
        return
    if not await click(choose("New campaign", "Новая кампания")):
        return
    var details := choose("Bookings, partners and designs for any fixture  →", "Бронь, партнёры и эскизы по матчам  →")
    if not await click("nav-matchday", true) or not await click(details):
        return
    var display_payment := find_button("matchday-choreography-commit", true)
    if not check(display_payment != null and not display_payment.disabled
        and display_payment.text.contains(choose("Pay 60\u00a0CU · Coordinated flags · 10 July", "Оплатить 60\u00a0ед. · Флаги по секторам · 10 июля")),
        "The detailed display payment did not name its localized layout, charge and fixture date."):
        return
    if not await click("nav-overview", true):
        return
    if not await click(choose("Coordinated flags", "Флаги по секторам")):
        return
    if not await click(choose("Pay 60\u00a0CU and confirm Coordinated flags", "Внести 60\u00a0ед. и утвердить «Флаги по секторам»")):
        return
    if not await click(choose("Open paid plan ·", "Открыть оплаченный план ·"), false, true):
        return

    var payment := find_button("matchday-book-on-ticket-home-banner", true)
    if not check(payment != null and payment.theme_type_variation == &"TerracePayment" and payment.text.contains(choose("10 July", "10 июля")) and payment.text.contains("80")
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
    if not check(selected_title != null and selected_title.text == choose("Red Stars v Volga Rovers", "Красные звёзды — Волжские странники"),
        "Quiet day, expected the selected fixture, got "+(selected_title.text if selected_title!=null else "no ticket")):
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
    if not await click(choose("Load", "Загрузить")) or not await click("nav-records", true):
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
    root.close_requested.emit()

func low_budget_route() -> void:
    var format := current_scene.find_child("start-format", true, false) as OptionButton
    format.select(format.get_item_index(2))
    if not await click(choose("New campaign", "Новая кампания")):
        return
    if not select_group("Brow End"):
        return
    await process_frame

    if not await click("nav-world", true) or not await click("world-open-exchange", true):
        return
    var visit: Button
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.get_meta("program_kind", "") == "VisitAbroad":
            visit = button
            break
    if not check(visit != null, "Brow End could not initiate an exchange.") or not await click_button(visit):
        return
    var saved := await read_pointer_save()
    if not check(saved.get("InternationalPrograms", []).size() == 1, "The outgoing program was not created."):
        return
    var program: Dictionary = saved["InternationalPrograms"][0]
    var fixture: Dictionary = saved["Fixtures"].filter(func(item: Dictionary) -> bool: return item["Id"] == program["FixtureId"])[0]
    var days_until_match := int((Time.get_unix_time_from_datetime_string(fixture["Date"]) - Time.get_unix_time_from_datetime_string(saved["CurrentDate"])) / 86400.0)
    if not select_group("North Stand Collective"):
        return
    await process_frame
    var receipt := current_scene.find_child("exchange-receipt", true, false) as Label
    if not check(receipt != null and receipt.is_visible_in_tree()
        and receipt.text.contains(choose("Arranged by Brow End", "Матч организовала группа «Brow End»"))
        and not receipt.text.contains("95"), "The visiting group's arrangement fee appeared on the receiving group's receipt."):
        return
    if not select_group("Brow End") or not await click("nav-records", true):
        return
    if not await click("ledger-open-paid-fixture", true) or not await click(choose("Compare options in the Group Room  →", "Сравнить варианты в штабе  →")):
        return
    var train := find_button(choose("Cross-border rail", "Международный поезд"))
    var coach := find_button(choose("Cross-border charter", "Международный автобус"))
    if not check(train != null and not train.disabled and coach != null and coach.disabled,
        "Brow End should be able to afford rail after the arrangement, with the charter over budget."):
        return
    if not await capture("01-brow-end-travel-choices.png"):
        return

    for day in range(days_until_match - 3):
        if not await click(choose("+1 day", "+1 день")):
            return
    if not check(text_visible(choose("Booking closed", "Бронь закрыта"))
        and find_button(choose("Cross-border rail", "Международный поезд")) == null,
        "After the deadline, the Group Room still prioritizes the expired exchange."):
        return
    if not await capture("02-brow-end-closed-booking.png"):
        return
    var next_match := choose("To next fixture", "К матчу")
    var resolved := program
    for advance in range(4):
        if resolved.get("Outcome") != null:
            break
        if not await click(next_match):
            return
        saved = await read_pointer_save()
        resolved = saved["InternationalPrograms"][0]
    if not check(resolved.get("Outcome") != null and resolved["Outcome"]["Participants"].is_empty()
        and saved.get("MatchdayPlans", []).all(func(plan: Dictionary) -> bool: return plan["OrganizationId"] != program["OrganizerId"]),
        "Skipping the exchange did not settle with zero attendance and no travel charge."):
        return
    if not await click("nav-matchday", true) or not await click(choose("Bookings, partners and designs for any fixture  →", "Бронь, партнёры и эскизы по матчам  →")):
        return
    var rail := find_button("matchday-book-in-details-away-rail", true)
    var banner := find_button("matchday-book-in-details-home-banner", true)
    if (rail == null or rail.disabled) and (banner == null or banner.disabled):
        var selector := current_scene.find_child("matchday-fixture-picker", true, false) as OptionButton
        var upcoming := saved["Fixtures"].filter(func(item: Dictionary) -> bool: return item["Date"] > saved["CurrentDate"]) as Array
        var available := upcoming.map(func(item: Dictionary) -> String: return item["Id"])
        var choice := -1
        for index in selector.item_count:
            if available.has(selector.get_item_metadata(index)):
                choice = index
                break
        if not check(choice >= 0, "The fixture picker did not list an upcoming match."):
            return
        selector.select(choice)
        selector.item_selected.emit(choice)
        await process_frame
        rail = find_button("matchday-book-in-details-away-rail", true)
        banner = find_button("matchday-book-in-details-home-banner", true)
    var payment := rail if rail != null and not rail.disabled else banner
    if not check(payment != null and not payment.disabled, "No affordable recovery booking was available for Brow End.") or not await click_button(payment):
        return
    saved = await read_pointer_save()
    var plan: Dictionary = saved["MatchdayPlans"].filter(func(item: Dictionary) -> bool: return item["OrganizationId"] == program["OrganizerId"])[0]
    var attempts := 0
    while plan.get("Outcome") == null and attempts < 8:
        if not await click(next_match):
            return
        saved = await read_pointer_save()
        plan = saved["MatchdayPlans"].filter(func(item: Dictionary) -> bool: return item["Id"] == plan["Id"])[0]
        attempts += 1
    if not check(plan.get("Outcome") != null and not plan["Outcome"]["AttendeeIds"].is_empty(),
        "The next affordable match booking did not produce attendance."):
        return
    if not await capture("03-brow-end-back-in-the-stand.png"):
        return
    var group: Dictionary = saved["Organizations"].filter(func(item: Dictionary) -> bool: return item["Id"] == program["OrganizerId"])[0]
    var calendar: Array = saved["Fixtures"].filter(func(item: Dictionary) -> bool:
        return str(item["Id"]).begins_with("40000000-0000-0002-") and (item["HomeClubId"] == group["ClubId"] or item["AwayClubId"] == group["ClubId"]))
    calendar.sort_custom(func(left: Dictionary, right: Dictionary) -> bool: return left["Date"] < right["Date"])
    var opening := calendar.slice(0, 3)
    if not check(opening.size() == 3, "Brow End's opening three fixtures are missing."):
        return
    for advance in range(8):
        if saved["CurrentDate"] >= opening[-1]["Date"]:
            break
        if not await click(next_match):
            return
        saved = await read_pointer_save()
    var opening_ids := opening.map(func(item: Dictionary) -> String: return item["Id"])
    var played: Array = saved["Fixtures"].filter(func(item: Dictionary) -> bool:
        return opening_ids.has(item["Id"]) and item.get("Result") != null)
    if not check(played.size() == 3,
        "Brow End did not finish its first three league rounds."):
        return
    print("GODOT LOW BUDGET PASS: unaffordable charter, missed four-day cutoff, no fare paid, attendance on the next affordable booking.")
    root.close_requested.emit()

func read_pointer_save() -> Dictionary:
    if not await click(choose("Save", "Сохранить")):
        return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    return data if data is Dictionary else {}

func select_group(group_name: String) -> bool:
    var picker := current_scene.find_child("campaign-group", true, false) as OptionButton
    for index in picker.item_count:
        var known:={"Railway Terrace Group":"20000000-0000-0000-0000-000000000002",
            "North Stand Collective":"20000000-0000-0000-0000-000000000001"}
        if picker.get_item_text(index) == group_name or (known.has(group_name) and str(picker.get_item_metadata(index))==known[group_name]):
            picker.select(index)
            picker.item_selected.emit(index)
            return true
    return check(false, "Missing campaign group: " + group_name)

func assembly_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")):
        return
    if not await capture("00-headquarters.png") or not await click("hq-open-steward", true):
        return
    var profile := current_scene.find_child("assembly-member-profile", true, false) as Label
    if not check(profile != null and profile.is_visible_in_tree() and profile.text.contains(choose("Mikhail Orlov","Михаил Орлов")),
        "The steward shortcut did not open the leader's roster profile."):
        return
    var roster := current_scene.find_child("assembly-member-list", true, false) as ItemList
    var search := current_scene.find_child("assembly-member-search", true, false) as LineEdit
    var statuses := current_scene.find_child("assembly-member-status", true, false) as OptionButton
    search.text = "Aida"
    search.text_changed.emit(search.text)
    if not check(roster.item_count == 1 and roster.get_item_text(0).contains(choose("Aida","Аида")) and not profile.text.contains(choose("Mikhail","Михаил")),
        "Roster search kept a filtered member or stale profile."):
        return
    roster.select(0)
    roster.item_selected.emit(0)
    if not check(profile.text.contains(choose("Aida","Аида")), "The search result did not open a member profile."):
        return
    statuses.select(statuses.item_count - 1)
    statuses.item_selected.emit(statuses.selected)
    if not check(roster.item_count == 1 and not roster.is_item_selectable(0), "Member role filter did not report an empty result."):
        return
    statuses.select(0)
    statuses.item_selected.emit(0)
    search.text = ""
    search.text_changed.emit("")
    var initial := await read_pointer_save()
    if not await click("assembly-raise-club-funded-materials", true):
        return
    if not await click("nav-overview", true) or not await click("hq-open-council", true):
        return
    var review := find_button(choose("Open a leadership review", "Обсудить руководство"))
    if review != null and not await click_button(review):
        return
    var terms := current_scene.find_child("assembly-policy-commitment", true, false) as OptionButton
    if not check(terms != null and terms.is_visible_in_tree() and terms.item_count == 3, "The funding policy could not be attached to the settlement."):
        return
    terms.select(1)
    terms.item_selected.emit(1)
    if not await click(choose("Put this settlement to those who decide", "Вынести условия соглашения на решение")):
        return
    if not await click("assembly-relations-club-funded-materials", true):
        return
    if not check(text_visible(choose("Mikhail Orlov said: Stay self-funded", "Михаил Орлов · заявленная позиция: Оставить самофинансирование")),
        "The Relationships screen should preserve the leader's declared position on the funding question."):
        return
    if not await capture("04-assembly-positions-in-relationships.png"):
        return
    if not select_group("Railway Terrace Group"):
        return
    await process_frame
    var internal := current_scene.find_child("relationship-internal-policy", true, false) as Control
    if not check(internal != null and not internal.is_visible_in_tree(), "Another group could open North Stand's internal funding dispute."):
        return
    if not select_group("North Stand Collective") or not await click("nav-group", true):
        return
    if not await click("assembly-minutes-club-funded-materials", true):
        return
    var decision := choose("Decision: Accept club funding.", "Решение: Принять помощь клуба.")
    var file := current_scene.find_child("archive-selected-detail", true, false) as Label
    if not check(file != null and file.is_visible_in_tree() and file.text.contains(decision)
        and file.text.contains(choose("Any separate payment appears in the ledger", "Отдельная оплата будет видна в кассе")),
        "The archive link did not open the funding decision."):
        return
    if not await capture("05-assembly-funding-in-archive.png"):
        return
    var saved := await read_pointer_save()
    var policies: Array = saved.get("PolicyDisputes", [])
    if not check(policies.size() == 1 and policies[0].get("SettledHistoryId") != null
        and saved.get("Transactions", []).size() == initial.get("Transactions", []).size(),
        "The signed decision must be recorded without posting a payment."):
        return
    if not await click(choose("Load", "Загрузить")) or not await click("nav-group", true):
        return
    if not await click("assembly-minutes-club-funded-materials", true) or not check(text_visible(decision), "The signed decision did not survive reloading."):
        return
    if not await council_to_tifo():
        return
    print("GODOT ASSEMBLY POINTER PASS: HQ, council, privacy, archive, dated workshop, undo/redo and recorded tifo outcome.")
    root.close_requested.emit()

func council_to_tifo() -> bool:
    if not await click("nav-group", true) or not await click("assembly-next-home-plan", true):
        return false
    var sectors := current_scene.find_child("stadium-sector-sheet", true, false) as FoldableContainer
    if not check(sectors != null and sectors.is_visible_in_tree(), "The home fixture had no sector sheet."):
        return false
    sectors.folded = false
    await process_frame
    if not await click("stadium-sector-home-centre", true):
        return false
    var capacity := current_scene.find_child("stadium-sector-detail", true, false) as Label
    if not check(capacity != null and capacity.text.contains("20") and capacity.text.contains("6 × 16"),
        "Selecting the centre did not show its own capacity and grid."):
        return false
    if not await capture("05-centre-sector.png") or not await click("stadium-open-sector-workshop", true):
        return false
    var selected_sector := current_scene.find_child("design-sector", true, false) as OptionButton
    if not check(selected_sector != null and selected_sector.get_item_metadata(selected_sector.selected) == "home-centre",
        "The dated workshop did not open the selected sector."):
        return false
    var design := current_scene.find_child("design-name-input", true, false) as LineEdit
    var layers := current_scene.find_child("design-layers", true, false) as ItemList
    var kind := current_scene.find_child("design-element-kind", true, false) as OptionButton
    var id := -1
    for index in kind.item_count:
        if kind.get_item_metadata(index) == "Flags":
            id = index
            break
    if not check(id >= 0 and layers.item_count == 0, "The fixture did not open an empty draft editor."):
        return false
    kind.select(id)
    kind.item_selected.emit(id)
    var name := choose("North Bank flags", "Флаги северного сектора")
    design.text = name
    design.text_changed.emit(name)
    if not await click("design-layer-add", true) or not check(layers.item_count == 1, "The stand layer was not drawn."):
        return false
    if not await click("design-layer-undo", true) or not check(layers.item_count == 0, "Undo did not clear the new layer."):
        return false
    if not await click("design-layer-redo", true) or not check(layers.item_count == 1, "Redo did not restore the layer."):
        return false
    if not await click("design-layer-remove", true) or not await click("design-layer-undo", true):
        return false
    if not check(layers.item_count == 1 and layers.is_selected(0), "Undo of removal did not restore the selection."):
        return false
    if not await capture("06-tifo-undo.png") or not await click("design-save", true):
        return false
    if not check(find_button("design-layer-undo", true).disabled and find_button("design-layer-redo", true).disabled,
        "Editing history crossed a saved revision boundary."):
        return false
    if not await click("workshop-return-fixture", true):
        return false
    var layouts := current_scene.find_child("matchday-layout-picker", true, false) as OptionButton
    var revision := -1
    for index in layouts.item_count:
        if layouts.get_item_text(index).contains(name):
            revision = index
            break
    if not check(revision >= 0, "The saved design was unavailable for this dated match."):
        return false
    layouts.select(revision)
    layouts.item_selected.emit(revision)
    if not await click("matchday-choreography-commit", true) or not await click(choose("To next fixture", "К матчу")):
        return false
    var saved := await read_pointer_save()
    var displays: Array = saved.get("Choreographies", [])
    if not check(displays.size() == 1 and displays[0].get("Outcome") != null and displays[0].get("Design", {}).get("SectorId") == "home-centre",
        "The fixture did not record the committed sector, design revision and outcome."):
        return false
    return await capture("07-committed-tifo-result.png")


func career_return_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")) or not await click(choose("Personal career", "Личная карьера")):
        return
    var candidates := current_scene.find_child("career-candidate", true, false) as OptionButton
    var candidate := -1
    for index in candidates.item_count:
        if candidates.get_item_text(index).begins_with(choose("Mikhail Orlov","Михаил Орлов")):
            candidate = index
            break
    if not check(candidate >= 0, "Mikhail was not eligible to start a career."):
        return
    candidates.select(candidate)
    candidates.item_selected.emit(candidate)
    if not await click(choose("Begin as Mikhail Orlov", "Начать за: Михаил Орлов")):
        return
    if not await click(choose("Step back into a veteran role", "Перейти в ветераны")):
        return
    var caption := choose("Return to active supporter life", "Вернуться к активной жизни в группе")
    var return_button := find_button(caption)
    if not check(return_button != null and return_button.disabled, "A new retirement can be ended without a break."):
        return
    if not await capture("career-return-break.png"):
        return
    if not await click(choose("+7 days", "+7 дней")) or not await click(caption):
        return
    var saved := await read_pointer_save()
    var career: Dictionary = saved.get("PersonalCareer", {})
    var group: Dictionary = saved.get("Organizations", [])[0]
    var leader: Variant = group.get("LeaderId")
    var supporter: Dictionary = career.get("CharacterId", {})
    if not check(saved.get("FormatVersion") == 21 and career.get("IsRetired") == false
        and career.get("Commitments", []).size() == 2 and (leader == null or leader == "" or leader != supporter.get("Value")),
        "Career return did not preserve the retirement or changed who held office."):
        return
    if not await capture("career-return-record.png"):
        return
    if not await click(choose("Load", "Загрузить")):
        return
    if not check(find_button(caption) == null, "Continuing the save replayed a completed return."):
        return
    if not await click(choose("Take a workshop shift with the group", "Взять смену в мастерской")):
        return
    print("GODOT CAREER RETURN PASS: retirement, seven-day break, save reload and workshop duties with no office reinstatement.")
    root.close_requested.emit()


func capture_folio(filename: String, anchor: Control) -> bool:
    if anchor == null or not anchor.is_visible_in_tree():
        return check(false, "Missing open folio: " + filename)
    var parent := anchor.get_parent()
    while parent != null and not parent is ScrollContainer:
        parent = parent.get_parent()
    if parent is ScrollContainer:
        var scroller := parent as ScrollContainer
        scroller.scroll_vertical += roundi(anchor.global_position.y - scroller.global_position.y)
    await process_frame
    return await capture(filename)


func career_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")) or not await click(choose("Personal career", "Личная карьера")):
        return
    var candidates := current_scene.find_child("career-candidate", true, false) as OptionButton
    var aida := -1
    for index in candidates.item_count:
        if candidates.get_item_text(index).begins_with(choose("Aida Karimova","Аида Каримова")):
            aida = index
            break
    if not check(aida >= 0, "Aida was not eligible to start a career."):
        return
    candidates.select(aida)
    candidates.item_selected.emit(aida)
    if not await capture_folio("career-character-selection.png", current_scene.find_child("career-candidate-identity", true, false)):
        return
    if not await click(choose("Begin as Aida Karimova", "Начать за: Аида Каримова")):
        return
    if not check(text_visible(choose("Part-time shifts", "Неполная занятость"))
        and text_visible(choose("Next match", "Следующий матч")), "The career day and next match were not localized."):
        return
    if not await click("act-Study", true) or not await click("trip-HomeTicket", true):
        return
    if not check(text_visible(choose("You have already done this today.", "Сегодня это занятие уже было.")),
        "The diary did not localize a disabled activity reason."):
        return
    var cashbook := current_scene.find_child("career-cashbook", true, false) as FoldableContainer
    cashbook.folded = false
    await process_frame
    await process_frame
    var cash_lines := current_scene.find_child("career-cashbook-lines", true, false)
    if not check(cash_lines != null and cash_lines.get_child_count() >= 3, "The personal cashbook did not show the actual expenses."):
        return
    if not await capture_folio("personal-finances.png", cashbook):
        return
    var saved := await read_pointer_save()
    var career: Dictionary = saved.get("PersonalCareer", {})
    if not check(career.get("Activities", []).size() == 1 and career.get("Trips", []).size() == 1
        and career["Trips"][0]["Cost"] == 22 and text_visible("66"), "The course or ticket did not spend the expected personal funds."):
        return
    if not await click(choose("Load", "Загрузить")):
        return
    var biography := current_scene.find_child("career-biography", true, false) as Button
    if not check(biography != null and biography.is_visible_in_tree() and not biography.button_pressed, "No career biography after reload."):
        return
    var ancestor := biography.get_parent()
    while ancestor != null and not ancestor is ScrollContainer:
        ancestor = ancestor.get_parent()
    var diary_scroll := ancestor as ScrollContainer
    if not check(diary_scroll != null, "The diary is missing its scroll container."):
        return
    diary_scroll.scroll_vertical = 0
    await process_frame
    if not await capture("career-diary.png"):
        return
    biography.grab_focus()
    await process_frame
    for pressed in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_ENTER
        event.pressed = pressed
        root.push_input(event)
        await process_frame
    if not check(biography.button_pressed and text_visible(choose("Personal career opened", "Личная карьера началась"))
        and text_visible(choose("Booked Home ticket", "Бронь внесена в календарь: Домашний билет")), "The biography did not open by keyboard with the reloaded career records."):
        return
    var history := current_scene.find_child("biography-history", true, false) as Control
    if not check(history != null and history.get_child_count() > 0, "Opening the biography did not build its own records."):
        return
    await process_frame
    diary_scroll.ensure_control_visible(history.get_child(0) as Control)
    if not await capture("career-book-and-biography.png"):
        return
    var advance := find_button(choose("+7 days", "+7 дней"))
    if not check(advance != null, "The weekly advance control is missing."):
        return
    for week in range(12):
        advance.pressed.emit()
        await process_frame
    var opening := choose("Starting savings", "Начальные сбережения")
    if not check(not text_visible(opening), "The recent career register exposed the oldest payment."):
        return
    var older := find_button("career-records-toggle", true)
    if not check(older != null and not older.disabled, "A long career did not expose its older pages."):
        return
    for page in range(8):
        if older.disabled:
            break
        if not await click("career-records-toggle", true):
            return
        older = find_button("career-records-toggle", true)
    if not check(older.disabled and text_visible(opening), "The oldest page lost the career's opening balance."):
        return
    var newer := find_button("career-records-newer", true)
    for page in range(8):
        if newer.disabled:
            break
        if not await click("career-records-newer", true):
            return
        newer = find_button("career-records-newer", true)
    if not check(newer.disabled and not text_visible(opening), "Returning to the latest page failed."):
        return
    var passport := current_scene.find_child("career-passport", true, false) as Control
    var stamp := current_scene.find_child("career-passport-stamp-0", true, false) as Control
    if not check(passport != null and stamp != null and stamp.is_visible_in_tree(), "Attendance failed to produce a passport stamp."):
        return
    diary_scroll.ensure_control_visible(passport)
    await process_frame
    if not await capture("career-passport.png"):
        return
    var particulars := current_scene.find_child("career-identity", true, false) as FoldableContainer
    particulars.folded = false
    await process_frame
    await process_frame
    var citizenship := current_scene.find_child("career-citizenships", true, false) as LineEdit
    citizenship.text = "Argentina; Poland"
    if not await capture_folio("personal-particulars.png", particulars):
        return
    if not await click("career-identity-save", true):
        return
    var album := current_scene.find_child("passport-keepsakes", true, false) as FoldableContainer
    album.folded = false
    await process_frame
    await process_frame
    var caption := current_scene.find_child("passport-scrapbook-caption", true, false) as LineEdit
    caption.text = choose("With the afternoon train.", "На дневной электричке.")
    caption.text_changed.emit(caption.text)
    if not await click("passport-scrapbook-file", true):
        return
    album = current_scene.find_child("passport-keepsakes", true, false) as FoldableContainer
    album.folded = false
    await process_frame
    await process_frame
    if not await capture_folio("personal-collection.png", album):
        return
    var scrapbook_save := await read_pointer_save()
    var personal: Dictionary = scrapbook_save.get("PersonalCareer", {})
    # This route crosses twelve weeks. The first household settlement upgrades
    # the same slot that already contains the identity and the ticket scrapbook.
    var bills: Array = scrapbook_save.get("Transactions", []).filter(func(t): return t.Category == "Personal: Household essentials")
    if not check(scrapbook_save.get("FormatVersion") == 33 and personal.get("FirstHouseholdBill") == "2026-08-03" and bills.size() == 8,
        "Expected eight private settlements in the twelve-week biography."): return
    if not check(personal.get("Identity", {}).get("Citizenships", []) == ["Argentina", "Poland"] \
        and personal.get("Keepsakes", []).size() == 1, "The personal particulars or recorded match scrapbook did not survive saving."):
        return
    print("GODOT CAREER BIOGRAPHY PASS: localized planner, own biography after reload and paginated personal history.")
    root.close_requested.emit()


func archive_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")):
        return
    var next_match := find_button(choose("To next fixture", "К матчу"))
    for round_index in range(30):
        next_match.pressed.emit()
        await process_frame
    var records := current_scene.find_child("archive-records", true, false) as ItemList
    if not check(records != null and records.item_count == 0, "The closed archive did eager layout work while advancing time."):
        return
    if not await click("nav-records", true):
        return
    if not check(records.item_count == 80, "The desktop archive did not cap visible rows."):
        return
    var first := records.get_item_text(0)
    if not await click("archive-next-page", true) or not check(records.get_item_text(0) != first and records.item_count <= 80,
        "An older archive page did not expose a distinct set of records."):
        return
    if not await click("archive-previous-page", true) or not check(records.get_item_text(0) == first, "A newer archive page did not return to the same entry."):
        return
    var search := current_scene.find_child("archive-search", true, false) as LineEdit
    search.text = "CampaignStarted"
    search.text_changed.emit(search.text)
    if not check(records.item_count == 1 and not records.is_item_selectable(0), "The raw implementation type should not be needed when searching."):
        return
    search.text = choose("Campaign started", "Начало кампании")
    search.text_changed.emit(search.text)
    if not check(records.item_count == 1 and records.is_item_selectable(0) and records.get_item_text(0).begins_with("2026"),
        "Searching the whole archive did not find its oldest authorized history."):
        return
    if not await capture("archive-search-history.png"):
        return
    print("GODOT ARCHIVE PAGE PASS: lazy opening, 80-row view, page navigation and search beyond the visible page.")
    root.close_requested.emit()


func audio_accessibility_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")) or not await click("nav-matchday", true):
        return
    if not await click("matchday-book-on-ticket-home-banner", true) or not await click("nav-culture", true):
        return
    var tabs := current_scene.find_child("workshop-tabs", true, false) as TabContainer
    var prepare := current_scene.find_child("chant-prepare", true, false) as Button
    var section := prepare.get_parent() as Control
    tabs.current_tab = tabs.get_tab_idx_from_control(section)
    if OS.get_cmdline_user_args().has("--pair-practice"):
        var motif := current_scene.find_child("chant-motif", true, false) as OptionButton
        var pairs := current_scene.find_child("chant-pairs", true, false) as CheckBox
        var quote := current_scene.find_child("chant-quote", true, false) as Label
        if not check(not pairs.visible, "Ordinary pulse offered a second chorus."): return
        motif.select(1)
        motif.item_selected.emit(1)
        await process_frame
        if not check(pairs.visible and quote.text.contains("45") and quote.text.contains(choose("4 needed", "нужно 4")), "Wrong full rehearsal terms."): return
        if not await click_button(pairs): return
        if not check(quote.text.contains("60") and quote.text.contains(choose("2 needed", "нужно 2")), "Both singers must be quoted before purchase."): return
        if not await capture("chant-pairs.png"): return
    if not await click("chant-prepare", true):
        return
    var mute := current_scene.find_child("chant-mute", true, false) as CheckButton
    if not await click_button(mute) or not await click(choose("To next fixture", "К матчу")):
        return
    var feedback := current_scene.find_child("chant-feedback", true, false) as Label
    var player := current_scene.find_child("ChantAtmospherePlayback", true, false) as AudioStreamPlayer
    var replay := find_button("chant-replay", true)
    if not check(feedback.text.contains(choose("Coordinated", "Слаженно")) and replay.disabled and not player.playing,
        "Muting must leave a readable record and neither play nor enable audio."):
        return
    if not await capture("chant-muted-record.png"):
        return
    var language := current_scene.find_child("interface-language", true, false) as OptionButton
    var different := 0 if russian else 1
    language.select(different)
    language.item_selected.emit(different)
    await process_frame
    await process_frame
    mute = current_scene.find_child("chant-mute", true, false) as CheckButton
    feedback = current_scene.find_child("chant-feedback", true, false) as Label
    replay = find_button("chant-replay", true)
    if not check(mute.button_pressed and replay != null and replay.disabled
        and feedback.text.contains("Coordinated" if russian else "Слаженно"), "Changing language lost the mute or the written outcome."):
        return
    if not await click_button(mute) or not await click("chant-replay", true):
        return
    player = current_scene.find_child("ChantAtmospherePlayback", true, false) as AudioStreamPlayer
    if not check(player.playing, "Replay did not start after unmuting."):
        return
    if not await click_button(mute) or not check(not player.playing, "Muting did not stop the replay."):
        return
    var settings := ConfigFile.new()
    if not check(settings.load("user://interface.cfg") == OK and settings.get_value("atmosphere", "muted", false),
        "The mute preference was not saved."):
        return
    print("GODOT AUDIO ACCESS PASS: real match performance, readable muted record, language rebuild and replay stop.")
    root.close_requested.emit()


func headquarters_fit_out_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")) or not await click("hq-rent-room", true):
        return
    if not await click("hq-fit-out-room", true):
        return
    if not check(text_visible(choose("Fit-out under way", "Идёт обустройство"))
        and text_visible(choose("holds 30 people", "вмещает 30 человек")), "The room must stay open at its original capacity during work."):
        return
    if not await capture("hq-fit-out-under-way.png") or not await click(choose("+7 days", "+7 дней")):
        return
    if not check(text_visible(choose("Fit-out finished", "Обустройство завершено"))
        and text_visible(choose("holds 42 people", "вмещает 42 человека")), "Fit-out did not complete at the higher capacity."):
        return
    var snapshot := await read_pointer_save()
    var projects: Array = snapshot.get("HeadquartersImprovements", [])
    var charges: Array = snapshot.get("HeadquartersCharges", [])
    if not check(snapshot.get("FormatVersion") == 22 and projects.size() == 1 and charges.size() == 4
        and projects[0].get("Cost") == 90 and projects[0].get("IndoorCapacityBonus") == 12,
        "Expected one dated improvement at the saved cost and capacity."):
        return
    if not await click(choose("Load", "Загрузить")) or not await capture("hq-fit-out-complete.png"):
        return
    if not await click("hq-fit-out-record", true):
        return
    var file := current_scene.find_child("archive-selected-detail", true, false) as Label
    if not check(file != null and file.is_visible_in_tree() and file.text.contains("90"),
        "The fit-out did not open its expense record."):
        return
    print("GODOT HEADQUARTERS FIT-OUT PASS: dated work, capacity, payment, reload and archive receipt.")
    root.close_requested.emit()


func headquarters_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")):
        return
    if not await click("hq-rent-room", true):
        return
    if not check(text_visible(choose("Rented room", "Арендованная комната")), "HQ did not show an active tenancy."):
        return
    if not await capture("hq-rented-room.png") or not await click("hq-archive-cabinet", true):
        return
    var archive := current_scene.find_child("archive-search", true, false) as LineEdit
    if not check(archive.is_visible_in_tree() and archive.has_focus(), "The cabinet did not open the group's archive.") \
        or not await click("nav-overview", true) or not await click("hq-banner-shelf", true):
        return
    var workshop := current_scene.find_child("workshop-tabs", true, false) as TabContainer
    if not check(workshop.is_visible_in_tree() and workshop.current_tab == 1, "The shelf did not open the banner inventory.") \
        or not await click("nav-overview", true) or not await click("hq-noticeboard", true):
        return
    var calendar := current_scene.find_child("world-fixture-calendar", true, false) as ItemList
    if not check(calendar != null and calendar.is_visible_in_tree() and calendar.has_focus(),
        "The noticeboard did not focus the fixture calendar."):
        return
    if not await click("nav-overview", true) or not await capture("hq-rented-room.png") \
        or not await click("hq-meeting-table", true):
        return
    var agenda := current_scene.find_child("assembly-agenda-list", true, false) as ItemList
    var governance := current_scene.find_child("assembly-governance-kind", true, false) as OptionButton
    # A quiet meeting opens on its first available motion. The charter is a separate paper.
    var proposal := find_button("assembly-raise-club-funded-materials", true)
    var target: Control = agenda if agenda != null and agenda.is_visible_in_tree() else proposal
    if not check(agenda != null and governance != null and target != null and target.has_focus()
        and root.get_visible_rect().has_point(target.get_global_rect().get_center()),
        "The meeting table did not focus the pending agenda or first available motion."):
        return
    if not await click("nav-overview", true) or not await click("hq-work-bench", true):
        return
    var design := current_scene.find_child("design-name-input", true, false) as LineEdit
    if not check(design != null and design.is_visible_in_tree() and design.has_focus(),
        "The work bench did not open the stand design."):
        return
    if not await click("nav-overview", true) or not await click("hq-travel-map", true):
        return
    var cities := current_scene.find_child("world-atlas-city-directory", true, false) as OptionButton
    var atlas := current_scene.find_child("world-atlas", true, false) as Control
    var next_match := current_scene.find_child("world-atlas-fixture", true, false) as Button
    if not check(atlas != null and atlas.is_visible_in_tree() and cities != null and next_match != null
        and (cities.has_focus() if cities.is_visible_in_tree() else next_match.has_focus()),
        "The travel map did not open the atlas and focus an available route."):
        return
    if not await click("nav-overview", true) or not await click(choose("+7 days", "+7 дней")):
        return
    var snapshot := await read_pointer_save()
    var charges: Array = snapshot.get("HeadquartersCharges", [])
    if not check(charges.size() == 3 and charges[2].get("Amount") == 15 and snapshot.get("FormatVersion") == 19,
        "Expected two initial payments and one weekly charge."):
        return
    if not await click(choose("Load", "Загрузить")):
        return
    if not check(text_visible(choose("Rented room", "Арендованная комната")), "HQ did not restore the leased room."):
        return
    for week in range(3):
        if not await click(choose("+7 days", "+7 дней")):
            return
    if not await click("hq-leave-room", true):
        return
    snapshot = await read_pointer_save()
    var decisions: Array = snapshot.get("HeadquartersDecisions", [])
    if not check(decisions.size() == 2 and text_visible(choose("Informal meeting place", "Неформальное место встреч")),
        "HQ did not release its room after the minimum term."):
        return
    print("GODOT HEADQUARTERS PASS: room links, weekly rent, save reload and deposit refund.")
    root.close_requested.emit()


func fanzine_route() -> void:
    if not await capture("01-launcher.png") or not await click(choose("New campaign", "Новая кампания")):
        return
    if not await click("nav-culture", true):
        return
    var tabs := current_scene.find_child("workshop-tabs", true, false) as TabContainer
    tabs.current_tab = 3
    await process_frame
    var title := current_scene.find_child("fanzine-title", true, false) as LineEdit
    var body := current_scene.find_child("fanzine-text", true, false) as TextEdit
    var print_button := find_button("fanzine-print", true)
    var issue_title := choose("The Rail", "У путей")
    var issue_text := choose("A night on the terrace.", "Вечер на трибуне.")
    if not check(print_button.disabled, "A blank proof could be printed."):
        return
    var byline := current_scene.find_child("fanzine-byline", true, false) as OptionButton
    if not check(byline != null and byline.item_count > 1, "The editor list omitted the publishing group's members."):
        return
    byline.select(1)
    byline.item_selected.emit(1)
    var editor_name := byline.get_item_text(1)
    title.text = issue_title
    title.text_changed.emit(title.text)
    body.insert_text_at_caret(issue_text)
    await process_frame
    await process_frame
    if not check(not print_button.disabled, print_button.tooltip_text):
        return
    for interface_language in [int(not russian), int(russian)]:
        var language := current_scene.find_child("interface-language", true, false) as OptionButton
        language.select(interface_language)
        language.item_selected.emit(interface_language)
        await process_frame
        await process_frame
        tabs = current_scene.find_child("workshop-tabs", true, false) as TabContainer
        title = current_scene.find_child("fanzine-title", true, false) as LineEdit
        body = current_scene.find_child("fanzine-text", true, false) as TextEdit
        if not check(tabs.current_tab == 3 and title.text == issue_title and body.text == issue_text, "Changing language lost the open print proof."):
            return
    if not await click("fanzine-print", true) or not text_visible(issue_text):
        return
    var proof := current_scene.find_child("fanzine-proof", true, false) as Control
    if not check(not proof.is_visible_in_tree() and text_visible(editor_name), "The signed edition did not replace the input form."):
        return
    if not await capture("02-fanzine-issue.png"):
        return
    var save := await read_pointer_save()
    var issues: Array = save.get("FanzineIssues", [])
    if not check(issues.size() == 1 and issues[0].get("Cost") == 30 and issues[0].get("EditorId") != null and save.get("FormatVersion") == 26, "The signed issue was absent from save v26."):
        return
    var terms := current_scene.find_child("fanzine-print-terms",true,false) as Label
    var docket := str(issues[0]["TransactionId"]).replace("-","").left(8).to_upper()
    if not check(terms!=null and terms.text.contains(docket) and terms.text.contains(choose("Next run","Следующая печать")),
        "Missing original print order or press interval."):return
    if not await click("fanzine-edition-archive",true):return
    if not check(find_button("collection-back",true)!=null and current_scene.find_child("collection-page",true,false).is_visible_in_tree(),
        "Publication shortcut highlighted a tab without opening its reading page"):return
    var index := current_scene.find_child("museum-edition-list",true,false) as ItemList
    var query := current_scene.find_child("museum-edition-search",true,false) as LineEdit
    var totals := current_scene.find_child("museum-edition-totals",true,false) as Label
    if not check(query!=null and query.is_visible_in_tree() and index.item_count==1 and totals.text.contains("30"),"Missing publication file or terms"):return
    for key in ["no such copy",issue_text.to_upper(),editor_name,issue_title]:
        query.text = key
        query.text_changed.emit(key)
        await process_frame
        if key=="no such copy":
            if not check(index.item_count==0 and not text_visible(issue_text),"Empty filter retained a previous issue"):return
        elif not check(index.item_count==1 and str(index.get_item_metadata(0))==issues[0]["Id"]["Value"],
            "Wrong publication after search for "+key):return
    if not await capture("03-fanzine-index.png") or not await click("clock-open-week",true):return
    var event_id: Variant = issues[0]["HistoryId"]
    if event_id is Dictionary: event_id = event_id["Value"]
    var publication := current_scene.find_child("week-book-record-"+str(event_id).replace("-",""),true,false) as Control
    if not check(publication!=null and publication.is_visible_in_tree(),"Signed publication is absent from the week book"):return
    if not await click_button(publication.find_children("*","Button",true,false)[0]):return
    if not check(find_button("archive-open-fanzine",true)!=null,"Week book lost original publication receipt"):return
    if not await click(choose("Load", "Загрузить")) or not await click("nav-records", true):
        return
    var search := current_scene.find_child("archive-search", true, false) as LineEdit
    search.text = issue_title
    search.text_changed.emit(search.text)
    await process_frame
    if not await click("archive-open-fanzine", true) or not check(tabs.current_tab == 3 and text_visible(issue_text),
        "The archive did not open the saved issue."):
        return
    if not select_group("Railway Terrace Group"):
        return
    await process_frame
    if not check(not text_visible(issue_text), "Another group could read the issue."):
        return
    print("GODOT FANZINE PASS: printed receipt, archive jump, save reload and group privacy.")
    root.close_requested.emit()


func settings_route() -> void:
    var settings := ProjectSettings.globalize_path("user://presentation.cfg")
    if not check(not FileAccess.file_exists(settings), "The settings test was not isolated."):
        return
    var initial_scale := root.content_scale_factor
    var initial_volume := AudioServer.get_bus_volume_db(0)
    if not await click("presentation-open", true):
        return
    var dialog := current_scene.find_child("presentation-settings", true, false) as ConfirmationDialog
    if not check(dialog != null and dialog.visible, "The start settings dialog did not open."):
        return
    var volume := dialog.find_child("presentation-volume", true, false) as HSlider
    var scale := dialog.find_child("presentation-scale", true, false) as OptionButton
    var room := dialog.find_child("presentation-volume-environment", true, false) as HSlider
    var travel := dialog.find_child("presentation-volume-travel", true, false) as HSlider
    var reduced := dialog.find_child("presentation-reduced-motion", true, false) as CheckButton
    if not check(room != null and travel != null and reduced != null, "Missing independent gains or reduced-motion control."):
        return
    var before_room := AudioServer.get_bus_volume_db(AudioServer.get_bus_index("Environment"))
    room.value = 45
    travel.value = 0
    reduced.button_pressed = true
    volume.value = 25
    scale.select(1)
    dialog.get_cancel_button().pressed.emit()
    await process_frame
    await process_frame
    if not check(not FileAccess.file_exists(settings) and root.content_scale_factor == initial_scale
        and AudioServer.get_bus_volume_db(0) == initial_volume
        and AudioServer.get_bus_volume_db(AudioServer.get_bus_index("Environment")) == before_room, "Cancel altered the active display or sound settings."):
        return
    if not await click("presentation-open", true):
        return
    dialog = current_scene.find_child("presentation-settings", true, false) as ConfirmationDialog
    volume = dialog.find_child("presentation-volume", true, false) as HSlider
    scale = dialog.find_child("presentation-scale", true, false) as OptionButton
    room = dialog.find_child("presentation-volume-environment", true, false) as HSlider
    travel = dialog.find_child("presentation-volume-travel", true, false) as HSlider
    reduced = dialog.find_child("presentation-reduced-motion", true, false) as CheckButton
    room.value = 45
    travel.value = 0
    reduced.button_pressed = true
    volume.value = 25
    scale.select(1)
    if not await capture("presentation-settings.png"):
        return
    dialog.get_ok_button().pressed.emit()
    await process_frame
    await process_frame
    var configuration := ConfigFile.new()
    if not check(configuration.load(settings) == OK and configuration.get_value("presentation", "master_volume") == 25
        and configuration.get_value("presentation", "environment_volume") == 45
        and configuration.get_value("presentation", "reduced_motion") == 1
        and AudioServer.is_bus_mute(AudioServer.get_bus_index("Travel"))
        and not AudioServer.is_bus_mute(AudioServer.get_bus_index("Stadium"))
        and root.content_scale_factor > initial_scale and AudioServer.get_bus_volume_db(0) < initial_volume,
        "Apply did not update and persist the display scale and audio gain."):
        return
    if not await click(choose("New campaign", "Новая кампания")):
        return
    if not await capture("headquarters-larger-interface.png"):
        return
    if not await click("nav-matchday", true) or not await click("presentation-open", true):
        return
    dialog = current_scene.find_child("presentation-settings", true, false) as ConfirmationDialog
    volume = dialog.find_child("presentation-volume", true, false) as HSlider
    scale = dialog.find_child("presentation-scale", true, false) as OptionButton
    if not check(volume.value == 25 and scale.selected == 1, "The campaign dialog lost the selected settings."):
        return
    print("GODOT SETTINGS PASS: cancel, stored sound and scale, and navigable enlarged campaign.")
    root.close_requested.emit()

# Capture displayed controls on a reproducible campaign; this route never touches a player's slots.
func design_review() -> void:
    for path in ["res://fonts/IBMPlexSans.ttf", "res://fonts/RobotoCondensed.ttf"]:
        var font := load(path) as Font
        for character in "ЁёЙйЩщ0123456789−":
            if not check(font != null and font.has_char(character.unicode_at(0)), "Missing character %s in %s" % [character, path]):
                return
    var require_art := OS.get_cmdline_user_args().has("--require-kit-visuals")
    if require_art:
        var cover := current_scene.find_child("start-kit-terrace", true, false) as TextureRect
        var mark := current_scene.find_child("start-kit-wordmark", true, false) as TextureRect
        if not check(cover != null and cover.texture is AtlasTexture and mark != null and mark.texture is ImageTexture,
            "The reviewed menu photograph and wordmark must be mounted."):
            return
    var seed := current_scene.find_child("start-seed", true, false) as LineEdit
    seed.text = "2026"
    if not await capture("00-launcher.png") or not await click(choose("New campaign", "Новая кампания")):
        return
    var system := current_scene.find_child("campaign-system", true, false) as Control
    if not check(system != null and not system.is_visible_in_tree(), "Preferences expanded at launch"): return
    if not await click("campaign-tools", true): return
    if not check(system.is_visible_in_tree() and root.gui_get_focus_owner() == system.find_child("interface-language", true, false),
        "System controls did not open with focus on language"): return
    for down in [true, false]:
        var esc := InputEventKey.new()
        esc.keycode = KEY_ESCAPE
        esc.pressed = down
        root.push_input(esc)
        await process_frame
    if not check(not system.is_visible_in_tree() and root.gui_get_focus_owner() == find_button("campaign-tools", true),
        "Escape failed to return focus to the preferences switch"): return
    if not await capture("01-headquarters.png"):
        return
    if require_art:
        var stage := current_scene.find_child("hq-room-environment", true, false)
        var room := current_scene.find_child("hq-room-photograph", true, false) as TextureRect
        var basement := OS.get_environment("TERRACE_DEV_LIBRARY").path_join("phase5/05_ENVIRONMENT_ASSETS/01-basement.png")
        if not check(stage != null and stage.get_meta("source") == "local-library" and room != null and room.texture != null,
            "The informal HQ must show the staged meeting room."):
            return
        if FileAccess.file_exists(basement):
            var reference := Image.load_from_file(basement)
            if not check(reference != null and room.texture.get_image().get_data() == reference.get_data(),
                "The informal HQ must use the Phase 5 basement plate."):
                return
        elif not check(room.texture is AtlasTexture, "Missing informal HQ atlas fallback."):
            return
    var save := await read_pointer_save()
    if not check(save.get("CurrentDate") == "2026-07-01" and not save.get("Organizations", []).is_empty(), "Missing comparison campaign."):
        return
    var finances := {}
    for group in save.Organizations:
        finances[group.Name] = group.Cash
    print("DESIGN COMPARISON ", JSON.stringify([save.CurrentDate, save.SelectedOrganizationId, finances, save.Fixtures.size()]))
    if not OS.get_cmdline_user_args().has("--room-only"):
        for page in [
            ["nav-group", "02-assembly"], ["nav-culture", "03-workshop"],
            ["nav-matchday", "04-matchday"], ["nav-records", "05-cashbook"],
            ["nav-relationships", "06-relationships"], ["nav-world", "07-world"],
            ["nav-museum", "08-museum"], ["nav-overview", "09-return"]]:
            if not await click(page[0], true) or not await capture(page[1] + ".png"):
                return
    print("GODOT DESIGN REVIEW PASS")
    root.close_requested.emit()

func page_print(id: String) -> bool:
    await process_frame
    await process_frame
    return await capture(id + ".png")

func review_away_fares() -> bool:
    var before := await read_pointer_save()
    if before.is_empty() or not await click("travel-preview-away-charter", true): return false
    var fares := current_scene.find_child("travel-fare-book", true, false) as Control
    var party := current_scene.find_child("travel-party-forecast", true, false) as Label
    var warning := current_scene.find_child("travel-fare-warning", true, false) as Label
    var date := current_scene.find_child("travel-booking-date", true, false) as Label
    if not check(fares != null and fares.get_meta("option") == "away-charter" and party != null
        and party.text.contains(choose("Karimova","Каримова")) and party.text.contains(choose("Orlov","Орлов"))
        and warning != null and warning.is_visible_in_tree() and warning.text.contains("190")
        and date != null and date.text.contains("620"), "Charter projection, fare difference or balance incorrect"): return false
    var scroll := current_scene.find_child("campaign-scroll", true, false) as ScrollContainer
    var cash := current_scene.find_child("travel-cash", true, false) as Label
    if not check(cash != null and cash.get_line_count() == 1, "The group balance wrapped vertically"): return false
    var review := find_button("travel-focus-fare", true)
    var coach := find_button("travel-preview-away-charter", true)
    var train := find_button("travel-preview-away-rail", true)
    if not check(review != null and coach != null and coach.button_pressed and train != null
        and not train.button_pressed, "No explicit charter selection or review action"): return false
    var departure := current_scene.find_child("travel-dispatch-print", true, false) as Control
    var guest_end := current_scene.find_child("travel-ground-estimate", true, false) as Label
    if not check(guest_end != null and "280" in guest_end.text and guest_end.get_meta("option") == "away-charter",
        "Guest end still shows another projected party"): return false
    if not check("280" in review.text and choose("coach", "автобус") in review.text.to_lower() and departure != null
        and departure.get_meta("transport") == "away-charter", "The selected coach was lost on the travel stub or review action"): return false
    scroll.scroll_vertical = 0
    if not await page_print("06a-charter"): return false
    var bounds := scroll.get_global_rect()
    var fields := ["price", "unit", "balance", "count", "seats"]
    var expected := {"away-rail": ["90", "≈ 45", "810", "2 / 2", "3"], "away-charter": ["280", "≈ 140", "620", "2 / 2", "8"]}
    for mode in expected:
        for i in fields.size():
            var id := "travel-%s-%s" % [fields[i], mode]
            var value := fares.find_child(id, true, false) as Label
            if not check(value != null and value.is_visible_in_tree() and value.text == expected[mode][i] + (choose("\u00a0CU","\u00a0ед.") if i<3 else "")
                and bounds.encloses(value.get_global_rect()), "Fare missing, wrong or below the fold: " + id): return false
    for field in [review, coach, train, cash, date, warning, party]:
        if not check(bounds.encloses(field.get_global_rect()), "Fare control below the fold: " + str(field.name)): return false
    var past := current_scene.find_child("fixture-meeting-line", true, false) as Control
    if not check(past != null and past.size.y < 85 and (past.get_child(0) as Label).get_line_count() == 1,
        "Previous score or its heading is vertically stretched"): return false
    if OS.get_cmdline_user_args().has("--fare-sheet"):
        scroll.scroll_vertical = int(scroll.get_v_scroll_bar().max_value)
        if not await page_print("06b-away-end"): return false
        scroll.scroll_vertical = 0
        await process_frame
    if not await click("travel-preview-away-rail", true): return false
    if not check(train.button_pressed and not coach.button_pressed and fares.get_meta("option") == "away-rail" and date.text.contains("810")
        and not warning.is_visible_in_tree() and "90" in review.text and choose("train", "поезд") in review.text.to_lower()
        and departure.get_meta("transport") == "away-rail", "Rail projection did not replace charter figures"): return false
    if not await click("travel-focus-fare", true): return false
    var target := find_button("matchday-book-in-details-away-rail", true)
    if not check(target != null and root.gui_get_focus_owner() == target, "Wrong booking action after fare review"): return false
    var after := await read_pointer_save()
    return check(not after.is_empty() and after["MatchdayPlans"] == before["MatchdayPlans"]
        and after["Transactions"] == before["Transactions"] and after["CurrentDate"] == before["CurrentDate"],
        "Reviewing fares changed attendance, payments or the campaign date")

func programme_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")): return
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
        await process_frame
    if not await page_print("01-room") or not await click("hq-cash-proof", true): return
    if not check(find_button("read-audit", true).button_pressed, "Rent projection missed the budget"): return
    if not await click("nav-museum", true) or not await click("read-visits", true): return
    if not await page_print("02-first") or not await click("album-plan-", true, true): return
    if not await click("match-programme", true) or not await page_print("03-options"): return
    var quote := current_scene.find_child("programme-offers", true, false) as Control
    if not check(quote != null and quote.get_meta("available") == 1 and quote.find_child("programme-order",true,false) != null,
        "Expected a single order instead of a comparison"): return
    for field in ["cash","cost","balance"]:
        var number := quote.find_child("programme-" + field, true, false) as Label
        if not check(number != null and number.text == {"cash":"1000","cost":"−80","balance":"920"}[field]+choose("\u00a0CU","\u00a0ед."),
            "Home banner quote has the wrong " + field): return
    if not await click("match-programme", true): return
    if not await click("matchday-book-on-ticket-home-banner", true): return
    if not await click("nav-culture", true): return
    var tabs := current_scene.find_child("workshop-tabs", true, false) as TabContainer
    var prepare := current_scene.find_child("chant-prepare", true, false) as Button
    tabs.current_tab = tabs.get_tab_idx_from_control(prepare.get_parent() as Control)
    if not await click("chant-prepare", true) or not await click("nav-matchday", true): return
    if not await click(choose("To next fixture", "К матчу")): return
    var stand := current_scene.find_child("matchday-stand-stage", true, false) as Control
    if stand != null:
        if not check(int(stand.get_meta("recorded_voices", 0)) > 0, "Home stand missed the chant"): return
        if not check(stand.get_meta("banner_order", false), "Paid home banner missing from the attended stand"): return
        if not await click("matchday-replay", true): return
        if not check(stand.get_meta("playing", false), "Stand did not replay the performance"): return
        if not await page_print("04-chant"): return
        if OS.get_cmdline_user_args().has("--verify-motion"):
            for setting in [true, false]:
                if not await click("presentation-open", true): return
                var dialog := current_scene.find_child("presentation-settings", true, false) as ConfirmationDialog
                var reduce := dialog.find_child("presentation-reduced-motion", true, false) as CheckButton
                reduce.button_pressed = setting
                dialog.get_ok_button().pressed.emit()
                await process_frame
                await process_frame
                var replay := find_button("matchday-replay", true)
                if not check(replay != null and replay.disabled == setting, "Motion preference did not reach stand"): return
    if not await click("match-programme", true) or not await page_print("04-home"): return
    var rehearsal := find_button("programme-rehearsal", true)
    var banner := find_button("programme-receipt", true)
    var total := current_scene.find_child("matchday-net-paid", true, false) as Label
    if not check(rehearsal != null and banner != null and "−80" in banner.text and "−20" in rehearsal.text
        and banner.get_meta("transaction") != rehearsal.get_meta("transaction") and total != null and total.text == "100"+choose("\u00a0CU","\u00a0ед."),
        "Banner and rehearsal must be two distinct receipts on one 100 ticket"): return
    var back_to_room := find_button("programme-return", true)
    if not check(back_to_room != null and back_to_room.size.x > 60 and back_to_room.size.y < 70,
        "Collapsed HQ return in the report footer"): return
    var stub := find_button("programme-visit", true)
    if not check(stub != null, "Attended home match has no stamp"): return
    var fixture := str(stub.get_meta("fixture_id"))
    var rehearsal_id := str(rehearsal.get_meta("transaction"))
    if not await click("programme-rehearsal", true): return
    var statement := current_scene.find_child("cashbook-receipt", true, false) as Control
    if not check(statement != null and statement.get_meta("transaction_id") == rehearsal_id,
        "Rehearsal link opened a different receipt"): return
    if not await click("ledger-open-paid-fixture", true) or not await click("match-programme", true): return
    if not check(str(find_button("programme-visit", true).get_meta("fixture_id")) == fixture,
        "Rehearsal receipt lost the home game"): return
    if not await click("programme-visit", true) or not await page_print("05-album"): return
    var match_link := find_button("album-open-match", true)
    if not check(match_link != null and str(match_link.get_meta("fixture_id")) == fixture, "Album changed fixture"): return
    if not await click("album-open-match", true): return
    if not await click(choose("24 Jul", "24 июля"), false, true): return
    if not await review_away_fares(): return
    if not await click("match-programme", true) or not await page_print("06-away"): return
    if not await click("programme-options", true) or not await click("matchday-book-in-details-away-rail", true): return
    if not await click("nav-overview", true) or not await click("nav-matchday", true): return
    if not await click(choose("24 Jul", "24 июля"), false, true): return
    if not await click("match-programme", true) or not await page_print("07-rail"): return
    if not check(find_button("programme-visit", true) == null, "A reservation was incorrectly stamped"): return
    if not await click(choose("To next fixture", "К матчу")) or not await click("match-programme", true): return
    if OS.get_cmdline_user_args().has("--inspect-ends"):
        if not await click("match-programme", true) or not await click("travel-open-end",true): return
        await process_frame
        await process_frame
        var visiting := current_scene.find_child("matchday-stand-stage",true,false) as Control
        var light := current_scene.find_child("matchday-light",true,false) as OptionButton
        if not check(visiting != null and visiting.is_visible_in_tree() and light != null and
                visiting.get_meta("visiting_view",false) and visiting.get_meta("known_group",-1) == 2,
                "Visitor replay did not use the paid trip outcome"): return
        var before := await read_pointer_save()
        for value in [0,1,2,3,4,5]:
            light.select(value)
            light.item_selected.emit(value)
            (current_scene.find_child("campaign-scroll",true,false) as ScrollContainer).ensure_control_visible(visiting)
            if not await page_print("08-visitor-"+str(value)): return
            if not check(visiting.get_meta("weather_study",-1)==value and visiting.get_meta("known_group",-1)==2,
                    "Light study changed the group"): return
        if not await click("matchday-replay",true): return
        var after := await read_pointer_save()
        if not check(not before.is_empty() and after == before,"Inspection modified the campaign"): return
        if not await click("match-programme",true): return
    if not await page_print("08-full-time") or not await click("programme-return", true): return
    if not await page_print("09-return") or not await click("hq-visit-", true, true): return
    if not await page_print("10-visits"): return
    if OS.get_cmdline_user_args().has("--album-search"):
        if not await click("album-find",true):return
        var search:=current_scene.find_child("album-query",true,false) as LineEdit
        var venue:=current_scene.find_child("album-venue",true,false) as OptionButton
        var items:=current_scene.find_child("album-index",true,false) as ItemList
        if not check(search and venue and venue.item_count==3 and items.item_count==2,"Missing ground index"):return
        var idx:=0
        for i in range(1,venue.item_count):
            if venue.get_item_metadata(i)=="White Borough Oval":idx=i
        if not check(idx>0 and venue.get_item_text(idx)==choose("White Borough Oval","Овал Белой слободы"),"Wrong caption or archive key"):return
        venue.select(idx)
        venue.item_selected.emit(idx)
        if not check(items.item_count==1 and find_button("album-open-match",true).get_meta("fixture_id")!=fixture,"Wrong stadium"):return
        venue.select(0)
        venue.item_selected.emit(0)
        for word in ["White Borough Oval",choose("White Borough Oval","Овал Белой слободы")]:
            search.text=word
            search.text_changed.emit(word)
            if not check(items.item_count==1,"Missing ground match "+word):return
        search.clear()
        search.text_changed.emit("")
        if not await click("album-find",true) or not check(items.item_count==2,"Lost home visit"):return
    var filter := find_button("album-away", true)
    var visits := current_scene.find_child("album-index", true, false) as ItemList
    if not check(filter != null and visits != null and visits.item_count == 2, "Visit filter missing from the album"): return
    for ink in ["font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color"]:
        if not check(filter.get_theme_color(ink).get_luminance() > 0.5, "Dark filter text on the album's graphite switch: " + ink): return
    if not await click("album-away", true): return
    if not check(filter.button_pressed and visits.item_count == 1, "Away filter did not isolate the away ticket"): return
    if not await page_print("10-away-only"): return
    var away_fixture := str(find_button("album-open-match", true).get_meta("fixture_id"))
    if not await click("album-open-match", true) or not await click("match-programme", true): return
    if not await click("programme-visit", true): return
    filter = find_button("album-away", true)
    visits = current_scene.find_child("album-index", true, false) as ItemList
    if not check(filter.button_pressed and visits.item_count == 1
        and str(find_button("album-open-match", true).get_meta("fixture_id")) == away_fixture,
        "Back from the away report lost the filter or the chosen ticket"): return
    if not await click("album-away", true): return
    if not check(not filter.button_pressed and visits.item_count == 2, "Album did not restore both tickets"): return
    var stickers := current_scene.find_child("album-stickers", true, false).find_children("visit-sticker-*", "Button", true, false)
    if not check(stickers.size() == 2, "Two visited grounds did not yield two stickers"): return
    if not await click_button(stickers[1]): return
    if not check(str(find_button("album-open-match", true).get_meta("fixture_id")) == fixture, "Wrong first visit under home sticker"): return
    if not await click_button(stickers[0]) or not await click("album-open-match", true): return
    if not await click("match-programme", true) or not await click("programme-receipt", true): return
    if not await page_print("11-receipt"): return
    var paid_id := str(statement.get_meta("transaction_id"))
    var postings := current_scene.find_child("cashbook-movements", true, false) as ItemList
    if not check(postings.get_selected_items().size() == 1, "Missing rail posting selection"): return
    var index := postings.get_selected_items()[0]
    if not check(str(postings.get_item_metadata(index)) == paid_id and "−90" in postings.get_item_text(index),
        "Receipt ID or amount differs from selected rail movement"): return
    if not await click("ledger-open-paid-fixture", true): return
    var when := current_scene.find_child("matchday-fixture-date", true, false) as Control
    if not check(when.get_meta("fixture_date","") == "2026-07-24", "Receipt opened the wrong away game"): return
    if not await click("match-programme", true) or not await click("programme-receipt", true): return
    if not check(str(statement.get_meta("transaction_id")) == paid_id and postings.get_selected_items()[0] == index,
        "Returning to the book opened a different payment"): return
    if not await click("read-comparison", true): return
    if russian:
        var descriptions := current_scene.find_children("period-entry-*", "Button", true, false)
        if not check(descriptions.any(func(item): return "Репетиция заряда" in item.text), "Chant charge not localized"): return
    if not await page_print("12-book"): return
    if not await click("period-entry-", true, true): return
    if not check(find_button("read-receipts", true).button_pressed, "Ledger did not return to selected posting"): return
    print("GODOT MATCH JOURNEY PASS")
    root.close_requested.emit()

func desk_pointer_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")): return
    for route in [
        ["group", "council-back", ["read-constitution", "read-admissions", "read-branches", "read-leadership"]],
        ["relationships", "evidence-back", ["read-iceberg", "read-dossier", "read-chronicle", "read-internal"]],
        ["culture", "workshop-back", ["read-bench", "read-programme", "read-ranking"]],
        ["records", "accounts-back", ["read-receipts", "cash-go-budget", "read-newspaper", "news-open-index"]],
        ["museum", "collection-back", ["museum-tab-register", "museum-tab-display"]],
        ["world", "world-back-map", ["world-open-week", "world-open-grounds"]]
    ]:
        if not await click("nav-" + route[0], true): return
        for action in route[2]:
            if not await click(action, true): return
            var selected: String = {"cash-go-budget": "read-audit", "news-open-index": "read-archive"}.get(action, action)
            var link := find_button(selected, true)
            if not check(link != null and link.button_pressed, "Pointer did not open " + selected): return
        if not await click(route[1], true): return
        if not check(find_button(route[1], true) == null, "Pointer did not close " + route[0]): return
    print("GODOT DESK POINTER PASS")
    root.close_requested.emit()

func week_paper_route() -> void:
    if not await click(choose("New campaign", "Новая кампания")):
        return
    if not await click("nav-world", true):
        return
    var book := current_scene.find_child("dated-calendar", true, false) as FoldableContainer
    if not check(book != null and book.is_visible_in_tree(), "Missing group week book."):
        return
    book.folded = false
    book.folding_changed.emit(false)
    await process_frame
    var rows := book.find_child("week-book-records", true, false) as VBoxContainer
    if not check(rows != null and rows.get_child_count() > 0, "Empty calendar rendering."):
        return
    var next_week := find_button(choose("Next week", "Следующая неделя"))
    if not await click_button(next_week) or not await click(choose("Previous week", "Предыдущая неделя")):
        return
    var scroll := current_scene.find_child("campaign-scroll", true, false) as ScrollContainer
    scroll.scroll_vertical += roundi(book.global_position.y - scroll.global_position.y)
    await process_frame
    if not await capture("weekly-agenda.png"):
        return
    if not await click("nav-records", true):
        return
    var journal := current_scene.find_child("news-desk", true, false) as FoldableContainer
    if not check(journal != null and journal.is_visible_in_tree(), "No newspaper in records."):
        return
    journal.folded = false
    journal.folding_changed.emit(false)
    await process_frame
    await process_frame
    var headline := find_button("news-record-", true, true)
    if not check(headline != null and not headline.text.is_empty(), "No dated public headline."):
        return
    headline.grab_focus()
    await process_frame
    if not await capture("supporter-newspaper.png") or not await click_button(headline):
        return
    var chosen := current_scene.find_child("archive-selected-detail", true, false) as Label
    if not check(chosen != null and chosen.is_visible_in_tree() and not chosen.text.is_empty(), "The newspaper failed to open its source."):
        return
    var date := current_scene.find_child("archive-selected-date", true, false) as Label
    if not check(date != null and date.get_line_count() == 1 and date.size.x > date.size.y * 2,
        "An archive date wrapped one character per line."):
        return
    if not await click("archive-open-news-desk",true):return
    var clipping := current_scene.find_child("news-edition",true,false)
    if not check(clipping.find_children("news-record-*","Button",true,false).size()==1
        and not clipping.find_child("news-other-stands",true,false),"Archived clipping mixed with current news"):return
    if not check(root.get_visible_rect().has_point(clipping.find_child("news-record-*",true,false).get_global_rect().get_center()),
        "Archive shortcut left the requested headline below the viewport"):return
    if not await capture("archived-clipping.png") or not await click("news-return-to-current",true):return
    if not check(clipping.find_child("news-other-stands",true,false)!=null,"Current edition not restored"):return
    print("GODOT WEEK AND PAPER PASS")
    root.close_requested.emit()
