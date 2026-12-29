extends "phase8_draft_route.gd"

# Original test marks only. The inherited launcher requires a fresh private profile.
const SOURCE := "user://workshop-import/01-ink.png"
var sheet: Window

func open_sheet() -> bool:
    if not await use("design-png"):return false
    sheet = current_scene.find_child("png-desk",true,false) as Window
    for i in 3: await process_frame
    if not need(sheet!=null and sheet.visible,"PNG workshop unavailable"):return false
    if not FileAccess.file_exists(SOURCE) and not await shot("00-open"):return false
    return need(root.get_visible_rect().encloses(Rect2(sheet.position,sheet.size)),"PNG desk outside viewport "+str(sheet.position)+" "+str(sheet.size))

func tap(name: String, keyboard := false) -> bool:
    var target := named("png-"+name) as Button
    if not need(target!=null and target.is_visible_in_tree() and not target.disabled, "Cannot use "+name):return false
    var fired := [false]
    target.pressed.connect(func(): fired[0]=true,CONNECT_ONE_SHOT)
    if keyboard:
        target.grab_focus()
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = KEY_SPACE
            event.pressed = down
            sheet.push_input(event)
            await process_frame
    else:
        var centre := target.get_global_rect().get_center()+Vector2(sheet.position)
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
    for i in 4:await process_frame
    return need(fired[0],"Did not activate "+name)

