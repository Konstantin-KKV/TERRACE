extends "career_path_route.gd"

# New pyramid campaign and a real save/load pair. The setup selectors
# use selection signals. Each row is then visited with keyboard input.
const CLUBS := ["The Customs House Stand", "Orchard Hill Collective", "The Lockkeepers",
    "Vineyard Road End", "Workshop Gate Assembly", "Kiln Road Neighbours", "The Last Tram",
    "Meadow Gate Circle", "Los del Andén", "La Loma", "Taller del Norte", "El Mercado"]
var original: Dictionary = {}
var textures: Dictionary = {}
var pictures := 0
var loose := 0
var timings: Array[int] = []
var intervals: Array[int] = []
var last_frame := 0

func sample_frame() -> void:
    if last_frame > 0:
        var now := Time.get_ticks_usec()
        intervals.append(now-last_frame)
        last_frame = now

func settle_founders() -> void:
    for frame in 3: await process_frame

func open_club(title: String) -> bool:
    var picker := node("campaign-group") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i) != title: continue
        picker.select(i)
        picker.item_selected.emit(i)
        await settle_founders()
        if not await click("nav-group", true): return false
        var fold := node("group-register") as FoldableContainer
        if not check(fold != null and fold.is_visible_in_tree(),"Missing register "+title):return false
        if fold.folded:
            fold.grab_focus()
            await step(KEY_ENTER)
        if not check(not fold.folded, "Cannot unfold "+title): return false
        await settle_founders()
        return await click("group-register-page-1",true)
    return check(false,"Missing organization "+title)

func read_club(index: int, reload: bool) -> bool:
    if not await open_club(CLUBS[index]):return false
    await settle_founders()
    var members := node("group-register-members") as ItemList
    if not check(members != null and members.item_count == 4, "Expected four founders"): return false
    members.grab_focus()
    await step(KEY_HOME)
    var visited: Dictionary = {}
    var readings: Dictionary = {}
    for row in 4:
        var start := Time.get_ticks_usec()
        if row > 0:
            last_frame = start
            await step(KEY_DOWN)
        await settle_founders()
        last_frame = 0
        if row > 0: timings.append(Time.get_ticks_usec()-start)
        if not check(members.is_selected(row), "Keyboard did not select row "+str(row)): return false
        var face: TextureRect
        for img in node("group-register-profile").find_children("*", "TextureRect",true,false):
            if img.has_meta("portrait_id"): face=img as TextureRect
        if not check(face != null and face.is_visible_in_tree() and face.texture != null and face.texture == members.get_item_icon(row),
                "Profile differs from register"):return false
        var id: String = face.get_meta("portrait_id")
        var subject := id.right(12).hex_to_int()
        if not check(id.begins_with("30000000-0000-0005-") and subject in range((index+1)*100,(index+1)*100+4) and not visited.has(id),
                "Wrong identity "+id): return false
        visited[id]=true
        var extra := subject % 100 == 2 and subject != 802
        var expect := not OS.get_cmdline_user_args().has("--without-local-kit")
        if extra and OS.get_cmdline_user_args().has("--without-singles"): expect=false
        if subject==102 and OS.get_cmdline_user_args().has("--damaged-single"): expect=false
        var kind := str(face.get_meta("portrait_kind"))
        if not check(kind == ("photograph" if expect else "initials"),"Wrong file kind for "+id+" · "+kind):return false
        if expect and not check(face.get_meta("portrait_sheet")== (16 if extra else 15) and
                bool(face.get_meta("file_photo",false))==(subject%100 != 3) and not face.has_meta("intake_photo_year"),
                "Incorrect provenance for "+id):return false
        var digest := hash(face.texture.get_image().get_data())
        if reload:
            if not check(original.get(id,-1)==digest,"Changed file after reload "+id): return false
        else:
            if not check(not original.has(id),"Reused founder ID"):return false
            if expect:
                if not check(not textures.has(digest),"Repeated private image "+id):return false
                textures[digest]=id
                pictures+=1
                if extra: loose+=1
            original[id]=digest
            if subject in [100,102,900]:
                if not await capture_folio("file-%d.png"%subject,node("group-register-sheet")):return false
                var visible := Rect2(Vector2.ZERO,root.get_visible_rect().size)
                if not check(visible.encloses(face.get_global_rect()),"Portrait clipped at "+str(visible)):return false
        readings[id]=face.texture
    var seats := 0
    for img in current_scene.find_children("*","TextureRect",true,false):
        var id := str(img.get_meta("portrait_id",""))
        if not readings.has(id) or node("group-register").is_ancestor_of(img) or not img.is_visible_in_tree():continue
        if not check(img.texture==readings[id],"Inconsistent council plate "+id):return false
        seats+=1
    if not check(seats>0,"No council portrait for "+CLUBS[index]):return false
    if index == 0:
        if not reload:
            if not await capture_folio("assembly.png",node("council-speaker")):return false
            if not await click("read-minutes",true):return false
            await settle_founders()
            if not await capture_folio("empty-motion.png",node("minutes-binding")):return false
            if not await click("minutes-review-club-funded-materials",true):return false
            if not await click("assembly-raise-club-funded-materials",true):return false
        if not await click("read-minutes",true):return false
        await settle_founders()
        var archived: Dictionary = {}
        for img in current_scene.find_children("*","TextureRect",true,false):
            var id := str(img.get_meta("portrait_id",""))
            if img.is_visible_in_tree() and readings.has(id):
                if not check(img.texture==readings[id],"Inconsistent minutes "+id):return false
                archived[id]=true
        if not check(archived.size()==4, "Missing portraits on the recorded motion"):return false
        if not await capture_folio("motion-after.png" if reload else "motion-before.png",node("minutes-binding")):return false
        if not await click("minutes-to-agenda",true):return false
    return true

