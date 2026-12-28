extends "phase8_font_route.gd"

func specimen(input:LineEdit,value:String,expected:String,page:String)->bool:
    input.text=value
    input.text_changed.emit(value)
    for frame in 4:await process_frame
    if not need(input.text==value,"Source was truncated") or not await use("design-font"):return false
    var dialog:=current_scene.find_child("design-fonts",true,false) as Window
    if not need(dialog!=null and dialog.visible,"Samples unavailable"):return false
    for frame in 8:await process_frame
    if not await shot(page):return false
    for face in ["Campaign","RobotoCondensed","IBMPlexSans","PTSerif","PTSans"]:
        var proof:=named("design-font-proof-"+face) as RichTextLabel
        if not need(proof!=null and proof.is_visible_in_tree(),"Missing "+face):return false
        if not need(proof.get_parsed_text()==expected,"Incorrect glyphs "+face+" "+proof.get_parsed_text()):return false
        if not need(proof.get_content_width()<=proof.size.x+1 and proof.get_content_height()<=proof.size.y+1 and
            Rect2(Vector2.ZERO,dialog.size).grow(1).encloses(proof.get_global_rect()),
            "Clipped sample "+str([face,proof.get_content_width(),proof.get_content_height(),proof.size])):return false
    var note:=named("design-font-note") as Label
    if "?" in expected and not need("?" in note.text,"Silent missing glyph"):return false
    var cancel:=InputEventKey.new()
    cancel.keycode=KEY_ESCAPE
    cancel.pressed=true
    root.push_input(cancel)
    for frame in 6:await process_frame
    return need(not is_instance_valid(dialog) and input.text==value,"Closing specimen changed original")

func exercise()->void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var before:=await snapshot()
    if not await use("nav-culture"):return
    var field:=named("design-name-input") as LineEdit
    field.text=local("The letters","Буквы")
    field.text_changed.emit(field.text)
    var sector:=named("design-sector") as OptionButton
    sector.select(1)
    sector.item_selected.emit(1)
    if not await use("design-club-print"):return
    var input:=named("design-lettering") as LineEdit
    var original_width:=input.text.length()
    var line:="ЩW".repeat(24)
    if not await specimen(input,line,line,"01-48"):return
    var regional:="ЩЁїЄҐЎіЂћЉЊ ŽČćŁõ ǿ Ω"
    if not await specimen(input,regional,regional,"02-languages"):return
    if not await specimen(input,"ЖурналЫ📷漢é","ЖурналЫ???e?","03-unknown"):return
    if not await specimen(input,"A".repeat(47)+"📷","A".repeat(47)+"??","04-overflow"):return
    if not need((named("design-save") as Button).disabled,"Overfull text accepted"):return
    var limit:=named("design-text-limit") as Label
    if not need(limit.visible and "49" in limit.text and "48" in limit.text,"Cell limit lost"):return
    input.text="A".repeat(48)
    input.text_changed.emit(input.text)
    for frame in 4:await process_frame
    if not need(not limit.visible,"Stale warning at 48 cells"):return
    input.grab_focus()
    input.caret_column=48
    input.insert_text_at_caret("Z")
    for frame in 5:await process_frame
    if not need(input.text.length()==48 and limit.visible and "48" in limit.text and "49" not in limit.text,
        "An extra keystroke was dropped silently "+limit.text):return
    var raw:="ЎЂŽǿΩAЯ📷漢"
    input.text=raw
    input.text_changed.emit(raw)
    for frame in 5:await process_frame
    if not need(not limit.visible,"Stale warning after correction"):return
    var shorter:=original_width==9
    if not need((named("design-save") as Button).disabled==shorter,"Expected 10 cells in a 9 or 12 cell stencil"):return
    if shorter:
        raw="ЎЂŽǿΩЯ📷漢"
        input.text=raw
        input.text_changed.emit(raw)
        for frame in 5:await process_frame
    if not await use("design-save"):return
    var saved:=await snapshot()
    if not need(before.Transactions==saved.Transactions and saved.StandDesigns[0].Revisions[0].Layers[3].Text==raw,
        "Specimen cost money or discarded the original"):return
    if not await activate(button("Load","Загрузить")):return
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    if not await use("nav-culture") or not await select_revision(local("The letters","Буквы")):return
    if not need((await snapshot()).StandDesigns==saved.StandDesigns,"Stored lettering changed on load"):return
    if not await shot("05-stored"):return
    print("GODOT SCRIPTS PASS ",root.size," ",local("EN","RU")," samples=5 length=48 unsupported=visible")
