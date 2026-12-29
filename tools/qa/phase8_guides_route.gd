extends "phase8_spacing_route.gd"

func surface_draft() -> String:
    var files := DirAccess.get_files_at("user://workshop-v1")
    if not need(files.size()==1,"Expected a single private draft"): return ""
    return FileAccess.get_file_as_string("user://workshop-v1/"+files[0])

func surface_choose(index: int) -> bool:
    var picker := named("design-sector") as OptionButton
    if not need(picker!=null and not picker.disabled and picker.item_count==2,"Sector picker missing"): return false
    picker.select(index)
    picker.item_selected.emit(index)
    for i in 5: await process_frame
    return need(picker.selected==index,"Sector selection did not stick")

func surface_profile(centre: bool, seats: bool, inset: bool, edge: int, outside: int, holders: int) -> bool:
    var canvas := named("design-canvas")
    var control := named("design-surface-view") as Button
    var bounds := Rect2i(0,0,16,6) if centre else Rect2i(0,0,12,4)
    var cap := 20 if centre else 8
    var id := "home-centre" if centre else "home-lower"
    var expected := Rect2i(1,1,bounds.size.x-2,bounds.size.y-2) if inset else Rect2i()
    var paper: Rect2 = canvas.get_meta("print_rect")
    var aspect := float(bounds.size.x)/bounds.size.y if seats else 34.0/12.0
    var status := (named("design-canvas-status") as Label).text
    var pitch := (named("design-print-pitch") as Label).text
    var scale := (named("design-rehearsal-scale") as Label).text
    if not need("34×12" in scale and ("16×6" if centre else "12×4") in scale and
        ("11–26" if centre else "1–10") in scale,"Rehearsal does not follow the chosen sector "+scale):return false
    var rulers := local("places 1","места 1") if seats else local("rulers in metres","линейки в метрах")
    if not need(rulers in pitch and control and control.button_pressed==seats and
        (named("design-grid") as Button).disabled==seats and
        (named("design-safe-area") as Button).button_pressed==inset and
        canvas.get_meta("sector_view",not seats)==seats and canvas.get_meta("sector","")==id and
        canvas.get_meta("sector_bounds",Rect2i())==bounds and canvas.get_meta("sector_capacity",-1)==cap and
        canvas.get_meta("sector_inset",Rect2i(0,0,2,2))==expected and
        canvas.get_meta("sector_required",-1)==holders,
        "Wrong profile "+id+" in "+status): return false
    if not need(absf(paper.size.aspect()-aspect)<0.001 and Rect2(Vector2.ZERO,canvas.size).grow(1).encloses(paper),
        "Wrong sector or sheet proportions "+str(paper)): return false
    if not need(canvas.get_meta("edge_count",-1)==edge and canvas.get_meta("outside_count",-1)==outside,
        "Wrong ink or overhang in "+status): return false
    if seats or inset:
        if not need(local("Print 34 × 12 m","Печать 34 × 12 м") in status and
            ("%d/%d" % [holders,cap]) in status,"Missing print size or holders on "+id): return false
        if edge>0 and not need(local("Edge cells","Ячеек у края") in status,"No edge warning"): return false
    if inset and not need(("%d×%d" % [expected.size.x,expected.size.y]) in status,"Missing inset dimensions"): return false
    if outside>0 and not need(local("Outside sector","За границей сектора") in status,"No hard-bound warning"): return false
    return true

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")): return
    if current_scene.find_child("nav-culture",true,false)==null: await scene_changed
    var baseline := await snapshot()
    if not need(not baseline.is_empty(),"Missing fresh campaign") or not await use("nav-culture"): return
    var title := named("design-name-input") as LineEdit
    title.text = local("Rail and seats","Ограждение и места")
    title.text_changed.emit(title.text)
    if not await use("design-cut-cards"): return
    var canvas := named("design-canvas")
    var drawer := named("design-technical-drawer") as FoldableContainer
    drawer.folded = false
    for i in 5: await process_frame
    if not positions([Vector2i.ZERO]) or not surface_profile(false,false,false,6,0,1): return
    var before := surface_draft()
    var cost := (named("workshop-cut-price") as Label).text
    if not await use("design-grid") or not await use("design-surface-view"): return
    if not surface_profile(false,true,false,6,0,1) or not await use("design-safe-area"): return
    if not surface_profile(false,true,true,6,0,1) or not await shot("01-lower",canvas,.2): return
    if not await use("design-surface-view") or not surface_profile(false,false,true,6,0,1): return
    if not need((named("design-grid") as Button).button_pressed,"Lost metric grid preference"): return
    if not await use("design-safe-area") or not await use("design-grid"): return
    if not surface_profile(false,false,false,6,0,1) or not need(before==surface_draft() and
        (named("workshop-cut-price") as Label).text==cost,"Guides mutated the draft or quote"): return
    if not need(await snapshot()==baseline,"Changing the view wrote a revision or a payment"): return
    if not await use("design-surface-view") or not await surface_choose(1): return
    if not surface_profile(true,true,false,6,0,1) or not await use("design-align-right"): return
    if not positions([Vector2i(11,0)]) or not surface_profile(true,true,false,6,0,1): return
    if not await use("design-layer-visibility") or not surface_profile(true,true,false,0,0,0): return
    if not await use("design-layer-visibility") or not await use("design-safe-area"): return
    if not surface_profile(true,true,true,6,0,1) or not await shot("02-centre",canvas,.2): return
    # Moving the target leaves the original five-column cut editable. The last
    # valid private recovery copy must remain intact while it cannot be saved.
    var last_valid := surface_draft()
    if not await surface_choose(0) or not surface_profile(false,true,true,0,1,0): return
    if not need((named("design-save") as Button).disabled and surface_draft()==last_valid,
        "Overhang was saved, clipped or destroyed the good recovery copy"): return
    if not await shot("03-outside",canvas,.2) or not await use("design-align-right"): return
    if not positions([Vector2i(6,0)]) or not surface_profile(false,true,true,5,0,1): return
    if not need(not (named("design-save") as Button).disabled,"Advisory margin wrongly blocks an edge cut"): return
    if not await use("design-align-top") or not positions([Vector2i(6,1)]): return
    if not surface_profile(false,true,true,0,0,1) or not await shot("04-repaired",canvas,.2): return
    var fixed := surface_draft()
    if not await use("design-safe-area") or not await use("design-surface-view"): return
    if not surface_profile(false,false,false,0,0,1) or not need(surface_draft()==fixed,"Return to print moved the cut"): return
    if not await shot("05-print",canvas,.2) or not need(await snapshot()==baseline,"Rehearsal spent or saved"): return
    if not await use("design-save"): return
    var saved := await snapshot()
    if not need(saved.StandDesigns.size()==1 and saved.StandDesigns[0].Revisions.size()==1 and
        saved.Transactions==baseline.Transactions,"Expected one unpaid revision"): return
    var rev: Dictionary = saved.StandDesigns[0].Revisions[0]
    var cut: Dictionary = rev.Layers[0]
    var original: Variant = JSON.parse_string(before)
    if not need(rev.SectorId=="home-lower" and rev.Layers.size()==1 and cut.LayerId==original.Content.Layers[0].LayerId and
        cut.Column==6 and cut.Row==1 and cut.Width==5 and cut.Height==2 and rev.PrintFormat.WidthMm==34000 and
        rev.PrintFormat.HeightMm==12000 and rev.PrintFormat.BleedMm==300,"Sector preview replaced the art or the sheet"): return
    print("GODOT SECTOR GUIDES PASS ",root.size," ",local("EN","RU")," lower=12x4/8 centre=16x6/20 inset=1 outside=1->0 print=34000x12000")
