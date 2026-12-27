extends "phase8_sandbox_route.gd"

func pick(files:OptionButton,prefix:String)->bool:
    for i in files.item_count:
        if files.get_item_text(i).begins_with(prefix):
            files.select(i)
            files.item_selected.emit(i)
            await process_frame
            return true
    return check(false,"Lost module "+prefix)

func run()->void:
    var profile:="terrace-packs-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    var dir:=ProjectSettings.globalize_path("user://worlds")
    if not check(save_path.get_base_dir().get_file()==profile and not DirAccess.dir_exists_absolute(dir)
        and not FileAccess.file_exists(save_path),"Not an isolated world"):return
    var folder:=OS.get_environment("TERRACE_QA_PACK_SOURCE")
    var legacy:=dir.path_join("original.json")
    if not check(folder.is_absolute_path() and DirAccess.make_dir_recursive_absolute(dir)==OK and
        DirAccess.copy_absolute(folder.path_join("original.json"),legacy)==OK,"Missing legacy world"):return
    var hash:=FileAccess.get_sha256(legacy)
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing start scene"):return
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true) or not await click("sandbox-import",true):return
    var note:=named_control("sandbox-note") as Label
    var files:=named_control("sandbox-file") as OptionButton
    if not check("v1" in note.text and files.item_count==1,"Migration indication missing"):return
    if not await click("sandbox-league-copy",true):return
    await set_choice("country",1)
    if not await click("sandbox-league-copy",true):return
    if not check(files.item_count==3,"League extraction failed"):return
    if not await pick(files,"league-9001") or not await click("sandbox-import",true):return
    var countries:=named_control("sandbox-country") as OptionButton
    if countries.item_count==2 and not await click("sandbox-import",true):return
    if not check(countries.item_count==1,"Could not open a single league"):return
    var old_title:=field("league").text
    field("league").text=choose("Late Kickoff","Вечерняя лига")
    if not await click("sandbox-merge",true):return
    if not check(choose("already","уже") in note.text and countries.item_count==1 and field("league").text!=old_title,
        "An ID collision displaced edits"):return
    if not await capture("01-collision.png") or not await pick(files,"league-9002"):return
    if not await click("sandbox-merge",true):return
    if not check(countries.item_count==2 and field("league").text!=old_title,"Lost edited local league"):return
    if not await capture("02-combined.png") or not await click("sandbox-export",true):return
    if not check(files.item_count==4 and not FileAccess.file_exists(save_path),"Draft wrote a campaign"):return
    if not await click("sandbox-play",true):return
    for frame in 14:await process_frame
    if not await click(choose("+1 day","+1 день")):return
    var state:=await read_pointer_save()
    var c:Dictionary=state.Sandbox.Countries[0]
    if not check(state.Sandbox.Version==2 and state.Sandbox.StartCountry==9001 and state.Sandbox.StartEnd==3 and
        c.Register.Namespace=="terrace.local/1/9001" and c.Register.FoundingTitle==old_title and
        c.League!=old_title and state.Fixtures.size()==36 and FileAccess.get_sha256(legacy)==hash,"Lost world lineage"):return
    if not await capture("03-playing.png"):return
    print("GODOT LOCAL MODULES PASS ",c.League," ",c.Register.Namespace," from ",old_title)
    root.close_requested.emit()
