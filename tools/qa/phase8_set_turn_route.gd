extends "phase8_selection_route.gd"

func shrink_second() -> void:
    named("design-canvas").grab_focus()
    for code in [KEY_LEFT, KEY_UP, KEY_UP]:
        for pressed in [true,false]:
            var event:=InputEventKey.new()
            event.shift_pressed=true
            event.keycode=code
            event.pressed=pressed
            root.push_input(event)
            await process_frame
    for frame in 4: await process_frame

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")): return
    if current_scene.find_child("nav-culture", true, false)==null: await scene_changed
    var base := await snapshot()
    if not await use("nav-culture"):return
    var title:=named("design-name-input") as LineEdit
    title.text=local("Night train","Ночной поезд")
    title.text_changed.emit(title.text)
    if not await use("design-cut-disc") or not await use("design-link") or not await use("design-cut-disc"):return
    await shrink_second()
    if not await use("design-link") or not pair_bounds(Rect2i(0,0,4,4)):return
    var old:=pair_layers()
    if not need(old.size()==2 and old[1].Width==3 and old[1].Height==2,"Second shape did not scale"):return
    if not await shot("01-set",named("design-canvas")):return
    if not await use("design-lock") or not need((named("design-layer-rotate") as Button).disabled,"Turn allowed on pin"):return
    if not await use("design-lock") or not await use("design-layer-rotate"):return
    var turned:=pair_layers()
    if not need(turned[0].QuarterTurns==1 and turned[1].QuarterTurns==1 and turned[0].LayerId==old[0].LayerId
        and turned[1].LayerId==old[1].LayerId and turned[1].Width==2 and turned[1].Height==3 and
        turned[1].Column==2 and turned[1].Row==0,"Set did not rotate about the common frame"):return
    if not await shot("02-turn",named("design-canvas")):return
    if not await use("design-layer-undo") or not need(pair_layers()==old,"Turn did not undo atomically"):return
    if not await use("design-layer-redo") or not need(pair_layers()==turned,"Turn lost a cut"):return
    for i in 3:
        if not await use("design-layer-rotate"):return
    if not need(pair_layers()==old,"Full turn changed layer or geometry"):return
    if not await use("design-save"):return
    var stored:=await snapshot()
    if not need(stored.Transactions==base.Transactions and stored.StandDesigns.size()==1 and
        stored.StandDesigns[0].Revisions[0].Layers==old,"Save changed the set or billed a draft"):return
    if not await shot("03-saved",named("design-canvas")):return
    print("GODOT SET TURN PASS ",root.size," ",local("EN","RU")," layers=2 turns=4 undo=1 redo=1")
