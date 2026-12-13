extends SceneTree

var scene: Node
var russian: bool

func _initialize() -> void:
    run.call_deferred()

func require(condition: bool, message: String) -> bool:
    if not condition:
        printerr(message)
        quit(1)
    return condition

func press(english: String, translated: String) -> bool:
    for button in scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == (translated if russian else english):
            button.pressed.emit()
            return true
    return require(false, "Button unavailable: " + english)

func run() -> void:
    var isolated := "terrace-codex-workshop-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    var snapshot := ProjectSettings.globalize_path("user://campaign-save.json")
    if not require(snapshot.get_base_dir().get_file() == isolated and not FileAccess.file_exists(snapshot), "The workshop save is not isolated."):
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    if not press("Terrace Workshop", "Мастерская"):
        return
    var tabs := scene.find_child("workshop-tabs", true, false) as TabContainer
    if not require(tabs != null and tabs.get_tab_count() == 5, "The five workshop tools were unavailable."):
        return
    tabs.current_tab = 4
    await process_frame
    var localized_chant := false
    var chant_caption := "Прослушать запись" if russian else "Replay atmosphere"
    for button in scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.text == chant_caption:
            localized_chant = button.disabled
            break
    if not require(localized_chant, "The localized atmosphere control was missing or actionable without a recording."):
        return
    var label := scene.find_child("banner-name-input", true, false) as LineEdit
    var lettering := scene.find_child("banner-lettering-input", true, false) as LineEdit
    var make := scene.find_child("banner-make", true, false) as Button
    if not require(label != null and lettering != null and make != null,
        "Expected banner crafting controls."):
        return
    tabs.current_tab = 1
    await process_frame
    if not require(make.disabled and make.is_visible_in_tree() and (not russian or make.text != "Make banner"),
        "The empty banner draft was actionable or the workshop control was untranslated."):
        return
    var banner_name := "Полотно на выезд" if russian else "Cloth for the away end"
    label.text = banner_name
    label.text_changed.emit(label.text)
    lettering.text = "TERRACE"
    lettering.text_changed.emit(lettering.text)
    if not require(not make.disabled, "The valid banner draft could not be made."):
        return
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await process_frame
        await RenderingServer.frame_post_draw
        if not require(root.get_texture().get_image().save_png(destination.path_join("workshop-banner.png")) == OK,
            "The workshop capture could not be saved."):
            return
    make.pressed.emit()
    var open_booking := scene.find_child("banner-open-booking", true, false) as Button
    if not require(open_booking != null and open_booking.is_visible_in_tree(), "A new banner could not open its fixture booking."):
        return
    open_booking.pressed.emit()
    await process_frame
    var pay := scene.find_child("matchday-book-on-ticket-home-banner", true, false) as Button
    if not require(pay != null and pay.is_visible_in_tree() and not pay.disabled, "The home fixture had no available stand preparation."):
        return
    pay.pressed.emit()
    if not press("Terrace Workshop", "Мастерская") or not press("Book banner for fixture", "Назначить баннер на матч"):
        return
    if not press("To next fixture", "К матчу"):
        return
    if not press("Terrace Workshop", "Мастерская"):
        return
    var repair := scene.find_child("banner-restore", true, false) as Button
    if not require(repair != null and repair.is_visible_in_tree() and not repair.disabled, "Wear did not offer a paid restoration."):
        return
    repair.pressed.emit()
    if not require(not repair.visible, "The restored banner could be repeatedly charged without wear."):
        return
    if not press("Save", "Сохранить") or not press("Load", "Загрузить") or not press("Museum", "Музей"):
        return
    var state: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot))
    if not require(state is Dictionary and state.get("Banners", []).size() == 1, "The workshop did not save exactly one banner."):
        return
    var banner: Dictionary = state["Banners"][0]
    if not require(banner.get("Condition") == 100 and banner.get("Restorations", []).size() == 1
        and banner.get("Appearances", []).size() == 1 and state.get("FormatVersion") == 20,
        "An appearance or the linked restoration was lost after reload."):
        return
    var list := scene.find_child("museum-list", true, false) as ItemList
    var title := scene.find_child("museum-title", true, false) as Label
    var provenance := scene.find_child("museum-provenance", true, false) as Label
    if not require(list != null and title != null and provenance != null and list.item_count == 1, "The banner is missing from the museum."):
        return
    list.select(0)
    list.item_selected.emit(0)
    if not require(str(list.get_item_metadata(0)).contains(banner["Id"]) and title.text.contains(banner_name) and not provenance.text.is_empty(),
        "The museum did not show the actual banner and its creation provenance."):
        return
    var restoration := scene.find_child("museum-latest-restoration", true, false) as Label
    if not require(restoration != null and restoration.is_visible_in_tree() and restoration.text.contains("100/100"),
        "The museum did not show the banner's latest restoration."):
        return
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await process_frame
        await RenderingServer.frame_post_draw
        if not require(root.get_texture().get_image().save_png(destination.path_join("museum-banner.png")) == OK,
            "The banner museum capture could not be saved."):
            return
    if not press("Open restoration receipt  →", "Открыть акт реставрации  →"):
        return
    await process_frame
    var detail := scene.find_child("archive-selected-detail", true, false) as Label
    if not require(detail != null and detail.is_visible_in_tree() and detail.text.contains(banner_name),
        "The museum receipt did not open the corresponding private file."):
        return
    print("GODOT WORKSHOP PASS: localized controls, match appearance, paid restoration and museum record after reload.")
    quit()
