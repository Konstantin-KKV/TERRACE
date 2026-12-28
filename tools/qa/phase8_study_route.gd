extends "phase8_circuit_route.gd"

var folder: String
var original: String

func wait_for(name: String) -> bool:
    for frame in 500:
        if is_instance_valid(current_scene) and named_control(name) != null and named_control("campaign-loading") == null:
            for i in 6:await process_frame
            return true
        await process_frame
    return check(false,"Expected "+name)

func prompt(step:int,done:=false) -> bool:
    var hint := named_control("study-hint") as Label
    if not check(hint != null and hint.is_visible_in_tree(),"No practice guide"):return false
    for frame in 130:
        if hint.get_meta("step",-1)==step and hint.get_meta("complete",false)==done:
            for i in 5:await process_frame
            if not check(root.get_visible_rect().encloses(hint.get_global_rect()),"Guide not visible"):return false
            return true
        await process_frame
    await capture("failure.png")
    return check(false,"Wrong step "+str(hint.get_meta("step",-1))+" expected "+str(step)+" / "+hint.text)

func begin(resume:=false) -> bool:
    if not await wait_for("study-open") or not await click("study-open",true):return false
    var state := bookmark()
    if not await capture("04-resume.png" if resume else "05-replay.png" if not state.is_empty() else "01-list.png"):return false
    if not await click("study-resume-relations" if resume else "study-start-relations",true):return false
    return await wait_for("study-hint")

func bookmark() -> Dictionary:
    var path := folder.path_join("bookmark.json")
    if not FileAccess.file_exists(path):return {}
    return JSON.parse_string(FileAccess.get_file_as_string(path))

func untouched() -> bool:
    for path in ["campaign-save-2.json","campaign-save-3.json","first-banner-v1.json",
        "campaign-save.json.week-a","campaign-save.json.week-b"]:
        if not check(not FileAccess.file_exists(save_path.get_base_dir().path_join(path)),"Leaked into "+path):return false
    return check(original == FileAccess.get_sha256(save_path),"Campaign overwritten")

func run() -> void:
    var profile := "terrace-study-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    folder = ProjectSettings.globalize_path("user://practice-v1/relations")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Unsafe slot"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new"):return
    if not await click("study-open",true) or not await click("study-back",true):return
    if not await click("start-new",true) or not await wait_for("nav-relationships"):return
    if not await click(choose("+1 day","+1 день")):return
    var actual := await read_pointer_save()
    if not check(actual.get("CurrentDate")=="2026-07-02" and named_control("study-hint")==null,"Ordinary save failed"):return
    original = FileAccess.get_sha256(save_path)
    change_scene_to_file("res://StartScene.tscn")
    if not await begin() or not await prompt(0):return
    if not await click("nav-relationships",true) or not await prompt(1) or not await capture("02-map.png"):return
    if not await click("iceberg-review-inquiry",true) or not await prompt(2) or not await capture("03-price.png"):return
    if not await click("relationship-inquiry",true) or not await prompt(3):return
    if not await click("study-guidance",true):return
    if not await click("study-return",true) or not await wait_for("study-open"):return
    var receipt := bookmark()
    if not check(receipt.get("Step")==3 and receipt.get("Complete")==false and untouched(),"Private bookmark missing"):return
    if not await begin(true) or not await prompt(3):return
    if not check((named_control("study-hint") as Label).text.contains(choose("Separate save","Отдельное сохранение")),"Hint preference lost"):return
    if not await click("study-guidance",true) or not await click("nav-relationships",true):return
    if not await click("iceberg-source-open",true) or not await prompt(3,true):return
    if not await capture("05-source.png") or not await click("study-return",true) or not await wait_for("study-open"):return
    if not check(bookmark().get("Complete")==true and untouched(),"No saved completion"):return
    if not await begin() or not await prompt(0):return
    if not await click("study-return",true) or not await wait_for("start-continue"):return
    if not check(bookmark().get("Step")==0 and bookmark().Attempt != receipt.Attempt and untouched(),"Replay reused history"):return
    if OS.get_cmdline_user_args().has("--damage"):
        # Corrupt only this random profile's replay and verify it is never overwritten by the starter world.
        var marker := folder.path_join("bookmark.json")
        var page := FileAccess.get_sha256(marker)
        var slot := folder.path_join("a.json" if bookmark().Bank == 0 else "b.json")
        if not check(FileAccess.file_exists(slot) and folder.get_base_dir().get_base_dir().get_file()==profile,"Wrong profile"):return
        var bad := FileAccess.open(slot,FileAccess.WRITE)
        bad.store_string("{")
        bad.close()
        var torn := FileAccess.get_sha256(slot)
        print("STUDY DAMAGE BEGIN")
        if not await click("study-open",true) or not await click("study-resume-relations",true) or not await wait_for("study-return"):return
        if not check((named_control("study-return") as Button).text==choose("Exit without saving","Выйти без сохранения"),"Corrupt resume allowed to save"):return
        if not await click("campaign-save-command",true) or not await capture("06-corrupt.png"):return
        if not await click("study-return",true) or not await wait_for("start-continue"):return
        if not check(page==FileAccess.get_sha256(marker) and torn==FileAccess.get_sha256(slot) and untouched(),"Failed load modified files"):return
        print("STUDY DAMAGE PRESERVED")
    if not await click("start-continue",true) or not await wait_for("nav-relationships"):return
    if not check(named_control("study-hint")==null and untouched(),"Practice leaked into Continue"):return
    if not await capture("06-return.png"):return
    print("GODOT STUDY PASS ",choose("EN","RU")," ",root.size," isolated=true paid=true restored=true replay=true")
    root.close_requested.emit()
