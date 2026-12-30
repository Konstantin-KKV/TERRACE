extends SceneTree
# Live first-accession choices, unpaid drafts and one earned event souvenir.

var ru: bool
var shot_dir: String
var slot: String

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> void:
    printerr("Museum gallery: " + reason)
    quit(1)

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func accession_source() -> String:
    var mount := named("museum-event-study")
    if mount and mount.is_visible_in_tree():
        for caption in mount.get_children():
            if caption.has_meta("source_event"):
                return str(caption.get_meta("source_event"))
    return ""

func button(en: String, translated: String) -> Button:
    for control in current_scene.find_children("*", "Button", true, false):
        if control.text == (translated if ru else en) and control.is_visible_in_tree():
            return control
    return null

func press(action: Button) -> bool:
    if action == null or not action.is_visible_in_tree() or action.disabled:
        fail("Missing or unavailable button " + str(action) + " at " + str(get_stack()))
        return false
    action.grab_focus()
    await process_frame
    var activated := [false]
    action.pressed.connect(func(): activated[0] = true, CONNECT_ONE_SHOT)
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    for frame in 3: await process_frame
    if not activated[0]: fail("Keyboard did not activate " + str(action))
    return activated[0]

func snap(id: String) -> bool:
    if DisplayServer.get_name() == "headless": return true
    var turn := named("paper-curl")
    for frame in 90:
        if turn == null or not turn.is_visible_in_tree(): break
        await process_frame
    if not shot_dir.is_empty():
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(shot_dir.path_join(id + ".png")) != OK:
            fail("Cannot capture " + id)
            return false
    return true

func empty_case(id: String) -> bool:
    if not await snap(id): return false
    var scroll := named("campaign-scroll") as ScrollContainer
    var workspace := root.get_visible_rect().intersection(scroll.get_global_rect())
    if (named("museum-list") as ItemList).item_count or named("museum-record").is_visible_in_tree():
        fail("An unmade item was filed as an accession.")
        return false
    for kind in ["programme","cloth"]:
        var entry:=named("museum-"+kind+"-study")
        var study:Control=entry.get_child(0) if entry else null
        if not study or study.get_meta("booked",true) or study.get_meta("study","")!=kind or study.accessibility_name.is_empty():
            fail("A first object needs an unbooked study and a real source")
            return false
    for target in ["museum-first-banner", "museum-first-event"]:
        var action := named(target) as Button
        if not action or action.disabled or not action.is_visible_in_tree():
            fail("A valid first object is missing on " + id)
            return false
        if DisplayServer.get_name() != "headless" and (scroll.scroll_vertical != 0 or not workspace.encloses(action.get_global_rect())):
            fail("%s on %s is outside %s at %s, scroll %d" % [target, id, workspace, action.get_global_rect(), scroll.scroll_vertical])
            return false
    return true

func inventory() -> Array:
    if not await press(button("Save", "Сохранить")): return []
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(slot))
    if not data is Dictionary or not data.has("Organizations") or not data.has("CommunityEvents") or not data.has("Banners"):
        fail("Invalid campaign slot")
        return []
    for group in data.Organizations:
        if group.Id == data.SelectedOrganizationId:
            return [group.Cash, data.Banners.size(), data.CommunityEvents.size(),
                data.get("RestrictedFunds", []), data.get("Collectibles", [])]
    fail("Missing museum owner")
    return []

