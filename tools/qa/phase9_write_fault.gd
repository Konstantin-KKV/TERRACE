extends "phase8_slot_copies_route.gd"

func run()->void:
    var profile:="terrace-write-fault-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    russian=OS.get_cmdline_user_args().has("--language=ru")
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path) and
        not DirAccess.dir_exists_absolute(save_path.get_base_dir()),"Expected an unused profile"):return
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    if not await ready_button("start-new") or not await click("start-new",true):return
    if not await ready_button("campaign-save-command"):return
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for i in 5:await process_frame
    var folder:=save_path.get_base_dir()
    if not check(DirAccess.make_dir_recursive_absolute(save_path)==OK,"Could not simulate an occupied target"):return
    if not await click("campaign-save-command",true):return
    var status:=named_control("campaign-status") as Label
    if not check(not FileAccess.file_exists(save_path) and choose("Could not save","Не удалось сохранить") in status.text
        and not (folder in status.text),"Failed manual save was hidden or revealed a private path"):return
    if not await capture("01-blocked.png"):return
    if not check(DirAccess.rename_absolute(save_path,save_path+".manual-obstruction")==OK,"Could not clear private collision"):return
    if not await click("campaign-save-command",true):return
    var initial:=FileAccess.get_sha256(save_path)
    var first:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var week:=save_path+".week-a"
    if not check(initial.length()==64 and first.CurrentDate=="2026-07-01" and
        DirAccess.make_dir_absolute(week)==OK,"Manual retry or weekly setup failed"):return
    if not await click("campaign-advance-week",true):return
    var alert:=named_control("checkpoint-failed") as AcceptDialog
    if not check(alert and alert.visible and choose("Autosave paused","Автосохранение приостановлено") in alert.title and
        FileAccess.get_sha256(save_path)==initial and not FileAccess.file_exists(week),"No visible weekly failure or manual save changed"):return
    if not await capture("02-week.png"):return
    var explanation:=alert.get_label()
    if not check(alert.get_ok_button().has_focus() and explanation.get_theme_color("font_color").get_luminance()>0.60
        and explanation.get_visible_line_count()==explanation.get_line_count()
        and alert.get_visible_rect().encloses(explanation.get_global_rect()),
        "An unreadable or unfocused error blocked a manual retry"):return
    if not await push_choice(alert,alert.get_ok_button()):return
    if not check(DirAccess.rename_absolute(week,week+".week-obstruction")==OK,"Could not clear weekly collision"):return
    if not await click("campaign-save-command",true):return
    var retry:=FileAccess.get_sha256(save_path)
    var recovered:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(save_path))
    if not check(initial!=retry and recovered.CurrentDate=="2026-07-08","Manual retry did not retain play"):return
    if not await click("campaign-advance-week",true):return
    if not check(FileAccess.get_sha256(save_path)==retry and FileAccess.file_exists(week)
        and not FileAccess.file_exists(save_path+".week-b") and saved_day(week)=="2026-07-15",
        "Weekly rotation did not safely resume"):return
    if not await capture("03-resume.png"):return
    if not await leave_slot() or not await click("start-continue",true):return
    if not await ready_button("campaign-advance-day") or not await click("campaign-save-command",true):return
    var loaded:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(save_path))
    if not check(loaded==recovered,"Reload used automatic copy or mutated manual state"):return
    print("GODOT WRITE FAULT PASS ",choose("EN","RU")," manual=2 weekly=2 restart=1")
    root.close_requested.emit()
