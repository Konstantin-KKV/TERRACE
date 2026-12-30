extends "phase8_run_route.gd"

func read_sheet() -> bool:
    for i in 4:await process_frame
    sheet = current_scene.find_child("run-desk",true,false) as Window
    return need(sheet!=null and sheet.visible and named("run-stage").get_meta("visiting_view",false),"Wrong view")

func change(key: String) -> bool:
    if not await tap(key,true):return false
    return await read_sheet()

func frame(label: String) -> bool:
    if not await shot(label):return false
    var bounds := Rect2(Vector2.ZERO,sheet.size)
    for control in sheet.find_children("run-*","Control",true,false):
        var c := control as Control
        if c.is_visible_in_tree() and not need(bounds.encloses(c.get_global_rect()),"Clipped "+str(c.name)):return false
    var readout := named("run-sight")
    return need(readout.get_meta("pieces",-1)==named("run-stage").get_meta("deployed_cells",-2),"Wrong measured count")

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    if not await use("nav-culture"):return
    if not await use("design-club-print") or not await use("design-away-study") or not await read_sheet() or not await frame("00-letters"):return
    var lettering := int(named("run-sight").get_meta("letters"))
    if not need(lettering>0,"No readable letters") or not await change("sparse") or not await frame("00-sparse"):return
    if not need(named("run-sight").get_meta("letters")<lettering,"Missing letters not reported"):return
    if not await tap("close") or not await use("design-layer-undo"):return
    var title := local("Visiting colours","Цвета на выезде")
    var field := named("design-name-input") as LineEdit
    field.text = title
    field.text_changed.emit(title)
    if not await use("design-cut-cards") or not await use("design-save"):return
    var initial := await snapshot()
    var draft := impression()
    if not await use("design-away-study") or not await read_sheet() or not await frame("01-away"):return
    var fare := str(named("run-trip").get_meta("transport"))
    var venue := str(named("run-stage").get_meta("preview_venue",""))
    var crew := int(named("run-trip").get_meta("crew"))
    if not need(crew==2 and fare=="away-rail" and named("run-sight").get_meta("pitch")>0,"Initial trip "+fare+" "+str(crew)):return
    var lens := named("run-stage-lens") as OptionButton
    lens.select(3)
    lens.item_selected.emit(3)
    if not await frame("01-right"):return
    if not need(named("run-sight").get_meta("crop")>0,"No crop at right"):return
    if not await tap("stage-wide") or not await frame("02-wide"):return
    if not need(named("run-sight").get_meta("crop")==0,"Wide remains cropped"):return
    if not await change("transport") or not need(named("run-trip").get_meta("transport")!=fare,"Same fare"):return
    if not await change("sparse") or not need(named("run-trip").get_meta("sparse") and (named("run-stats") as Label).text.contains("1 / 1"),"No attendance change"):return
    if not await frame("03-absent"):return
    if not await change("ground") or not await frame("04-next"):return
    if not need(venue!=str(named("run-stage").get_meta("preview_venue","")),"Venue did not change"):return
    if not await tap("centred",true) or not await tap("review") or not await frame("05-fit"):return
    if not need((named("run-ground") as Button).disabled and impression()==draft,"Review changed draft"):return
    if not await tap("apply",true):return
    var revised := impression()
    if not need(draft!=revised and initial==await snapshot(),"No fit or premature write"):return
    if not await use("design-layer-undo") or not need(impression()==draft,"Undo lost the cut"):return
    if not await use("design-layer-redo") or not need(impression()==revised,"Redo lost fit"):return
    if not await use("design-save"):return
    var saved := await snapshot()
    var edits: Array = saved.StandDesigns[0].Revisions
    if not need(edits.size()==2 and edits[0]==initial.StandDesigns[0].Revisions[0],"Lost original"):return
    var first: Dictionary = edits[0].Layers[0]
    var last: Dictionary = edits[1].Layers[0]
    if not need(first.LayerId==last.LayerId and first.Width==last.Width and first.Height==last.Height and last.Column>first.Column,"Wrong dimensions or layer"):return
    if not need(initial.Transactions==saved.Transactions and initial.MatchdayPlans==saved.MatchdayPlans and initial.Choreographies==saved.Choreographies,"Unwanted purchase"):return
    if not await restore():return
    var opened := false
    for node in current_scene.find_children("*","OptionButton",true,false):
        var picker := node as OptionButton
        if not picker.is_visible_in_tree() or picker.item_count!=2 or picker.get_item_text(1)!=title:continue
        picker.select(1)
        picker.item_selected.emit(1)
        opened = true
        break
    for i in 4:await process_frame
    if not need(opened and impression()[5]==revised[5] and await snapshot()==saved,"Load drift"):return
    print("GODOT AWAY RUN PASS ",root.size," ",local("EN","RU")," travel=",fare," crew=",crew," preserved mm and revisions=2")