func run() -> void:
    var args := OS.get_cmdline_user_args()
    ru = args.has("--language=ru")
    shot_dir = OS.get_environment("TERRACE_CAPTURE_DIR")
    var isolated := "terrace-gallery-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    slot = ProjectSettings.globalize_path("user://campaign-save.json")
    if slot.get_base_dir().get_file() != isolated or FileAccess.file_exists(slot):
        fail("Unsafe museum test directory."); return
    if args.has("--large-ui"):
        DirAccess.make_dir_recursive_absolute(slot.get_base_dir())
        var config := ConfigFile.new()
        config.set_value("presentation", "interface_scale", "larger")
        if config.save("user://presentation.cfg") != OK:
            fail("Could not configure the isolated presentation."); return
        change_scene_to_file("res://StartScene.tscn")
        await scene_changed
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    await process_frame
    if not is_equal_approx(root.content_scale_factor, 1.25 if args.has("--large-ui") else 1.0):
        fail("Incorrect presentation scale."); return
    if args.has("--banner-history"):
        await banner_history()
        return
    var before := await inventory()
    if before.is_empty() or not await press(named("nav-museum")): return
    if not await empty_case("01-hall"): return
    for tab in ["display", "register"]:
        if not await press(named("museum-tab-" + tab)) or not await empty_case("02-" + tab): return
    if not await press(named("museum-first-banner")): return
    if not named("banner-name-input").has_focus() or await inventory() != before:
        fail("The cutting table moved cash or added an object before confirmation."); return
    if not await press(named("nav-museum")) or not await press(named("museum-first-event")): return
    if not named("community-reserve").has_focus() or await inventory() != before:
        fail("The planning action booked or charged an unconfirmed event."); return
    if not await press(named("community-reserve")) or not await press(named("nav-museum")): return
    if named("museum-first-event") or not named("museum-first-event-record") or (named("museum-list") as ItemList).item_count:
        fail("A booking should provide its receipt and stay out of the collection."); return
    var form:=named("museum-programme-study").get_child(0) as Control
    if not form.get_meta("booked",false) or not "03.07.2026" in form.accessibility_name:
        fail("No distinction between a draft and a dated booking")
        return
    if not await snap("03-booked"): return
    for day in 3:
        if not await press(button("+1 day", "+1 день")): return
    if not await press(named("museum-tab-register")): return
    var item := named("museum-record")
    if accession_source().is_empty() or named("museum-first-event-record") != null:
        fail("The filed object still uses an intake preview or lacks event provenance."); return
    if not item.is_visible_in_tree() or not item.has_meta("object_id") or (named("museum-list") as ItemList).item_count != 1:
        fail("The completed event did not produce the expected accession."); return
    var title := named("museum-title") as Label
    if title.text != ("Программа вечера историй" if ru else "Stand story programme") or title.get_meta("saved_name") != "Stand story programme":
        fail("The case lost the translated programme name or its original."); return
    var identity := str(item.get_meta("object_id"))
    if not await snap("04-filed") or not await press(named("museum-souvenir-accession")): return
    if not await press(named("archive-return-to-source")) or identity != str(named("museum-record").get_meta("object_id")):
        fail("Returning from the source lost the accession."); return
    print("GODOT MUSEUM GALLERY PASS: two unpaid drafts, booking, accession and receipt return.")
    root.close_requested.emit()

func banner_history() -> void:
    if not await press(named("nav-museum")) or not await press(named("museum-first-banner")): return
    var field := named("banner-name-input") as LineEdit
    field.text = "Полотнище сектора" if ru else "End stand cloth"
    field.text_changed.emit(field.text)
    if not await press(named("banner-make")): return
    var uses := 0
    for fixture in 12:
        var tabs := named("workshop-tabs") as TabContainer
        tabs.current_tab = 1
        await process_frame
        if not await press(named("banner-open-booking")): return
        var home := named("matchday-book-on-ticket-home-banner") as Button
        var used := home != null and home.is_visible_in_tree() and not home.disabled
        if used:
            if not await press(home) or not await press(named("nav-culture")): return
            tabs.current_tab = 1
            await process_frame
            if not await press(named("banner-book")): return
        if not await press(named("campaign-advance-fixture")) or not await press(named("nav-culture")): return
        tabs.current_tab = 1
        await process_frame
        if used:
            if not await press(named("banner-restore")): return
            uses += 1
        if uses == 4: break
    if uses != 4:
        fail("Four home displays were not reached."); return
    if not await press(button("Save","Сохранить")) or not await press(button("Load","Загрузить")): return
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(slot))
    if data.Banners.size() != 1 or data.Banners[0].Appearances.size() != uses:
        fail("Saved banner appearance count is incorrect."); return
    if not await press(named("nav-museum")) or not await press(named("museum-tab-display")): return
    for kind in ["custody", "appearances"]:
        var earlier := named("museum-" + kind + "-earlier") as Button
        var later := named("museum-" + kind + "-later") as Button
        if not earlier or not later or earlier.disabled or not later.disabled:
            fail("Missing paged " + kind); return
        var visits := 0
        while not earlier.disabled and visits < 10:
            if not await press(earlier): return
            visits += 1
        if not earlier.disabled or later.disabled:
            fail("Could not reach the first " + kind); return
        if kind == "custody":
            var oldest := named("museum-custody-record").find_children("*", "Button", true, false)
            if oldest.is_empty() or str(oldest[0].get_meta("history_id")) != str(data.Banners[0].CreationHistoryId).replace("-", ""):
                fail("Oldest custody page lost the actual creation record."); return
        if not await snap("01-first-" + kind): return
        while visits > 0:
            if not await press(later): return
            visits -= 1
        if not later.disabled or earlier.disabled:
            fail("Could not return to the last " + kind); return
    if not await snap("02-latest-history"): return
    print("GODOT MUSEUM HISTORY PASS ", uses, " displays, ", data.Banners[0].Trail.size(), " provenance entries.")
    root.close_requested.emit()