func run() -> void:
    process_frame.connect(sample_frame)
    var dir := "terrace-founder-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot required"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var older := OS.get_cmdline_user_args().has("--legacy-founders")
    var source := OS.get_environment("TERRACE_QA_FOUNDER_SLOT")
    var original_sha := ""
    if older:
        if not check(source.is_absolute_path() and FileAccess.file_exists(source),"Supply an untouched regional slot"):return
        original_sha = FileAccess.get_sha256(source)
        if not check(original_sha.length()==64 and DirAccess.make_dir_recursive_absolute(save_path.get_base_dir()) == OK and
                DirAccess.copy_absolute(source,save_path)==OK and FileAccess.get_sha256(save_path)==original_sha,
                "Could not isolate original campaign"):return
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing launcher"):return
    await scene_changed
    await settle_founders()
    if older:
        if not await click(choose("Continue campaign","Продолжить кампанию")):return
        var deadline := Time.get_ticks_msec()+60000
        while (node("campaign-group")==null or current_scene.has_node("campaign-loading")) and Time.get_ticks_msec()<deadline:
            await process_frame
        if not check(node("campaign-group")!=null and not current_scene.has_node("campaign-loading"),"Legacy load timed out"):return
    else:
        var menu := node("start-format") as OptionButton
        if not check(menu!=null and menu.get_item_index(5)>=0,"Missing pyramid campaign"):return
        menu.select(menu.get_item_index(5))
        menu.item_selected.emit(menu.selected)
        if not await click(choose("New campaign","Новая кампания")): return
    await settle_founders()
    for i in CLUBS.size():
        if not await read_club(i,false):return
    if not await click("campaign-save-command",true) or not await click("campaign-load-command",true):return
    var until := Time.get_ticks_msec()+60000
    while current_scene.has_node("campaign-loading") and Time.get_ticks_msec()<until:await process_frame
    if not check(not current_scene.has_node("campaign-loading") and FileAccess.file_exists(save_path),"Missing save or reload"):return
    await settle_founders()
    for i in CLUBS.size():
        if not await read_club(i,true):return
    if not check(original.size()==48,"Incomplete registry"):return
    if older:
        if not check(original_sha==FileAccess.get_sha256(source),"Original save changed"):return
        print("FOUNDER LEGACY PASS ",original_sha)
    timings.sort()
    intervals.sort()
    print("FRAME INTERVALS us ",intervals.size()," p50/p95 ",intervals[intervals.size()/2],"/",intervals[floori(intervals.size()*.95)])
    print("GODOT FOUNDERS PASS ",choose("EN","RU")," ",root.size, " 48 identities x 2 · ",pictures," photos · ",loose,
        " singles · 72 selection times (input and settling frames) p50/p95 us ",timings[36],"/",timings[68])
    root.close_requested.emit()
