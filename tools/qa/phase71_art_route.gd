extends "career_path_route.gd"

# A campaign launch and isolated reload are mandatory. With --album-check,
# supply the seed 99 travel-50 checkpoint via TERRACE_QA_CAREER_SLOT.
var marks: Dictionary = {}
var previous: Dictionary = {}

func settle() -> void:
    for frame in 3: await process_frame

func faces(reopen: bool) -> bool:
    if not await click("nav-group", true): return false
    var register := node("group-register") as FoldableContainer
    if not check(register != null, "Missing register"): return false
    register.folded = false
    await settle()
    if not await click("group-register-page-1", true): return false
    await settle()
    var list := node("group-register-members") as ItemList
    if not check(list != null and list.item_count == 4, "Expected four regional founders"): return false
    var originals: Dictionary = {}
    var library := OS.get_environment("TERRACE_DEV_LIBRARY")
    if not library.is_absolute_path() or not DirAccess.dir_exists_absolute(library):
        library = OS.get_data_dir().path_join("TERRACE Design Library")
    var single := library.path_join("portraits/founders/global_030.png")
    var valid_single := FileAccess.file_exists(single) and FileAccess.get_sha256(single) == (
        "7c2d28ce97fc4606699cab0887dc5f6e601eb830ca7bdca35da5d0d4a27a508d")
    var files := {"0064":[15,21], "0065":[15,25], "0066":[16,30], "0067":[15,9]}
    for row in list.item_count:
        list.select(row)
        list.item_selected.emit(row)
        await settle()
        var identity: TextureRect
        for image in node("group-register-profile").find_children("*","TextureRect",true,false):
            if image.has_meta("portrait_id"): identity = image as TextureRect
        if not check(identity != null and identity.texture == list.get_item_icon(row), "List and file disagree"): return false
        var id: String = identity.get_meta("portrait_id")
        if not check(files.has(id.right(4)), "Missing regional address"): return false
        var file: Array = files[id.right(4)]
        var earlier := not id.ends_with("0067")
        var expected: bool = not OS.get_cmdline_user_args().has("--without-local-kit") and (
            file[0] == 15 or valid_single)
        if not check((identity.get_meta("portrait_kind") == "photograph") == expected, "Unexpected portrait source for "+id): return false
        if expected and not check(identity.get_meta("portrait_sheet",0)==file[0] and identity.get_meta("portrait_cell",0)==file[1]
            and identity.get_meta("file_photo",false)==earlier and not identity.has_meta("intake_photo_year"), "Incorrect founder file"): return false
        var digest := hash(identity.texture.get_image().get_data())
        if not check(not originals.has(digest), "A regional identity is repeated"): return false
        originals[digest] = id
        if reopen and not check(marks.has(id) and marks[id]==digest, "Photograph changed after reopen"): return false
        marks[id] = digest
        if expected and not reopen and (id.ends_with("0065") or id.ends_with("0067")):
            if not await capture_folio("01-earlier.png" if earlier else "02-founder.png", node("group-register-sheet")): return false
    return check(marks.size()==4, "Missing an identity")

func album(reopen: bool) -> bool:
    if not await click("nav-museum", true) or not await click("read-visits", true): return false
    await settle()
    var list := node("album-index") as ItemList
    if not check(list != null and list.item_count>=40, "Expected a multi-season album"): return false
    var subjects: Dictionary = {}
    var frames: Dictionary = {}
    var originals: Dictionary = {}
    var count := list.item_count if OS.get_cmdline_user_args().has("--album-all") else 30
    for i in count:
        var row := floori(i*(list.item_count-1)/float(count-1))
        list.select(row)
        list.ensure_current_is_visible()
        list.item_selected.emit(row)
        await settle()
        var print_view := node("album-photo") as TextureRect
        var stamp := node("album-open-match")
        if not check(stamp != null and print_view != null and print_view.texture != null and print_view.is_visible_in_tree(),"Missing album print"): return false
        var subject: String = print_view.get_meta("archive_subject")
        var key := str(stamp.get_meta("fixture_id"))
        var file:String=print_view.get_meta("source_key","")
        var mount:=print_view.get_parent()
        if not check(file!="" and not print_view.get_meta("fallback",true) and
            str(mount.get_meta("fixture_id","")).replace("-","")==key.replace("-",""),"Missing image identity"):return false
        originals[file]=true
        if subject=="Ground":
            var plates:={"0001":"compact-english","0002":"italian-curved","0003":"eastern-europe","0004":"modern-arena","0006":"balkan-terrace","0007":"south-american"}
            var address:=str(mount.get_meta("venue_id",""))
            var venue:="modern-arena" if address=="73000000-0000-0008-0081-000000000001" else str(plates.get(address.right(4),""))
            if not check(venue==file,"Wrong ground at "+address):return false
            if not reopen:print("ALBUM SITE ",address," ",file)
        var digest := hash(print_view.texture.get_image().get_data())
        if reopen and not check(previous.has(key) and previous[key]==digest, "Archive print changed on reload"): return false
        previous[key] = digest
        frames[digest] = true
        if not reopen and not subjects.has(subject) and subjects.size()<6:
            if not await capture_folio("visit-"+subject+".png", node("album-spread")): return false
        subjects[subject] = true
    if not check(previous.size()==count,"Duplicate or missing fixture identifier"): return false
    print("ALBUM SAMPLE ", list.item_count," visits · ",count," inspected · ",subjects.keys()," · ",frames.size()," distinct prints · ",originals.size()," source plates")
    return check(subjects.size()>=5 and frames.size()>=8,"Too few distinct historical prints")

func run() -> void:
    var inspect := OS.get_cmdline_user_args().has("--album-check")
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var dir := "terrace-art-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path), "Unsafe test folder"): return
    var source := OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var checksum := ""
    if inspect:
        if not check(source.is_absolute_path() and FileAccess.file_exists(source), "Provide a 50 year career"): return
        checksum = FileAccess.get_sha256(source)
        if not check(DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK and
            DirAccess.copy_absolute(source, save_path) == OK, "Could not isolate checkpoint"):return
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing launcher"):return
    await scene_changed
    await settle()
    if inspect:
        if not await click(choose("Continue campaign","Продолжить кампанию")):return
        var until := Time.get_ticks_msec()+60000
        while node("read-membership")==null and Time.get_ticks_msec()<until: await process_frame
        if not await click("campaign-career-mode", true): return
    else:
        var menu := node("start-format") as OptionButton
        if not check(menu!=null and menu.get_item_index(4)>=0,"Missing regional campaign"): return
        menu.select(menu.get_item_index(4))
        menu.item_selected.emit(menu.selected)
        if not await click(choose("New campaign","Новая кампания")): return
    await settle()
    for reopen in [false,true]:
        if reopen:
            if not await click("campaign-save-command",true) or not await click("campaign-load-command",true):return
            var deadline := Time.get_ticks_msec()+60000
            while current_scene.has_node("campaign-loading") and Time.get_ticks_msec()<deadline: await process_frame
            if not check(not current_scene.has_node("campaign-loading"),"Reload timed out"): return
            await settle()
            if inspect and find_button("nav-museum", true) == null:
                if not await click("campaign-career-mode", true): return
                await settle()
        if inspect:
            if not await album(reopen):return
        else:
            if not await faces(reopen):return
    if inspect and not check(checksum==FileAccess.get_sha256(source),"Original save changed"):return
    print("GODOT ART PASS ",choose("EN","RU"), " · ", "album" if inspect else "regional", " · reload")
    root.close_requested.emit()
