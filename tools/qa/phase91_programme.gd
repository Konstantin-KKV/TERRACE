extends "travel_capacity_route.gd"

func page(vehicle:String,tag:String)->bool:
    if not await activate("match-programme"):return false
    for frame in 5:await process_frame
    var plate:=named("programme-photo")
    var label:=named("programme-photo-credit") as Label
    if not check(plate and label and plate.is_visible_in_tree() and plate.accessibility_name==label.text
        and plate.size.y>=200 and label.get_meta("transport")==vehicle and
        (named("campaign-scroll") as Control).get_global_rect().encloses(label.get_global_rect()),
        "Missing or miscaptioned negative "+tag):return false
    var expected:={"None":"italian-curved","Coach":"ref16","Rail":"world_station_platform"}
    var subject:={"None":"Ground","Coach":"Coach","Rail":"Platform"}
    var portable:=OS.get_cmdline_user_args().has("--without-local-kit")
    if not check(label.get_meta("subject")==subject[vehicle] and not label.tooltip_text.is_empty() and
        label.get_meta("source_key")==("linocut" if portable else expected[vehicle]),
        "Wrong source "+str(label.get_meta("source_key"))+" for "+tag):return false
    for frame in 80:
        var curl:=named("paper-curl")
        if frame>10 and (curl==null or not curl.visible):break
        await process_frame
    await shot(tag)
    return await activate("match-programme")

func programme()->bool:
    var coach:=OS.get_cmdline_user_args().has("--coach")
    var fare:="away-charter" if coach else "away-rail"
    var cover:="Coach" if coach else "Rail"
    if not await select_trip():return false
    var source:=await read_state()
    if not await page("None","01-before"):return false
    if not await pointer("travel-preview-"+fare) or not await pointer("travel-focus-fare"):return false
    if not await activate("matchday-book-in-details-"+fare):return false
    var paid:=await read_state()
    if not check(paid.Transactions.size()==source.Transactions.size()+1 and
        balance(source)-balance(paid)==(280 if coach else 90),"Wrong lead vehicle or fare"):return false
    if not await reload_trip() or not await select_trip() or not await page(cover,"02-confirmed"):return false
    if not check(await read_state()==paid,"Programme changed the booking"):return false
    if not await activate("matchday-cancel-travel"):return false
    var dialog:=current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
    if not check(dialog and dialog.visible,"No cancellation terms"):return false
    dialog.get_ok_button().pressed.emit()
    for frame in 6:await process_frame
    var returned:=await read_state()
    if not await reload_trip() or not await select_trip() or not await page("None","03-withdrawn"):return false
    return check(balance(returned)-balance(paid)==(140 if coach else 45) and returned==await read_state(),
        "Cancelled cover lost the return or reset the campaign")

func run()->void:
    ru=OS.get_cmdline_user_args().has("--language=ru")
    var folder:="terrace-print-%d-%d"%[OS.get_process_id(),Time.get_ticks_usec()]
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",folder)
    if not check(ProjectSettings.globalize_path(SAVE).get_base_dir().get_file()==folder and not FileAccess.file_exists(SAVE),"Unsafe slot"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    await set_scale()
    if await programme() and not failed:
        print("GODOT PHASE 9.1 PROGRAMME PASS ",root.size," ",ru," lead=",OS.get_cmdline_user_args().has("--coach"))
        quit()
    else:quit(1)
