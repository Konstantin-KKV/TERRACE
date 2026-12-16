extends "phase72_founders_route.gd"

# Begin a real linked campaign and visit the two national registers. A fresh
# private slot is mandatory, including for a disabled or damaged art library.
func read_group(title: String, reload: bool) -> bool:
    if not await open_club(title):return false
    await settle_founders()
    var members := node("group-register-members") as ItemList
    if not check(members != null and members.item_count >= 3, "Incomplete opening register "+title):return false
    members.grab_focus()
    await step(KEY_HOME)
    var local := {}
    for row in members.item_count:
        if row > 0:await step(KEY_DOWN)
        await settle_founders()
        if not check(members.is_selected(row), "Could not select member "+str(row)):return false
        var face: TextureRect
        for img in node("group-register-profile").find_children("*", "TextureRect",true,false):
            if img.has_meta("portrait_id"):face=img as TextureRect
        if not check(face != null and face.is_visible_in_tree() and face.texture != null and face.texture == members.get_item_icon(row),
                "Profile differs from register"):return false
        var id: String = face.get_meta("portrait_id")
        var subject := id.right(12).hex_to_int()
        if not check(id.begins_with("30000000-0000-0005-") and not local.has(id),"Wrong founder "+id):return false
        local[id]=face.texture
        var expect := not OS.get_cmdline_user_args().has("--without-local-kit")
        if OS.get_cmdline_user_args().has("--without-circuit"):expect=false
        if OS.get_cmdline_user_args().has("--damaged-circuit") and subject==10100:expect=false
        var kind := str(face.get_meta("portrait_kind"))
        var credit := node("member-portrait-credit") as Label
        if not check(kind==("illustration" if expect else "initials") and credit!=null and
            not face.has_meta("file_photo") and not face.has_meta("intake_photo_year"), "Incorrect provenance "+id+" · "+kind):return false
        if expect:
            var plate := int(face.get_meta("portrait_cell",0))
            var code := "P-%03d"%plate
            if not check(face.get_meta("portrait_sheet")==17 and plate in range(1,265) and
                credit.text==choose("Illustration · ","Иллюстрация · ")+code and face.accessibility_name.contains(code) and
                credit.tooltip_text.contains(choose("citizenship","гражданстве")), "Wrong credit "+id):return false
        elif not check(credit.text==choose("Initials","Инициалы") and not face.has_meta("portrait_sheet"),
                "Unlabelled fallback"):return false
        var digest := hash(face.texture.get_image().get_data())
        if reload:
            if not check(original.get(id,-1)==digest,"Changed art after reload "+id):return false
        else:
            if not check(not original.has(id),"Duplicate founder "+id):return false
            if expect:
                if not check(not textures.has(digest),"Repeated art "+id):return false
                textures[digest]=id
                pictures+=1
            original[id]=digest
            if subject in [10100,10101,20100,20101]:
                if not await capture_folio("file-%d.png"%subject,node("group-register-sheet")):return false
                var visible := Rect2(Vector2.ZERO,root.get_visible_rect().size)
                if not check(visible.encloses(face.get_global_rect()) and visible.encloses(credit.get_global_rect()),"Clipped credit"):return false
    var seats := 0
    for img in current_scene.find_children("*","TextureRect",true,false):
        var id := str(img.get_meta("portrait_id",""))
        if not local.has(id) or node("group-register").is_ancestor_of(img) or not img.is_visible_in_tree():continue
        if not check(img.texture==local[id],"Inconsistent council plate "+id):return false
        seats+=1
    return check(seats>0,"No council portrait for "+title)

func run() -> void:
    var dir := "terrace-circuit-art-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot required"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing launcher"):return
    await scene_changed
    await settle_founders()
    var menu := node("start-format") as OptionButton
    if not check(menu!=null and menu.get_item_index(8)>=0,"Missing linked campaign"):return
    menu.select(menu.get_item_index(8))
    menu.item_selected.emit(menu.selected)
    (node("start-seed") as LineEdit).text = "99"
    if not await click("start-new",true):return
    for i in 12:await process_frame
    var picker := node("campaign-group") as OptionButton
    if not check(picker!=null and picker.item_count>=67,"Missing groups"):return
    var full := OS.get_cmdline_user_args().has("--all-circuit")
    var clubs := []
    for i in picker.item_count:
        var title := picker.get_item_text(i)
        if "   /   " in title and (full or title.get_slice("   /   ",0) in ["Die Spanschachtel","Peta skela"]):clubs.append(title)
    if not check(clubs.size()==(67 if full else 2), "Unexpected group count "+str(clubs)):return
    for title in clubs:
        if not await read_group(title,false):return
    if not await click("campaign-save-command",true) or not await click("campaign-load-command",true):return
    var until := Time.get_ticks_msec()+60000
    while current_scene.has_node("campaign-loading") and Time.get_ticks_msec()<until:await process_frame
    if not check(not current_scene.has_node("campaign-loading") and FileAccess.file_exists(save_path),"Missing save or reload"):return
    await settle_founders()
    for title in clubs:
        if not await read_group(title,true):return
    if full and not check(original.size()==264,"Incomplete registry"):return
    print("GODOT CIRCUIT ART PASS ",choose("EN","RU")," ",root.size," · ",clubs.size()," groups · ",
        original.size()," identities x 2 · ",pictures," illustrations · ",original.size()-pictures," initials")
    root.close_requested.emit()