func run() -> void:
    if not OS.get_cmdline_user_args().has("--quota"):
        await super.run()
        return
    var source := OS.get_environment("TERRACE_DISTANCE_FIXTURE")
    var dir := "terrace-private-guest-forecast-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    var save_path := ProjectSettings.globalize_path("user://campaign-save.json")
    if not need(source.is_absolute_path() and FileAccess.file_exists(source) and save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot required"):
        quit(1)
        return
    var checksum := FileAccess.get_sha256(source)
    if not need(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())==OK and DirAccess.copy_absolute(source,save_path)==OK,"Copy failed"):
        quit(1)
        return
    ru = OS.get_cmdline_user_args().has("--language=ru")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    if not need(change_scene_to_file("res://StartScene.tscn")==OK,"No menu"):
        quit(1)
        return
    await scene_changed
    await quota_exercise()
    if failed or not need(checksum==FileAccess.get_sha256(source),"Source changed"):quit(1)
    else:root.close_requested.emit()

func quota_snapshot() -> Dictionary:
    if not await activate(button("Save","Сохранить")):return {}
    var data := FileAccess.get_file_as_bytes("user://campaign-save.json")
    if data.size()>2 and data[0]==0x1f and data[1]==0x8b:
        data = data.decompress_dynamic(128*1024*1024,FileAccess.COMPRESSION_GZIP)
    var parsed: Variant = JSON.parse_string(data.get_string_from_utf8())
    return parsed if parsed is Dictionary else {}

func quota_exercise() -> void:
    if not await use("start-continue"):return
    for i in 1800:
        if named("read-day")!=null:break
        await process_frame
    if not await use("campaign-career-mode"):return
    var picker := named("campaign-group") as OptionButton
    for index in picker.item_count:
        if picker.get_item_text(index)=="Test party 8":
            picker.select(index)
            picker.item_selected.emit(index)
            break
    if not await use("nav-culture"):return
    var original := await quota_snapshot()
    if not need(not original.is_empty(),"No receipt"):return
    if not await use("design-cut-cards"):return
    if not await use("design-cut-cards") or not await use("design-align-right"):return
    if not await use("design-cut-cards") or not await use("design-align-bottom"):return
    var draft := impression()
    if not await use("design-away-study") or not await read_sheet() or not await frame("01-held"):return
    var trip := named("run-trip") as Label
    if not need(trip.get_meta("crew")==2 and trip.get_meta("seats")==2 and trip.get_meta("booking")!="" and trip.text.contains(local("waiting 6","в очереди 6")), "Wrong paid quota "+trip.text):return
    if not need(named("run-sight").get_meta("pieces")==20 and is_equal_approx(named("run-stage").get_meta("coverage"),2.0/3),"Allocation ignored"):return
    if not await change("sparse") or not await frame("02-sparse"):return
    if not need(named("run-sight").get_meta("pieces")==10 and is_equal_approx(named("run-stage").get_meta("coverage"),1.0/3),"Absence ignored"):return
    if not await tap("centred",true) or not await tap("review") or not await frame("03-centred"):return
    if not need(is_equal_approx(named("run-stage").get_meta("coverage"),1.0) and (named("run-stats") as Label).text.ends_with("20"+char(160)+local("CU","ед.")),"Fit is infeasible"):return
    if not await tap("apply") or not await use("design-layer-undo"):return
    if not need(impression()==draft and original==await quota_snapshot(),"Receipt or draft changed"):return
    print("GODOT AWAY QUOTA PASS ",root.size," ",local("EN","RU")," paid=8 allocated=2 waiting=6 sparse=1 fit=20")
