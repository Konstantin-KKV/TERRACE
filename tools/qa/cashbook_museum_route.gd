extends SceneTree

var game: Control
var ru := false
var failed := false

func _initialize() -> void:
    run.call_deferred()

func verify(ok: bool, message: String) -> bool:
    if not ok:
        failed = true
        push_error(message)
    return ok

func local(en: String, translated: String) -> String:
    return translated if ru else en

func named(id: String) -> Control:
    return game.find_child(id, true, false) as Control

func button(caption: String) -> Button:
    for candidate in game.find_children("*", "Button", true, false):
        if candidate.text == caption and candidate.is_visible_in_tree():
            return candidate
    return null

func key(code: Key, shift := false) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.shift_pressed = shift
        event.pressed = down
        root.push_input(event)
        await process_frame

func activate(target: Button) -> bool:
    if not verify(target != null and target.is_visible_in_tree() and not target.disabled, "Unusable button " + str(target)):
        return false
    target.grab_focus()
    await process_frame
    var activated := [false]
    target.pressed.connect(func(): activated[0] = true, CONNECT_ONE_SHOT)
    await key(KEY_SPACE)
    await process_frame
    return verify(activated[0], "Space failed to activate " + str(target))

func shot(state: String, anchor: Control) -> bool:
    if not verify(anchor != null and anchor.is_visible_in_tree(), "Missing capture target " + state):
        return false
    for frame in 90:
        await process_frame
        var turn := named("paper-curl")
        if not turn or not turn.is_visible_in_tree(): break
    if not verify(root.get_visible_rect().has_point(anchor.get_global_rect().get_center()), "Main action below fold " + state):
        return false
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        var file := "%s-%s.png" % [state, local("en", "ru")]
        return verify(root.get_texture().get_image().save_png(destination.path_join(file)) == OK, "Could not capture " + file)
    return true

func verify_kit_photo(stage: String, expected_region: Rect2) -> bool:
    if not OS.get_cmdline_user_args().has("--require-kit"):
        return true
    var surface := named(stage)
    var picture := surface.get_node_or_null("source-photograph") as TextureRect if surface != null else null
    if stage == "museum-gallery" and picture != null and picture.texture is ImageTexture:
        var source := OS.get_environment("TERRACE_DEV_LIBRARY").path_join("phase5/05_ENVIRONMENT_ASSETS/gallery.png")
        var reference := Image.load_from_file(source)
        return verify(reference != null and FileAccess.get_sha256(source) == "db188971e3811446a8326e6cccdbb4b45d34270cef9f700be2768eb01993e02d" and
            picture.texture.get_size() == Vector2(1672,941) and reference.get_data() == picture.texture.get_image().get_data() and
            surface.find_child("cabinet-detail", true, false) == null, "Full gallery plate or its contents changed")
    if not verify(picture != null and picture.texture is AtlasTexture, "Original art missing in " + stage):
        return false
    if stage == "museum-gallery":
        var cabinet := surface.find_child("cabinet-detail", true, false) as TextureRect
        if not verify(cabinet != null and cabinet.texture is AtlasTexture and (cabinet.texture as AtlasTexture).region == Rect2(1230, 620, 171, 130),
            "Original megaphone detail missing from the gallery"):
            return false
    var crop := picture.texture as AtlasTexture
    return verify(crop.region == expected_region and crop.atlas.get_size() == Vector2(1672, 941),
        "Source crop or atlas size changed for " + stage)

func intake() -> void:
    if not await activate(named("nav-museum")):
        return
    if not verify_kit_photo("museum-gallery", Rect2(984, 580, 473, 103)):
        return
    var action := named("museum-first-banner") as Button
    if not await shot("museum-empty", action):
        return
    if not await activate(named("museum-tab-register")) or not verify(named("museum-register").has_focus(), "Empty register did not receive keyboard focus"):
        return
    if not await activate(named("museum-tab-display")) or not verify(named("museum-title").has_focus(), "Display tab did not reach case"):
        return
    if not await activate(action):
        return
    var name_input := named("banner-name-input") as LineEdit
    if not verify(name_input.has_focus(), "Cutting table did not focus the name field"):
        return
    name_input.text = local("North End cloth", "Полотнище северного сектора")
    name_input.text_changed.emit(name_input.text)
    await key(KEY_TAB)
    if not verify(root.gui_get_focus_owner() == named("banner-lettering-input"), "Tab left the banner form"):
        return
    var lettering := named("banner-lettering-input") as LineEdit
    lettering.text = local("NORTH END", "СЕВЕР")
    lettering.text_changed.emit(lettering.text)
    if not await activate(named("banner-make")) or not await activate(named("nav-museum")):
        return
    if not verify((named("museum-list") as ItemList).item_count == 1 and (named("museum-title") as Label).text == local("North End cloth", "Полотнище северного сектора"), "First banner did not enter the register"):
        return
    if not await shot("museum-first-hanging",named("museum-wall-original")) or not await activate(named("museum-hanging-banner")):
        return
    var number := str(named("museum-record").get_meta("object_id"))
    if not verify(local("North Stand Collective","Северная трибуна") in (named("museum-custody") as Label).text,"Lost custody name"):
        return
    if not await shot("museum-first-acquisition", named("museum-banner-cloth")):
        return
    if not await activate(named("collection-back")) or not await activate(named("museum-pull-0")):
        return
    verify(named("museum-title").has_focus() and str(named("museum-record").get_meta("object_id")) == number, "Shelf lost the first accession")

