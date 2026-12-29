extends "phase8_slot_copies_route.gd"

func run()->void:
    var profile:="terrace-edit-conflict-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    russian=OS.get_cmdline_user_args().has("--language=ru")
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private manual required"):return
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    if not await ready_button("start-new") or not await click("start-new",true):return
    if not await ready_button("campaign-save-command") or not await click("campaign-save-command",true):return
    var first:=FileAccess.get_file_as_string(save_path)
    if not check(first.length()>0 and saved_day(save_path)=="2026-07-01","No reference slot"):return
    if not await click("campaign-advance-day",true):return
    # Another writer in this disposable profile has published a different
    # serialization of the original day. Rejection must preserve it exactly.
    var other:=FileAccess.open(save_path,FileAccess.WRITE)
    if not check(other!=null,"Private slot unavailable"):return
    other.store_string(first+"  ")
    other.close()
    var external:=FileAccess.get_sha256(save_path)
    if not await click("campaign-save-command",true):return
    var status:=named_control("campaign-status") as Label
    if not check(status and choose("changed outside","изменился вне") in status.text and
        FileAccess.get_sha256(save_path)==external,"Stale writer replaced the outside edit"):return
    if not await capture("01-conflict.png") or not await click("campaign-advance-week",true):return
    if not check(not FileAccess.file_exists(save_path+".week-a") and not FileAccess.file_exists(save_path+".week-b") and
        FileAccess.get_sha256(save_path)==external,"Automatic copy bypassed the conflict"):return
    if not await click("campaign-load-command",true):return
    for i in 12:await process_frame
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return
    if not check(saved_day(save_path)=="2026-07-02" and not FileAccess.file_exists(save_path+".before-format"),
        "Explicit reload could not resume writing"):return
    if not await capture("02-retry.png"):return
    print("GODOT SLOT CONFLICT PASS ",choose("EN","RU")," blocked=1 weekly=0 reload=1")
    root.close_requested.emit()
