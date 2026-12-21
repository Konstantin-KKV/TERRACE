extends "matchday_pointer_route.gd"

const DECK := ["overview","group","matchday","relationships","culture","museum","world","records"]

func keypress(number:int, alt:bool, expected:int) -> bool:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_0 + number
        event.alt_pressed = alt
        event.ctrl_pressed = not alt
        event.shift_pressed = not alt
        event.pressed = down
        root.push_input(event,true)
        await process_frame
    for i in 3: await process_frame
    var button := find_button("nav-"+DECK[expected-1],true)
    return check(button and button.button_pressed,"Workspace after key "+str(number)+" should be "+str(expected))

func configure(previous:int, index:int, commit:bool, picture:String="") -> bool:
    if not await click("presentation-open",true):return false
    var box := current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    var selector := box.find_child("presentation-workspace-keys",true,false) as OptionButton if box else null
    if not check(selector and selector.is_visible_in_tree() and selector.selected==previous,"Wrong preference"):return false
    selector.select(index)
    selector.item_selected.emit(index)
    await process_frame
    if not picture.is_empty() and not await capture(picture):return false
    var command := box.get_ok_button() if commit else box.get_cancel_button()
    command.grab_focus()
    for down in [true,false]:
        if not is_instance_valid(box):break
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        box.push_input(event)
        await process_frame
    for i in 4:await process_frame
    if not check(not is_instance_valid(box),"Dialog failed to close"):return false
    var saved := ConfigFile.new()
    return check(saved.load("user://presentation.cfg")==OK and
        saved.get_value("presentation","workspace_keys",-1)==(index if commit else previous),"Preference persistence")

func run() -> void:
    var isolated := "terrace-keys-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==isolated and not FileAccess.file_exists("user://presentation.cfg"),"Isolation"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start scene"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")):return
    if not await keypress(2,true,2) or not await configure(0,1,true,"01-keys.png"):return
    if not await keypress(1,true,2):return
    for number in range(1,9):
        if not await keypress(number,false,number):return
    if not check("Ctrl" in find_button("nav-records",true).accessibility_description,"Missing hint"):return
    if not await configure(1,2,false) or not await keypress(1,false,1):return
    if not await configure(1,2,true,"02-off.png"):return
    if not await keypress(2,true,1) or not await keypress(2,false,1):return
    for area in DECK:
        var link := find_button("nav-"+area,true)
        if not check(link and link.shortcut==null and not "Ctrl" in link.accessibility_description,"Shortcut left behind"):return
    if not await click("nav-group",true) or not await configure(2,0,true):return
    if not await keypress(1,false,2) or not await keypress(1,true,1):return
    print("GODOT WORKSPACE KEYS PASS ",choose("EN","RU")," remap=8 cancel off restore")
    root.close_requested.emit()
