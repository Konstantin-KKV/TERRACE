extends "phase8_lettering_route.gd"

const BUNDLED := {"RobotoCondensed":"RobotoCondensed.ttf", "IBMPlexSans":"IBMPlexSans.ttf",
    "PTSerif":"PT_Serif-Web-Regular.ttf", "PTSans":"PT_Sans-Web-Regular.ttf"}

func choose_face(dialog: Window, key: Button) -> bool:
    var fired := [false]
    key.pressed.connect(func(): fired[0]=true, CONNECT_ONE_SHOT)
    if OS.get_cmdline_user_args().has("--keyboard"):
        key.grab_focus()
        await process_frame
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = KEY_SPACE
            event.pressed = down
            if is_instance_valid(dialog): dialog.push_input(event)
            await process_frame
    else:
        var centre := key.get_global_rect().get_center()+Vector2(dialog.position)
        var motion := InputEventMouseMotion.new()
        motion.position = centre
        root.push_input(motion,true)
        for down in [true,false]:
            var click := InputEventMouseButton.new()
            click.position = centre
            click.button_index = MOUSE_BUTTON_LEFT
            click.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
            click.pressed = down
            root.push_input(click,true)
            await process_frame
    for i in 5:await process_frame
    return need(fired[0] and not is_instance_valid(dialog),"Could not select the sample")

