extends SceneTree

var game: Control
var russian := false
var failure := false

func _initialize() -> void:
    run.call_deferred()

func expect(value: bool, message: String) -> bool:
    if not value:
        push_error(message)
        failure = true
    return value

func named(id: String) -> Control:
    return game.find_child(id, true, false) as Control

func activate(target: Button) -> bool:
    if not expect(target != null and target.is_visible_in_tree() and not target.disabled, "Cannot use " + str(target) + (" / " + target.tooltip_text if target != null else "")):
        return false
    target.grab_focus()
    await process_frame
    if not expect(root.gui_get_focus_owner() == target, "Keyboard focus on " + str(target.name)):
        return false
    var fired := [false]
    target.pressed.connect(func(): fired[0] = true, CONNECT_ONE_SHOT)
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        root.push_input(event)
        await process_frame
    return expect(fired[0], "Key did not activate " + str(target))

func find_button(label: String) -> Button:
    for child in game.find_children("*", "Button", true, false):
        if child.text == label and child.is_visible_in_tree():
            return child
    return null

func draw_three_cards() -> bool:
    var canvas := named("design-canvas")
    var scroll := named("campaign-scroll") as ScrollContainer
    canvas.grab_focus()
    # The first edit relays out both the virtual print ruler and the button flow.
    # Measure after layout settles, before replaying real mouse input.
    for i in 4: await process_frame
    scroll.ensure_control_visible(canvas)
    for i in 2: await process_frame
    # In the pilot's lower block the ruler spans twelve supporter positions.
    var bounds: Rect2 = canvas.get_meta("print_rect")
    var cell := bounds.size.x / 12
    var origin := canvas.get_global_rect().position + bounds.position
    var initial := origin + Vector2(cell / 2.0, bounds.size.y / 8.0)
    var end := initial + Vector2(cell * 2, 0)
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        RenderingServer.force_draw(false)
        if not expect(root.get_texture().get_image().save_png(destination.path_join("blank-workbench.png")) == OK,
            "Could not capture blank workbench"): return false
    if not expect(canvas.is_visible_in_tree() and scroll.get_global_rect().encloses(canvas.get_global_rect()),
        "Canvas is outside the viewport: %s vs %s" % [canvas.get_global_rect(), scroll.get_global_rect()]): return false
    var motion := InputEventMouseMotion.new()
    motion.position = initial
    root.push_input(motion, true)
    var press := InputEventMouseButton.new()
    press.button_index = MOUSE_BUTTON_LEFT
    press.position = initial
    press.pressed = true
    root.push_input(press, true)
    await process_frame
    motion = InputEventMouseMotion.new()
    motion.position = end
    motion.relative = end - initial
    motion.button_mask = MOUSE_BUTTON_MASK_LEFT
    root.push_input(motion, true)
    await process_frame
    var release := InputEventMouseButton.new()
    release.button_index = MOUSE_BUTTON_LEFT
    release.position = end
    release.pressed = false
    root.push_input(release, true)
    await process_frame
    var layers := named("design-layers") as ItemList
    return expect(layers.item_count == 1, "Pointer did not place the three-card stencil")

func try_materials() -> bool:
    var offer := named("workshop-alternatives") as FoldableContainer
    var cost := named("workshop-cut-price") as Label
    var deadline := named("workshop-order-window") as Label
    if not expect(offer != null and offer.is_visible_in_tree() and cost != null
        and deadline != null and deadline.text.contains("2026"), "Selected layer has no comparisons or dated estimate"): return false
    var original := cost.text
    var scroll := named("campaign-scroll") as ScrollContainer
    scroll.ensure_control_visible(offer)
    await process_frame
    var tab := offer.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = tab
    root.push_input(motion, true)
    for down in [true, false]:
        var click := InputEventMouseButton.new()
        click.position = tab
        click.button_index = MOUSE_BUTTON_LEFT
        click.pressed = down
        root.push_input(click, true)
        await process_frame
    await process_frame
    if not expect(not offer.folded, "Could not open material quotations with pointer"): return false
    var foil := named("workshop-compare-foil") as Button
    var swatch := named("design-material-foil") as Button
    if not expect(foil != null and foil.is_visible_in_tree() and foil.text.contains("/100")
        and cost.text == original and swatch != null and not swatch.button_pressed,
        "Quotation changed the draft or omitted the alternative quality: " + (foil.text if foil != null else "missing foil") + " / " + original + " -> " + cost.text): return false
    scroll.ensure_control_visible(foil)
    await process_frame
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        if not expect(root.get_texture().get_image().save_png(destination.path_join("material-comparison.png")) == OK,
            "Could not capture material quotes"): return false
    if not await activate(foil): return false
    if not expect(swatch.button_pressed and cost.text != original, "Selecting foil did not change the cut or estimate"): return false
    if not await activate(named("design-layer-undo")): return false
    offer.folded = true
    return expect(cost.text == original and not swatch.button_pressed, "Undo failed to restore the previous material and cost")