func bounded() -> bool:
    var bounds := Rect2(Vector2.ZERO,sheet.size)
    for control in sheet.find_children("png-*","Control",true,false):
        var c := control as Control
        if c.is_visible_in_tree() and not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)):return false
    return true

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial := await snapshot()
    if not need(not initial.is_empty(),"No baseline") or not await use("nav-culture"):return
    var title := local("Two inks","Две краски")
    var field := named("design-name-input") as LineEdit
    field.text = title
    field.text_changed.emit(title)
    var empty := impression()
    if not await open_sheet() or not bounded():return
    var rights := named("png-rights") as CheckBox
    var insert := named("png-insert") as Button
    var preview := named("png-preview") as Button
    if not need(rights.disabled and insert.disabled and preview.disabled,"Empty folder permitted import"):return
    var bad := FileAccess.open(SOURCE,FileAccess.WRITE)
    bad.store_string("Damaged fixture")
    bad.close()
    if not await tap("refresh",true) or not need(not rights.button_pressed and preview.disabled,"Missing ownership gate"):return
    if not await tap("rights") or not await tap("preview",true):return
    if not need(insert.disabled and not rights.button_pressed and (named("png-advice") as Label).text.contains(local("damaged","повреждён")),"Damaged file was accepted"):return
    if not await shot("01-rejected") or not bounded():return
    var pattern := [".RR..WW..RR.","R..RW..WR..R","R..RW..WR..R",".RR..WW..RR."]
    var mark := Image.create(12,4,false,Image.FORMAT_RGBA8)
    for y in 4:
        for x in 12:
            mark.set_pixel(x,y,{"R":Color.FIREBRICK,"W":Color.WHITE_SMOKE,".":Color.TRANSPARENT}[pattern[y][x]])
    if not need(mark.save_png(SOURCE)==OK,"Could not create fixture"):return
    var digest := FileAccess.get_sha256(SOURCE).to_upper()
    if not await tap("refresh") or not await tap("rights",true) or not await tap("preview"):return
    var result := named("png-result") as Label
    if not need(not insert.disabled and result.tooltip_text.contains(digest),"Missing digest "+result.text+" "+(named("png-advice") as Label).text):return
    if not bounded() or not await shot("02-preview"):return
    if not await tap("rights") or not need(insert.disabled,"Revoked rights still active"):return
    if not await tap("rights") or not await tap("preview",true):return
    # Change the file after preview. Insertion must use the exact previewed trace.
    mark.fill(Color.SEA_GREEN)
    if not need(mark.save_png(SOURCE)==OK and FileAccess.get_sha256(SOURCE).to_upper()!=digest,"Fixture unchanged"):return
    if not await tap("insert",true):return
    var list := named("design-layers") as ItemList
    if not need(list.item_count==2 and list.get_item_tooltip(0).contains(digest) and (named("design-element-kind") as OptionButton).disabled,"Lost origin"):return
    var draft := impression()
    if not await shot("03-trace") or not await use("design-layer-undo") or not need(impression()==empty,"Import split across undos"):return
    if not await use("design-layer-redo") or not need(impression()==draft,"Redo reopened the source"):return
    var ink := named("design-ink") as OptionButton
    ink.grab_focus()
    for code in [KEY_SPACE,KEY_DOWN,KEY_DOWN,KEY_DOWN,KEY_ENTER]:
        for down in [true,false]:
            var event := InputEventKey.new()
            event.keycode = code
            event.pressed = down
            root.push_input(event)
            await process_frame
    for i in 3:await process_frame
    if not need(ink.selected==3 and impression()[5][1]!=draft[5][1] and list.get_item_tooltip(0).contains(digest),"Recolour lost origin"):return
    if not await use("design-layer-undo") or not need(impression()==draft,"Could not undo colour edit"):return
    if not await open_sheet() or not need(not (named("png-rights") as CheckBox).button_pressed,"Acknowledgment leaked across uses"):return
    if not await tap("cancel") or not need(impression()==draft and initial==await snapshot(),"Preview changed world"):return
    if not need(reload_current_scene()==OK,"Could not restart workshop"):return
    await scene_changed
    for i in 4:await process_frame
    if not await use("nav-culture") or not await use("design-recover") or not need(impression()==draft,"Local recovery drifted"):return
    if not await use("design-save"):return
    var saved := await snapshot()
    if not need(saved.FormatVersion==50 and saved.Transactions==initial.Transactions and saved.StandDesigns.size()==1,"Wrong version or debit"):return
    var layers: Array = saved.StandDesigns[0].Revisions[0].Layers
    if not need(layers.size()==2 and not JSON.stringify(layers).contains("01-ink.png"),"File path stored"):return
    for cut in layers:
        var trace: Dictionary = cut.LocalMosaic
        if not need(trace.RightsAcknowledged and trace.Status=="local-unverified-v1" and trace.SourceSha256==digest and trace.Mask.length()==48,"Unverified marker or grid lost"):return
    if not await use("workshop-review-saved-design") or not await use("matchday-choreography-commit"):return
    var paid := await snapshot()
    if not need(paid.Choreographies.size()==1 and paid.Transactions.size()==saved.Transactions.size()+1,"Wrong paid order"):return
    if not need(paid.Choreographies[0].Pattern==pattern and paid.Choreographies[0].Cost==48,"Order differs from trace"):return
    if not await restore() or not await select_revision(title) or not need(impression()==draft,"Reopened art changed"):return
    if not await shot("04-reopened") or not need(await snapshot()==paid,"Payment changed on load"):return
    for i in 6:
        if not await use("design-cut-bar"):return
    var full := impression()
    if not await open_sheet() or not await tap("rights",true) or not await tap("preview"):return
    if not need((named("png-insert") as Button).disabled and (named("png-result") as Label).text.contains(local("Free up","Освободите")),"No capacity guard"):return
    if not await shot("05-capacity") or not await tap("cancel") or not need(impression()==full and await snapshot()==paid,"Changed a paid design"):return
    if not await open_sheet() or not await tap("rights",true) or not await tap("preview"):return
    var picker := named("png-files") as OptionButton
    var agree := named("png-rights") as CheckBox
    # Another file sorts first. Retain the selected name but never its consent or proof.
    if not need(mark.save_png("user://workshop-import/00-other.png")==OK,"Could not add alternate"):return
    if not await tap("refresh",true) or not await shot("06-sorted"):return
    if not need(picker.item_count==2 and picker.selected==1 and picker.get_item_text(1)=="01-ink.png"
        and not agree.button_pressed and not agree.disabled and (named("png-preview") as Button).disabled,
        "Refresh silently changed file or reused consent"):return
    var moved := "user://workshop-import/02-renamed.png"
    if not need(DirAccess.rename_absolute(SOURCE,moved)==OK,"Cannot rename fixture"):return
    if not await tap("refresh") or not await tap("refresh",true) or not await shot("07-renamed"):return
    if not need(picker.selected==-1 and not picker.disabled and agree.disabled and (named("png-preview") as Button).disabled
        and (named("png-insert") as Button).disabled,"Refresh silently replaced missing artwork"):return
    picker.grab_focus()
    for key in [KEY_SPACE,KEY_HOME,KEY_ENTER]:
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.keycode=key
            event.pressed=down
            root.push_input(event,true)
            await process_frame
    for i in 4:await process_frame
    if not need(picker.selected==0 and not agree.disabled and not agree.button_pressed,"Could not deliberately reselect"):return
    if not await tap("cancel") or not need(impression()==full and await snapshot()==paid,"Changing files altered the order"):return
    print("GODOT PRIVATE PNG PASS ",root.size," ",local("EN","RU")," format=",paid.FormatVersion," digest=",digest.substr(0,16))
