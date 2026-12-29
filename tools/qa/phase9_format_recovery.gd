extends "phase8_slot_copies_route.gd"

func run()->void:
    var profile:="terrace-format-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    russian=OS.get_cmdline_user_args().has("--language=ru")
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    var copy:=save_path+".before-format"
    var source:=OS.get_environment("TERRACE_QA_CAREER_SLOT")
    if not check(source.is_absolute_path() and FileAccess.file_exists(source) and save_path.get_base_dir().get_file()==profile
        and not FileAccess.file_exists(save_path) and not FileAccess.file_exists(copy),"Isolated charter source required"):return
    var initial:=FileAccess.get_sha256(source)
    if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())==OK
        and DirAccess.copy_absolute(source,save_path)==OK,"Could not seed private slot"):return
    var prior:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(save_path))
    if not check(prior.FormatVersion==16 and prior.CurrentDate=="2026-07-02","Use prior-applied"):return
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    if not await ready_button("start-continue") or not await click("start-continue",true):return
    if not await ready_button("nav-group") or not await click("nav-group",true) or not await click("read-constitution",true):return
    var choice:=named_control("assembly-governance-kind") as OptionButton
    choice.select(0)
    choice.item_selected.emit(0)
    for frame in 6:await process_frame
    if not await click("charter-submit",true):return
    if not check(FileAccess.get_sha256(save_path)==initial and not FileAccess.file_exists(copy),"Early disk mutation"):return
    if not await click("campaign-save-command",true):return
    var advanced:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(save_path))
    if not check(advanced.FormatVersion==293 and advanced.CharterMotions.size()==1 and advanced.Transactions==prior.Transactions
        and FileAccess.get_sha256(copy)==initial,"Missing exact format rollback or changed ledger"):return
    if not await capture("01-upgrade.png"):return
    if not await click("campaign-save-command",true):return
    var main:=FileAccess.get_sha256(save_path)
    if not check(FileAccess.get_sha256(copy)==initial,"Ordinary save rotated the format copy"):return
    if not await leave_slot() or not await click("start-slot-details",true):return
    var panel:=named_control("start-saved-copies") as Window
    var recover:=named_control("slot-recover-3") as Button
    if not check(recover!=null and choose("format","формата") in recover.text,"Missing format recovery"):return
    var label:=named_control("slot-copy-detail-3") as Label
    if not check(label!=null and choose("Format 16","Формат 16") in label.text and "North Stand Collective" in label.text
        and choose("Format 293","Формат 293") in (named_control("slot-manual-detail") as Label).text,
        "Recovery preview crossed formats"):return
    recover.grab_focus()
    for frame in 8:await process_frame
    if not await capture("02-recover.png"):return
    if not await push_choice(panel,recover) or not await ready_button("nav-group"):return
    if not await click("nav-group",true) or not await click("read-constitution",true):return
    if not check(not (named_control("assembly-governance-kind") as OptionButton).disabled,"Newer motion leaked into earlier save"):return
    if not await click("campaign-save-command",true):return
    var dialog:=named_control("replace-campaign-save") as ConfirmationDialog
    if not check(dialog!=null and dialog.visible,"Recovered copy would overwrite manual without a decision"):return
    if not await push_choice(dialog,dialog.get_cancel_button()):return
    if not check(FileAccess.get_sha256(save_path)==main and FileAccess.get_sha256(copy)==initial and
        FileAccess.get_sha256(source)==initial,"Cancel changed evidence"):return
    if not await capture("03-restored.png"):return
    if not await click("campaign-load-command",true):return
    if not await click("nav-group",true) or not await click("read-constitution",true):return
    if not check((named_control("assembly-governance-kind") as OptionButton).disabled,"Manual motion missing after retry"):return
    if not await capture("04-manual.png"):return
    print("GODOT FORMAT PASS ",choose("EN","RU"), " 16->293 backup=exact cancelled=1 manual=preserved")
    root.close_requested.emit()
