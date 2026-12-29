extends "phase8_local_modules.gd"

func replace_cash(value:String)->bool:
    var input:=field("cash")
    input.grab_focus()
    for i in 4:await process_frame
    if not input.is_editing():await key_in(root,KEY_ENTER)
    input.select_all()
    for ch in value:
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.unicode=ch.unicode_at(0)
            event.keycode=event.unicode
            event.pressed=down
            root.push_input(event,true)
            await process_frame
    return check(input.text==value,"Cash input lost focus")

func run()->void:
    var profile:="terrace-world-files-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    var dir:=ProjectSettings.globalize_path("user://worlds")
    if not check(save_path.get_base_dir().get_file()==profile and not DirAccess.dir_exists_absolute(dir)
        and not FileAccess.file_exists(save_path),"Not an isolated local profile"):return
    var folder:=OS.get_environment("TERRACE_QA_PACK_SOURCE")
    var local:=dir.path_join("season.json")
    var initial:=folder.path_join("first.json")
    var alternate:=folder.path_join("second.json")
    if not check(folder.is_absolute_path() and DirAccess.make_dir_recursive_absolute(dir)==OK and
        DirAccess.copy_absolute(initial,local)==OK and FileAccess.file_exists(alternate),"No synthetic module pair"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var old:="--baseline" in OS.get_cmdline_user_args()
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Could not start"):return
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true):return
    var note:=named_control("sandbox-note") as Label
    var files:=named_control("sandbox-file") as OptionButton
    if not await replace_cash("457") or not await click("sandbox-import",true):return
    if not check(field("cash").text=="457" and choose("Unsaved","Есть изменения") in note.text,
        "An unconfirmed change replaced the draft"):return
    if not await capture("01-review.png"):return
    # Change only a throwaway local QA copy, never the source or a real player's data.
    if not check(DirAccess.copy_absolute(alternate,local)==OK,"Could not replace the test copy"):return
    if not await click("sandbox-import",true):return
    print("SAME NAME ",field("cash").text," · ",field("league").text," · ",note.text)
    if not await capture("02-second.png"):return
    if old:
        if not check(field("cash").text!="457" and field("league").text=="Copa Mar","Replacement was not reproduced"):return
        print("GODOT SAME NAME REPRO PASS ",root.size)
        root.close_requested.emit()
        return
    if not check(field("cash").text=="457" and choose("changed","изменился") in note.text and "Copa Mar" in note.text,
        "Approved the name instead of the contents"):return
    if not await click("sandbox-import",true):return
    if not check(field("league").text=="Copa Mar" and choose("no checksum","без контрольной суммы") in note.text,
        "Explicitly confirmed plain copy missing"):return
    if not await click("sandbox-export",true):return
    var path:=dir.path_join(files.get_item_text(files.selected))
    var stamp:=path+".sha256"
    if not check(files.item_count==2 and path!=local and FileAccess.file_exists(stamp) and
        FileAccess.get_file_as_string(stamp).strip_edges()==FileAccess.get_sha256(path),"Unverified export"):return
    if not await click("sandbox-import",true):return
    if not check(choose("checksum matches","сумма совпадает") in note.text,"Verified status missing"):return
    if not await capture("03-verified.png") or not await replace_cash("711"):return
    if not check(DirAccess.copy_absolute(initial,path)==OK,"Test copy unavailable"):return
    for cmd in ["sandbox-import","sandbox-merge"]:
        if not await click(cmd,true):return
        if not check("SHA-256" in note.text and field("cash").text=="711" and field("league").text=="Copa Mar",
            "A changed checked file replaced the draft"):return
    if not check(not FileAccess.file_exists(save_path) and FileAccess.get_sha256(local)==FileAccess.get_sha256(alternate),
        "The editor changed the plain source or a campaign slot"):return
    if not await capture("04-retained.png"):return
    print("GODOT LOCAL FILE REVIEW PASS ",root.size," · changed source, plain legacy, verified export, mismatched open + merge")
    root.close_requested.emit()
