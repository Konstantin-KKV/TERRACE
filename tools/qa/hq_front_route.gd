extends SceneTree

var failed := false

func _initialize() -> void:
    run.call_deferred()

func expect(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func settle() -> void:
    for frame in 5:
        await process_frame

func click(id: String) -> bool:
    var button := named(id) as Button
    if not expect(button != null and button.is_visible_in_tree() and not button.disabled, "No button " + id):
        return false
    var centre := button.get_global_rect().get_center()
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.position = centre
        event.global_position = centre
        event.button_index = MOUSE_BUTTON_LEFT
        event.pressed = down
        root.push_input(event, true)
    await settle()
    return true

func activate(id: String) -> bool:
    var button := named(id) as Button
    if not expect(button != null and button.is_visible_in_tree() and not button.disabled, "No action " + id):
        return false
    button.grab_focus()
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    await settle()
    return true

# Read the same till, charge and remainder that the room ledger prints. No charge is made here.
func check_cover_quote() -> bool:
    var lease := named("hq-lease-proof")
    var cover := named("front-room") as Button
    var photo := named("hq-front-plate") as TextureRect
    if not expect(lease != null and cover != null and photo != null and photo.texture != null, "Room cover is incomplete"):
        return false
    if not expect(lease.get_child_count() > 0 and lease.get_child(0) is Label and named("hq-cash") is Label,
            "The rent calculation or cash figure is missing"): return false
    var proof := (lease.get_child(0) as Label).text.split(" − ")
    if not expect(proof.size() == 2, "Missing rent subtraction"): return false
    var amounts := proof[1].split(" = ")
    var cash := (named("hq-cash") as Label).text
    return expect(amounts.size() == 2 and proof[0].ends_with(cash) and amounts[0].to_int() > 0
        and cash.to_int() - amounts[0].to_int() == amounts[1].to_int()
        and cover.tooltip_text.contains(amounts[0]) and cover.tooltip_text.contains(amounts[1]),
        "Cover and room do not quote the same payment: " + cover.tooltip_text)

func check_keepsakes() -> bool:
    if not check_cover_quote(): return false
    var before := (named("hq-cash") as Label).text.to_int()
    var initial := named("front-keepsake") as Button
    if not expect(initial != null and initial.is_visible_in_tree(), "Missing group profile on a new cover"): return false
    var byline := initial.tooltip_text
    if not await activate("front-keepsake"): return false
    var profile := named("assembly-member-profile") as Label
    if not expect(profile != null and profile.is_visible_in_tree() and byline.contains(profile.text.get_slice(" | ", 0)),
            "Cover did not select the named member: " + byline): return false
    if not await click("nav-overview") or not await click("front-editor"): return false
    var title := named("fanzine-title") as LineEdit
    var copy := named("fanzine-text") as TextEdit
    var issue := "North Bank No. 1"
    var story := "The first train from the North Bank."
    if not expect(title != null and copy != null and title.is_visible_in_tree(), "Cannot write a keepsake"): return false
    title.text = issue
    title.text_changed.emit(issue)
    copy.text = story
    copy.text_changed.emit()
    var signature := named("fanzine-byline") as OptionButton
    if not expect(signature != null and signature.item_count > 1, "Missing a member byline"): return false
    signature.select(1)
    signature.item_selected.emit(1)
    var quoted := (named("fanzine-print") as Button).text.rsplit(" ", false, 1)[-1].to_int()
    if not expect(quoted > 0, "The printer did not quote a cost"): return false
    if not await activate("fanzine-print") or not await click("nav-overview"): return false
    var after := (named("hq-cash") as Label).text
    if not expect(after.to_int() == before - quoted, "The till does not match the print order"): return false
    var pinned := named("front-keepsake") as Button
    if not check_cover_quote() or not expect(pinned != null and pinned.tooltip_text.contains(issue),
            "The printed issue did not replace the first-day profile"): return false
    if not await click("front-keepsake"): return false
    var reader := named("fanzine-issue-detail") as Label
    if not expect(reader != null and reader.is_visible_in_tree() and reader.text.contains(story),
            "The keepsake did not open the printed story"): return false
    if not await click("nav-overview"): return false
    return expect((named("hq-cash") as Label).text == after, "Reading the pinned issue charged the till again")

func capture(id: String) -> void:
    var directory := OS.get_environment("TERRACE_CAPTURE_DIR")
    if directory.is_empty() or DisplayServer.get_name() == "headless":
        return
    RenderingServer.force_draw(false)
    expect(root.get_texture().get_image().save_png(directory.path_join(id + ".png")) == OK, "Capture failed")

func run() -> void:
    var isolated := "terrace-front-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not expect(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == isolated, "Unsafe test folder"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
    await settle()
    var cash := (named("hq-cash") as Label).text
    var compare := OS.get_cmdline_user_args().has("--hq-compare")
    var layouts := ["Club", "Press", "Match"] if compare else ["Club"]
    expect((named("front-Club") != null) == compare, "Unexpected design selector")
    for layout in layouts:
        if layout != "Club" and not await click("front-" + layout):
            break
        var unique := {"Club":"front-room", "Press":"front-roster", "Match":"front-compare"}
        if not expect(named(unique[layout]) != null, "Wrong layout " + layout):
            break
        var viewport := named("campaign-scroll").get_global_rect().grow(1)
        var page := named("hq-front")
        if not expect(page != null and viewport.encloses(page.get_global_rect()), "Front outside viewport " + layout):
            break
        var buttons: Array[Rect2] = []
        for child in page.get_children():
            if child is Button:
                var rect: Rect2 = child.get_global_rect()
                expect(viewport.encloses(rect) and child.focus_mode == Control.FOCUS_ALL, "Inaccessible " + child.name)
                for previous in buttons:
                    expect(not previous.intersects(rect.grow(-1)), "Overlapping " + child.name)
                buttons.append(rect)
        capture(layout)
        if not await click("front-quote1"):
            break
        var choice := root.gui_get_focus_owner() as Button
        expect(choice != null and choice.name.begins_with("hq-choice-") and choice.button_pressed, "No journal selection")
        capture(layout + "-journal")
        expect(viewport.has_point(named("hq-journal").global_position), "Journal not aligned " + str(named("hq-journal").global_position) + " / " + str(viewport))
        expect((named("hq-cash") as Label).text == cash, "Opening a quote charged cash")
        if not await click("nav-overview"):
            break
    if not failed and compare:
        named("front-Club").grab_focus()
        for down in [true, false]:
            var key := InputEventKey.new()
            key.keycode = KEY_ENTER
            key.pressed = down
            root.push_input(key, true)
        await settle()
        expect(named("front-room") != null, "Keyboard did not switch back to the club")
    if not failed and not compare:
        if not await click("front-journal") or not await click("hq-return-cover"):
            quit(1)
            return
        expect((named("campaign-scroll") as ScrollContainer).scroll_vertical == 0, "Return to cover")
        var pages := {"editor":"fanzine-proof", "archive":"archive-desk", "paper":"news-masthead",
            "match":"matchday-ticket-paper", "away":"travel-departure-board"}
        for destination in pages:
            if not await click("front-" + destination):
                break
            var page := named(pages[destination])
            expect(page != null and page.is_visible_in_tree(), "Missing page " + destination)
            capture(destination)
            if destination == "paper":
                var poster := current_scene.find_child("news-fixture-*", true, false) as Button
                if not expect(poster != null, "Paper has no fixtures") or not await click(str(poster.name)):
                    break
                expect((named("nav-matchday") as Button).button_pressed, "Paper did not open matchday")
            if destination in ["match", "away"]:
                var link := named("ticket-compare") as Button
                if not expect(link != null, "Missing comparison link"):
                    break
                var scroller := named("campaign-scroll") as ScrollContainer
                scroller.ensure_control_visible(link)
                await settle()
                if not await click(str(link.name)):
                    break
                var focus := root.gui_get_focus_owner()
                expect(focus != null and focus.name.begins_with("hq-choice-"), "No comparison focus")
                expect(focus != null and scroller.get_global_rect().has_point(focus.get_global_rect().get_center()), "Offscreen comparison")
                expect((named("hq-cash") as Label).text == cash, "Comparing a fixture spent money")
                capture(destination + "-compare")
            if not await click("nav-overview"):
                break
    if not failed:
        for destination in ["contacts", "match", "atlas", "workshop", "cash", "council"]:
            var tab := {"contacts":"relationships", "match":"matchday", "atlas":"world",
                "workshop":"culture", "cash":"records", "council":"group"}
            if not await click("front-" + destination):
                break
            expect((named("nav-" + tab[destination]) as Button).button_pressed, "Wrong destination " + destination)
            if not await click("nav-overview"):
                break
    if not failed and not compare and not await check_keepsakes():
        quit(1)
        return
    if not failed and not compare and await click("front-paper"):
        var first := current_scene.find_child("news-fixture-*", true, false) as Button
        if expect(first != null, "Missing first fixture"):
            var original := str(first.name)
            var day := (named("news-date") as Label).text
            if await click("campaign-advance-fixture"):
                expect(day != (named("news-date") as Label).text, "Stale newspaper date")
                expect(named(original) == null, "Played fixture still in the paper")
                expect(current_scene.find_child("news-fixture-*", true, false) != null, "No upcoming matches")
                capture("paper-later")
    if not failed:
        print("GODOT HQ FRONT PASS")
    quit(1 if failed else 0)