func ink_on_layer() -> PackedByteArray:
    var list := named("design-layers") as ItemList
    var rows := list.get_selected_items()
    if rows.size()!=1 or list.get_item_icon(rows[0])==null:return PackedByteArray()
    return list.get_item_icon(rows[0]).get_image().get_data()

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var before := await snapshot()
    if not need(not before.is_empty(),"No baseline") or not await use("nav-culture"):return
    var title := named("design-name-input") as LineEdit
    title.text = local("The railway end","Железнодорожный сектор")
    title.text_changed.emit(title.text)
    var sector := named("design-sector") as OptionButton
    sector.select(1)
    sector.item_selected.emit(1)
    if not await use("design-club-print"):return
    var edit := named("design-lettering") as LineEdit
    var original := edit.text
    edit.text = "ЯaǿΩ漢"
    edit.text_changed.emit(edit.text)
    if not await use("design-font"):return
    var dialog := current_scene.find_child("design-fonts",true,false) as Window
    var note := named("design-font-note") as Label
    var missing := named("design-font-proof-PTSerif") as RichTextLabel
    if not need(dialog and dialog.visible and note and note.text.contains("?") and note.text.contains("*") and missing and
        missing.get_parsed_text()=="ЯaǿΩ?" and edit.text=="ЯaǿΩ漢","Missing-glyph warning or original text lost"):return
    var target := named("design-font-PTSerif") as Button
    var substitute := named("design-font-IBMPlexSans") as Button
    if not need(not target.get_theme_font("font").get_supported_chars().contains("ǿ") and target.text.ends_with("*") and
        substitute.get_theme_font("font").get_supported_chars().contains("ǿ"),"Wrong substitute face"):return
    if not await shot("01-missing"):return
    var cancel := InputEventKey.new()
    cancel.keycode = KEY_ESCAPE
    cancel.pressed = true
    root.push_input(cancel)
    for i in 5:await process_frame
    if not need(not is_instance_valid(dialog),"Cancel left the specimen open") or not need(edit.text=="ЯaǿΩ漢","Cancel changed the text"):return
    edit.text = original
    edit.text_changed.emit(edit.text)
    var price := named("workshop-cut-price") as Label
    var cost := price.text
    var baseline := ink_on_layer()
    if not need(not baseline.is_empty(),"Text thumbnail missing"):return
    if not await use("design-lock"):return
    if not need(not edit.editable and (named("design-element-kind") as OptionButton).disabled and
        (named("design-ink") as OptionButton).disabled and (named("design-font") as Button).disabled,
        "Pinned text still offers active controls"):return
    if not await use("design-lock") or not need(edit.editable and not (named("design-ink") as OptionButton).disabled,
        "Unlock did not restore properties"):return
    if not await use("design-font"):return
    dialog = current_scene.find_child("design-fonts",true,false) as Window
    for style in BUNDLED:
        var sample := named("design-font-"+style) as Button
        if not need(sample and not sample.disabled and sample.is_visible_in_tree(),"Unavailable sample "+style):return
        var font := sample.get_theme_font("font")
        if not need(font.resource_path=="res://fonts/"+BUNDLED[style],"Wrong bundled font "+style):return
        for c in "АаЁёЯяAaZzŽž09":
            if not need(font.has_char(c.unicode_at(0)),"Missing sample character "+c+" "+style):return
        var preview := named("design-font-proof-"+style) as RichTextLabel
        if not need(preview.get_parsed_text()==original,"Wrong sample lettering for "+style):return
    if not await shot("02-faces"):return
    if not await choose_face(dialog,named("design-font-PTSerif")):return
    var serif := "res://fonts/PT_Serif-Web-Regular.ttf"
    if not need(edit.get_theme_font("font").resource_path==serif and edit.text==original and price.text==cost,
        "Font choice changed text or cost"):return
    var printed := ink_on_layer()
    if not need(not printed.is_empty() and printed!=baseline,"Thumbnail ignored the selected typeface"):return
    if not await use("design-layer-undo") or not need(edit.get_theme_font("font").resource_path!=serif and
        ink_on_layer()==baseline,"Undo face"):return
    if not await use("design-layer-redo") or not need(edit.get_theme_font("font").resource_path==serif,"Redo face"):return
    if not need(ink_on_layer()==printed,"Redo did not redraw the layer thumbnail"):return
    var pixels: String = named("design-canvas").get_meta("qa_print","")
    var inspect_print := OS.get_cmdline_user_args().has("--qa-draw")
    if inspect_print and not need(pixels.length()>0,"No composed ink"):return
    if not await use("design-view-stage"):return
    var proof := named("design-sector-proof")
    if not await shot("03-proof",proof):return
    if inspect_print and not need(proof.get_meta("qa_print","")==pixels,"Proof changed the cell layout"):return
    if not need((int(proof.get_meta("print_styles",0)) & 9)==9,"The two text layers did not render together"):return
    if not await use("design-view-sketch") or not await use("design-save"):return
    var saved := await snapshot()
    var layers: Array = saved.StandDesigns[0].Revisions[0].Layers
    if not need(saved.Transactions==before.Transactions and int(saved.FormatVersion)==82 and
        not layers[2].has("Typeface") and int(layers[3].Typeface)==3 and layers[3].Text==original,"Wrong saved typography"):return
    if not await use("workshop-review-saved-design") or not await use("matchday-choreography-commit"):return
    if not await activate(button("To next fixture", "К матчу")):return
    var result := await snapshot()
    var stage := named("matchday-stand-stage")
    if not need(stage and result.StandDesigns==saved.StandDesigns and result.Choreographies.size()==1 and
        int(result.Choreographies[0].Design.Revision)==1 and result.Choreographies[0].Outcome!=null,"Missing paid artwork"):return
    if not await shot("04-deployed",stage,.18):return
    if inspect_print and not need(stage.get_meta("qa_print","")==pixels,"Stage changed the paid print"):return
    if not need((int(stage.get_meta("print_styles",0)) & 9)==9,"Wrong projected face on matchday"):return
    if not await activate(button("Load","Загрузить")):return
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    var status := named("campaign-status") as Label
    if not need(status and status.text==local("Campaign loaded.","Кампания загружена."),"Load failed"):return
    if not await use("nav-culture"):return
    if not await select_revision(local("The railway end","Железнодорожный сектор")):return
    if inspect_print and not need(named("design-canvas").get_meta("qa_print","")==pixels and
        named("design-sector-proof").get_meta("qa_print","")==pixels,"Reopening changed saved cells"):return
    if not await use("design-projects"):return
    var sample_grid := named("project-sample")
    var line := ""
    for item in sample_grid.find_children("*","Label",true,false):
        var label := item as Label
        if label.is_visible_in_tree() and label.get_theme_font("font").resource_path==serif:line += label.text
    if not need(line==original.replace(" ",""),"Archived ink mismatch: "+line):return
    if not await shot("05-edition"):return
    print("GODOT FONT PASS ",root.size," ",local("EN","RU")," samples=4 v82 draft=PTSerif paid=r1 archive=PTSerif")