func pending_evening() -> void:
    if not await activate(named("nav-culture")) or not await activate(named("read-programme")) or not await activate(button(local("Schedule community event", "Запланировать событие"))):
        return
    if not await activate(named("nav-museum")):
        return
    var record := named("museum-first-event-record") as Button
    if not await shot("museum-pending-acquisition", record) or not await activate(record):
        return
    var owner := root.gui_get_focus_owner()
    if not verify(owner != null and owner.has_meta("history_id"), "Scheduled first acquisition did not open a record"):
        return
    for day in 4:
        if not await activate(button(local("+1 day", "+1 день"))):
            return
    if not await activate(named("nav-museum")):
        return
    if not verify((named("museum-list") as ItemList).item_count == 1 and not named("museum-intake").is_visible_in_tree(), "Completed event did not replace intake with a souvenir"):
        return
    await shot("museum-first-programme", named("museum-title"))

func books(low: bool) -> void:
    if not await activate(named("nav-records")):
        return
    if not verify_kit_photo("cashbook-desk", Rect2(445, 467, 825, 189)):
        return
    if not await shot("cashbook-opening", named("cashbook-no-payment")):
        return
    var plot := named("cashbook-daily-balance") as Control
    if not verify(plot != null and not plot.is_visible_in_tree(), "Opening cash was plotted as income"): return
    var start := (named("cashbook-spendable") as Label).text
    if not await activate(named("nav-overview")) or not await activate(named("hq-rent-room")) or not await activate(named("nav-records")):
        return
    var agreement := named("cashbook-agreement-*") as Button
    if not verify(agreement != null and (named("cashbook-spendable") as Label).text != start, "Rent did not change ordinary cash and create a due date"):
        return
    plot = named("cashbook-daily-balance") as Control
    if not verify(plot != null and plot.is_visible_in_tree() and "135" in plot.accessibility_description, "Daily plot missed rent and deposit"): return
    named("cashbook-opening").grab_focus()
    await key(KEY_TAB)
    if not verify(root.gui_get_focus_owner() == agreement, "Tab did not reach the next payment from spendable cash"):
        return
    var source_id := str(agreement.name).trim_prefix("cashbook-agreement-")
    if not await shot("cashbook-rent-due", agreement) or not await activate(agreement):
        return
    var record := root.gui_get_focus_owner()
    if not verify(record != null and str(record.get_meta("history_id", "")) == source_id, "Payment did not focus its own lease " + source_id):
        return
    if not await shot("cashbook-source-record", named("archive-selected-detail")):
        return
    if low:
        var pay := button(local("Spend", "Оплатить"))
        var amount := pay.get_parent().get_child(0) as SpinBox
        var reason := pay.get_parent().get_child(1) as LineEdit
        amount.value = amount.max_value
        reason.text = local("Paper and ink", "Бумага и краска")
        if not await activate(pay) or not await activate(named("nav-overview")) or not await activate(named("nav-records")):
            return
        if not await shot("cashbook-shortfall", named("cashbook-shortfall")) or not await activate(named("nav-museum")):
            return
        var recovery := named("museum-intake-recovery") as Button
        if not verify(named("museum-first-banner") == null, "Unaffordable first acquisition was offered"):
            return
        if not await shot("museum-material-shortfall", recovery) or not await activate(recovery):
            return
        if not verify(named("cashbook-opening").has_focus(), "Recovery did not focus spendable cash"):
            return
        if not await activate(button(local("+7 days", "+7 дней"))):
            return
        verify(named("cashbook-agreement-*") == null and named("cashbook-no-payment") != null, "Ended tenancy still counts as a payable")
    else:
        await intake()

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var dir := "terrace-cashbook-intake-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    if not verify(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == dir, "Unsafe test folder"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    game = current_scene
    if OS.get_cmdline_user_args().has("--pending-event"):
        await pending_evening()
    else:
        await books(OS.get_cmdline_user_args().has("--low-cash"))
    if not failed:
        print("GODOT CASHBOOK MUSEUM PASS ", local("EN", "RU"), " ", OS.get_cmdline_user_args())
    quit(1 if failed else 0)