func exercise() -> void:
    if not await activate(named("nav-culture")):
        return
    var title := named("design-name-input") as LineEdit
    title.text = "Quarter turn" if not russian else "Поворот сектора"
    title.text_changed.emit(title.text)
    var kind := named("design-element-kind") as OptionButton
    for index in kind.item_count:
        if kind.get_item_metadata(index) == "Cards":
            kind.select(index)
            kind.item_selected.emit(index)
            break
    if not await draw_three_cards() or not await try_materials() or not await activate(named("design-layer-rotate")):
        return
    if not await activate(named("design-layer-duplicate")):
        return
    var opacity := named("design-layer-opacity") as OptionButton
    var half := opacity.get_item_index(50)
    opacity.select(half)
    opacity.item_selected.emit(half)
    if not await activate(named("design-layer-undo")):
        return
    if not expect(opacity.get_selected_id() == 100, "Undo lost prior layer coverage"):
        return
    if not await activate(named("design-layer-redo")):
        return
    if not expect(opacity.get_selected_id() == 50, "Redo did not restore coverage"):
        return
    var canvas := named("design-canvas")
    canvas.grab_focus()
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(canvas)
    await process_frame
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        var file := "workshop-transforms-%s.png" % ("ru" if russian else "en")
        expect(root.get_texture().get_image().save_png(destination.path_join(file)) == OK, "Could not capture workshop")
    # Both views must work with a live draft. Never reload from the last saved revision.
    var zoom := named("design-zoom") as OptionButton
    zoom.select(1)
    zoom.item_selected.emit(1)
    var proof := named("design-sector-proof")
    var preview_width := proof.size.x
    var layers_list := named("design-layers") as ItemList
    var selected := layers_list.get_selected_items()
    if not await activate(named("design-view-stage")): return
    await process_frame
    if not expect(not canvas.is_visible_in_tree() and proof.is_visible_in_tree()
        and proof.size.x > preview_width * 1.4 and not (named("preview-drawer") as FoldableContainer).folded,
        "Stand mode must enlarge the live preview and expose the venue controls"): return
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        var live := "sector-expanded-%s.png" % ("ru" if russian else "en")
        expect(root.get_texture().get_image().save_png(destination.path_join(live)) == OK, "Could not capture projection")
    if not await activate(named("design-view-sketch")): return
    await process_frame
    if not expect(canvas.is_visible_in_tree() and zoom.selected == 1 and opacity.get_selected_id() == 50
        and layers_list.item_count == 2 and layers_list.get_selected_items() == selected,
        "View switch lost zoom, layers, selection or coverage"): return
    if not await activate(named("design-save")) or not await activate(find_button("Сохранить" if russian else "Save")):
        return
    var snapshot: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    var designs: Array = snapshot.get("StandDesigns", [])
    if not expect(designs.size() == 1, "Saved workshop design count"):
        return
    var revisions: Array = designs[0].get("Revisions", [])
    if not expect(revisions.size() == 1, "Saved workshop revision count"):
        return
    var layers: Array = revisions[0].get("Layers", [])
    if not expect(layers.size() == 2 and layers[0].get("QuarterTurns") == 1 and layers[1].get("QuarterTurns") == 1
        and layers[0].get("Width") == 1 and layers[0].get("Height") == 3 and layers[0].get("TransparencyPercent", 0) == 0 and layers[1].get("TransparencyPercent") == 50,
        "Rotated original and duplicate lost their registered coverage"):
        return
    if not await activate(find_button("Загрузить" if russian else "Load")):
        return
    print("GODOT WORKSHOP TRANSFORM PASS: pointer draws three seats, material quotation and undo, keyboard rotation, duplication, half coverage, undo/redo, native save and reload, ", "RU" if russian else "EN")

func lettering() -> void:
    if not await activate(named("nav-culture")): return
    var design := named("design-name-input") as LineEdit
    design.text = "Над воротами" if russian else "Above the gate"
    design.text_changed.emit(design.text)
    var kind := named("design-element-kind") as OptionButton
    for i in kind.item_count:
        if kind.get_item_metadata(i) == "Text":
            kind.select(i)
            kind.item_selected.emit(i)
            break
    var letters := named("design-lettering") as LineEdit
    if not expect(letters != null and letters.is_visible_in_tree(), "Missing editable lettering"): return
    var word := "ДОМ" if russian else "END"
    letters.text = word
    letters.text_changed.emit(word)
    if not await activate(named("design-layer-add")): return
    var proof := named("design-sector-proof")
    if not expect(proof.accessibility_description == word, "Far stand lost the edited lettering: " + proof.accessibility_description): return
    if not await activate(named("design-save")) or not await activate(find_button("Сохранить" if russian else "Save")): return
    var state: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://campaign-save.json"))
    if not expect(state.StandDesigns[0].Revisions[0].Layers[0].Text == word, "Saved lettering differs from the print"): return
    var folder := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not folder.is_empty() and DisplayServer.get_name() != "headless":
        (named("campaign-scroll") as ScrollContainer).scroll_vertical = 0
        for frame in 4: await process_frame
        await RenderingServer.frame_post_draw
        if not expect(root.get_texture().get_image().save_png(folder.path_join("lettering.png")) == OK, "Could not capture the inscription"): return
    print("GODOT WORKSHOP LETTERING PASS: editable grid, opposite stand and saved layer share ", word)

func run() -> void:
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var isolated := "terrace-workshop-layers-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if not expect(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == isolated, "Unsafe save directory"):
        quit(1)
        return
    if change_scene_to_file("res://MainScene.tscn") != OK:
        quit(1)
        return
    await scene_changed
    game = current_scene
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
        await process_frame
    await process_frame
    if OS.get_cmdline_user_args().has("--lettering"):
        await lettering()
    else:
        await exercise()
    quit(1 if failure else 0)
