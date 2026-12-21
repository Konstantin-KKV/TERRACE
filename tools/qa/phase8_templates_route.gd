extends "phase8_lettering_route.gd"

# Probe both originals. EN saves the large station sheet, RU the compact
# floodlights. --station or --floodlights selects either sheet in both locales.
func type_cut(key: String, words: String) -> bool:
    var field := named(key) as LineEdit
    if not need(field!=null and field.is_visible_in_tree() and field.editable,"Missing input "+key):return false
    field.grab_focus()
    await process_frame
    field.select_all()
    for point in words.to_utf32_buffer().to_int32_array():
        var event := InputEventKey.new()
        event.keycode = KEY_A if point!=32 else KEY_SPACE
        event.unicode = point
        event.pressed = true
        root.push_input(event)
        event.pressed = false
        root.push_input(event)
    for i in 4:await process_frame
    return need(field.text==words,"Keyboard lost "+words+" on "+key)

func source_rows(id: String, count: int) -> bool:
    var layers := named("design-layers") as ItemList
    if not need(layers.item_count==count,"Wrong layer count for "+id):return false
    for i in count:
        if not need(layers.get_item_icon(i)!=null and id in layers.get_item_tooltip(i),
            "Missing layer proof "+id+" row "+str(i)):return false
    return true

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var initial := await snapshot()
    if not need(not initial.is_empty(),"No baseline") or not await use("nav-culture"):return
    var args := OS.get_cmdline_user_args()
    var station := args.has("--station") or (not ru and not args.has("--floodlights"))
    var chosen := "station" if station else "floodlights"
    var other := "floodlights" if station else "station"
    if station and not await pick("design-sector",1):return
    if not await pick("design-stencil-family",4) or not await pick("design-stencil-palette",1):return
    var list := named("design-layers") as ItemList
    for kind in [other,chosen]:
        var key := "design-template-"+str(kind)
        var id := str(kind)+"-v1"
        var count := 8 if kind=="station" else 7
        if not await type_cut("design-find-stencil","station" if kind=="station" else "прожекторы"):return
        var stamp := named(key) as Button
        var alternate := named("design-template-"+(chosen if kind==other else other)) as Button
        if not need(stamp!=null and stamp.is_visible_in_tree() and stamp.icon!=null and
            stamp.get_meta("stencil_id","")==id and not stamp.disabled and not alternate.is_visible_in_tree(),
            "Wrong thumbnail, search or availability for "+id):return
        if not await shot("01-"+str(kind),stamp) or not await use(key):return
        if not source_rows(id,count) or not need(stamp.disabled or not stamp.is_visible_in_tree(),
            "A second template could cover the current work"):return
        if not await use("design-layer-undo") or not need(list.item_count==0,"One undo did not clear "+id):return
    var source := chosen+"-v1"
    var amount := 8 if station else 7
    if not await use("design-layer-redo") or not source_rows(source,amount):return
    var title := local("Along the line","У линии")
    if not await type_cut("design-name-input",title) or not await shot("02-original",named("design-canvas")):return
    if not need(initial==await snapshot(),"Template selection or undo changed the campaign"):return
    if not await use("design-save"):return
    var saved := await snapshot()
    if not need(saved.StandDesigns.size()==1,"Expected one editable drawing"):return
    var first: Dictionary = saved.StandDesigns[0].Revisions[0]
    var cuts: Array = first.Layers
    var words := local("AWAY","ВЫЕЗД") if station else local("HOME","ДОМА")
    if not need(first.Rows==(6 if station else 4) and first.Columns==(16 if station else 12) and
        cuts.size()==amount and cuts[-2].Colour==0 and cuts[-1].Text==words,
        "Wrong sector, club colour or lettering"):return
    var ids := {}
    for cut in cuts:
        if not need(cut.get("StencilId")==source and not cut.get("LayerName","").is_empty() and
            cut.get("LayerId")!=null and not ids.has(cut.LayerId),"Lost source or shared layer identity"):return
        ids[cut.LayerId] = true
    list.grab_focus()
    await pick_key(KEY_END)
    if not await type_cut("design-lettering","1967") or not await use("design-save"):return
    var revised := await snapshot()
    var versions: Array = revised.StandDesigns[0].Revisions
    var expected := cuts.duplicate(true)
    expected[-1].Text = "1967"
    if not need(versions.size()==2 and versions[0]==first and versions[1].Layers==expected and
        revised.Transactions==initial.Transactions and revised.Organizations==initial.Organizations and
        revised.CurrentDate==initial.CurrentDate and revised.Choreographies==initial.Choreographies,
        "Editing replaced the original, lost provenance, charged cash or ordered a display"):return
    if not await restore() or not await select_revision(title) or not source_rows(source,amount):return
    if not await shot("03-reloaded",named("design-layers")) or not need(await snapshot()==revised,
        "Reload rewrote a saved revision"):return
    print("GODOT TEMPLATES PASS ",root.size," ",local("EN","RU")," source=",source," layers=",amount," revisions=2")
