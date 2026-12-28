extends "phase8_circuit_route.gd"

func ready_button(id:String)->bool:
    for frame in 600:
        if current_scene!=null and find_button(id,true)!=null:
            for n in 4:await process_frame
            return true
        await process_frame
    return check(false,"Could not reach "+id)

func push_choice(panel:Window,button:Button)->bool:
    if not check(panel!=null and button!=null and not button.disabled and button.is_visible_in_tree(),"Missing file action"):return false
    button.grab_focus()
    await process_frame
    if not check(panel.gui_get_focus_owner()==button,"No keyboard focus"):return false
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_SPACE
        event.pressed=down
        if is_instance_valid(panel):panel.push_input(event,true)
        await process_frame
    for n in 4:await process_frame
    return true

func leave_slot()->bool:
    if not await click("campaign-main-menu",true):return false
    var panel:=named_control("leave-campaign") as ConfirmationDialog
    if not await push_choice(panel,panel.get_ok_button()):return false
    return await ready_button("start-slot-details")

func saved_day(path:String)->String:
    if not FileAccess.file_exists(path):return ""
    var bytes:=FileAccess.get_file_as_bytes(path)
    if bytes.size()>2 and bytes[0]==31 and bytes[1]==139:
        bytes=bytes.decompress_dynamic(134217728,FileAccess.COMPRESSION_GZIP)
    var content:Dictionary=JSON.parse_string(bytes.get_string_from_utf8())
    return content.CurrentDate

func run()->void:
    var profile:="terrace-copies-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    russian=OS.get_cmdline_user_args().has("--language=ru")
    save_path=ProjectSettings.globalize_path("user://campaign-save-2.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path) and not FileAccess.file_exists(save_path+".week-a") and not FileAccess.file_exists(save_path+".week-b"),"Private slot required"):return
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start menu"):return
    await scene_changed
    var slots:=named_control("start-save-slot") as OptionButton
    slots.select(1)
    slots.item_selected.emit(1)
    if not await click("start-slot-details",true):return
    var panel:=named_control("start-saved-copies") as Window
    var field:=named_control("slot-name") as LineEdit
    field.text=choose("July trips","Июльские выезды")
    var label:=field.text
    if not await push_choice(panel,named_control("slot-rename") as Button):return
    if not check(label in slots.get_item_text(1) and label not in slots.get_item_text(0),"Name leaked to the wrong slot"):return
    if not await click("start-new",true) or not await ready_button("campaign-save-command"):return
    if not await click("campaign-save-command",true):return
    if not check(saved_day(save_path)=="2026-07-01","Missing manual file"):return
    var primary:=FileAccess.get_sha256(save_path)
    var a:=save_path+".week-a"
    var b:=save_path+".week-b"
    if not await click("campaign-advance-day",true) or not check(not FileAccess.file_exists(a),"Unexpected early rotation"):return
    if not await click("campaign-advance-week",true) or not check(saved_day(a)=="2026-07-09","First weekly copy missing"):return
    if not await click("campaign-advance-week",true) or not check(saved_day(b)=="2026-07-16","Second weekly copy missing"):return
    # Only corrupt the second copy inside this newly generated private profile.
    var damaged:=OS.get_cmdline_user_args().has("--damage")
    if damaged:
        var bad:=FileAccess.open(b,FileAccess.WRITE)
        if not check(bad!=null,"Missing test copy"):return
        bad.store_string("{truncated")
        bad.close()
    var first:=FileAccess.get_sha256(a)
    var second:=FileAccess.get_sha256(b)
    if not await leave_slot():return
    slots=named_control("start-save-slot") as OptionButton
    if not check(slots.get_selected_id()==2 and label in slots.get_item_text(1) and
        choose("Format ","Формат ") in slots.accessibility_description,"Lost named file or metadata"):return
    if not await capture("01-manual.png"):return
    if not await click("start-slot-details",true):return
    panel=named_control("start-saved-copies") as Window
    var meta:=named_control("slot-manual-detail") as Label
    if damaged:
        if not await push_choice(panel,named_control("slot-recover-2") as Button):return
        if not await ready_button("start-slot-details"):return
        var note:=named_control("start-slot-state") as Label
        if not check(note!=null and choose("failed to open","не открылась") in note.text and
            primary==FileAccess.get_sha256(save_path) and first==FileAccess.get_sha256(a) and
            second==FileAccess.get_sha256(b),"Failed recovery changed a source or started a new game"):return
        if not await click("start-slot-details",true):return
        panel=named_control("start-saved-copies") as Window
        if not await capture("02-damaged.png"):return
        if not await push_choice(panel,named_control("slot-recover-1") as Button):return
        if not await ready_button("campaign-save-command"):return
        if not await click("campaign-save-command",true):return
        var decision:=named_control("replace-campaign-save") as ConfirmationDialog
        if not check(decision!=null and decision.visible,"Did not protect the manual game"):return
        if not await push_choice(decision,decision.get_ok_button()):return
        if not check(saved_day(save_path)=="2026-07-09" and first==FileAccess.get_sha256(a) and
            second==FileAccess.get_sha256(b),"Second recovery restored the wrong day or modified an autosave"):return
        print("GODOT DAMAGED COPY PASS ",choose("EN","RU"), " ",root.size," manual=9 original=1")
        root.close_requested.emit()
        return
    if not check("North Stand" in meta.text and choose("Moscow","Москва") in meta.text and
        "9 " in (named_control("slot-copy-detail-1") as Label).text and
        "16 " in (named_control("slot-copy-detail-2") as Label).text,"Mismatched copy dates"):return
    if not await capture("02-copies.png"):return
    if not await push_choice(panel,named_control("slot-recover-1") as Button):return
    if not await ready_button("campaign-save-command"):return
    if not await click("campaign-advance-week",true):return
    if not check(primary==FileAccess.get_sha256(save_path) and first==FileAccess.get_sha256(a) and second==FileAccess.get_sha256(b),
        "Playing a recovered copy replaced an original"):return
    if not await click("campaign-save-command",true):return
    var replace:=named_control("replace-campaign-save") as ConfirmationDialog
    if not check(replace!=null and replace.visible,"Missing manual replacement decision"):return
    if not await capture("03-confirm.png"):return
    if not await push_choice(replace,replace.get_cancel_button()) or not check(primary==FileAccess.get_sha256(save_path),"Cancel replaced manual campaign"):return
    if not await click("campaign-save-command",true) or not await push_choice(replace,replace.get_ok_button()):return
    if not check(saved_day(save_path)=="2026-07-16","Recovered the wrong week"):return
    if not await click("campaign-advance-week",true) or not check(saved_day(a)=="2026-07-23" and
        FileAccess.get_sha256(b)==second,"Rotation did not resume on the older bank"):return
    if not await leave_slot():return
    if not await click("start-new",true) or not await ready_button("campaign-save-command"):return
    if not await click("campaign-advance-week",true):return
    if not check(saved_day(save_path)=="2026-07-16" and saved_day(a)=="2026-07-23" and second==FileAccess.get_sha256(b) and
        not FileAccess.file_exists("user://campaign-save.json"),"A new game displaced the existing slot before saving"):return
    print("GODOT SLOT COPIES PASS ",choose("EN","RU"), " ",root.size," manual=16 newer=23 older=16")
    root.close_requested.emit()
