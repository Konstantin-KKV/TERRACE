extends "phase8_slot_copies_route.gd"

# Copy valid and deliberately damaged JSON from the test output. Only this
# newly generated user:// directory can receive new files or weekly copies.
func run()->void:
    var profile:="terrace-place-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var source:=OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var earlier:=source.get_base_dir().path_join("previous.json")
    var manual:=source.get_base_dir().path_join("manual.json")
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    var first:=save_path+".week-a"
    var second:=save_path+".week-b"
    if not check(source.is_absolute_path() and FileAccess.file_exists(source) and FileAccess.file_exists(earlier)
        and FileAccess.file_exists(manual) and save_path.get_base_dir().get_file()==profile
        and not FileAccess.file_exists(save_path) and not FileAccess.file_exists(first) and not FileAccess.file_exists(second)
        and DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())==OK,"Private file test required"):return
    var manual_hash:=FileAccess.get_sha256(manual)
    var earlier_hash:=FileAccess.get_sha256(earlier)
    var broken_hash:=FileAccess.get_sha256(source)
    if not check(DirAccess.copy_absolute(manual,save_path)==OK and DirAccess.copy_absolute(earlier,first)==OK,"Slot setup"):return
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Start menu"):return
    await scene_changed
    if not await click(choose("Continue campaign","Продолжить кампанию")) or not await ready_button("campaign-load-command"):return
    if not check(DirAccess.copy_absolute(source,save_path)==OK and FileAccess.get_sha256(save_path)==broken_hash,"Expected diagnostic fixture"):return
    if not await click("campaign-load-command",true):return
    var state:=named_control("campaign-status") as Label
    var field:=choose("City","Город")
    if OS.get_cmdline_user_args().has("--association"):field=choose("Region or association","Регион или ассоциация")
    if OS.get_cmdline_user_args().has("--venue"):field=choose("Ground","Стадион")
    for frame in 300:
        if state!=null and field in state.text:break
        await process_frame
    for frame in 8:await process_frame
    var upcoming:=named_control("front-date2") as Button
    if not check(upcoming!=null and "2027" in upcoming.accessibility_name,"Missing year on following season"):return
    if not await capture("01-advice.png"):return
    if not check(state!=null and field in state.text and choose("earlier copy","раннюю копию") in state.text
        and root.get_visible_rect().encloses(state.get_global_rect()) and state.is_visible_in_tree(),"No repair advice in live game"):return
    if not await click("campaign-advance-week",true) or not await click("campaign-advance-week",true):return
    if not check(FileAccess.get_sha256(first)==earlier_hash and not FileAccess.file_exists(second)
        and FileAccess.get_sha256(save_path)==broken_hash,"Failed load rotated over the backup"):return
    if not await leave_slot() or not await click("start-slot-details",true):return
    var panel:=named_control("start-saved-copies") as Window
    if not await push_choice(panel,named_control("slot-recover-1") as Button):return
    if not await ready_button("campaign-save-command"):return
    if not check(FileAccess.get_sha256(save_path)==broken_hash,"Recovery overwrote a slot without manual save"):return
    if not await click("campaign-save-command",true):return
    var decision:=named_control("replace-campaign-save") as ConfirmationDialog
    if not check(decision!=null and decision.visible and FileAccess.get_sha256(save_path)==broken_hash,
        "Expected manual save protection even for a damaged slot"):return
    if not await push_choice(decision,decision.get_ok_button()):return
    if not check(saved_day(save_path)==saved_day(earlier) and saved_day(earlier)!=saved_day(manual)
        and FileAccess.get_sha256(first)==earlier_hash and FileAccess.get_sha256(source)==broken_hash
        and FileAccess.get_sha256(earlier)==earlier_hash and FileAccess.get_sha256(manual)==manual_hash,
        "Expected manual recovery and intact source copies"):return
    if not await capture("02-restored.png"):return
    print("GODOT PLACE REPAIR PASS ",root.size," ",field," ",saved_day(save_path))
    root.close_requested.emit()
