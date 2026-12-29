extends "phase72_founders_route.gd"

# Begin a real linked campaign and visit the two national registers. A fresh
# private slot is mandatory, including for a disabled or damaged art library.
func read_group(title: String, reload: bool) -> bool:
    var by_region:=OS.get_cmdline_user_args().has("--berezina")
    var ba:=OS.get_cmdline_user_args().has("--neretva")
    var es:=OS.get_cmdline_user_args().has("--ibai")
    if not await open_club(title):return false
    await settle_founders()
    var members := node("group-register-members") as ItemList
    if not check(members != null and members.item_count >= 3, "Incomplete opening register "+title):return false
    if by_region:
        var selector:=node("campaign-group") as OptionButton
        var slot:=str(selector.get_item_metadata(selector.selected)).right(12).hex_to_int()
        var paused:=slot in [301,302,303,306,308,309,311]
        if not check((node("office-mandate")!=null)==paused and
            (node("office-read-compact")!=null)==paused and
            (node("office-forecast")!=null)!=paused,"Away forecast contradicts the mandate "+title):return false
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
        if ba:
            var local_words:=node("member-introduction") as Label
            if not check((local_words!=null)==(subject<40600),"Missing or invented public words "+id):return false
            if subject==40100 and not check(choose("Bosnian, Mostar","Боснийская, Мостар") in local_words.text,"Lost multiple names"):return false
            if subject==40101 and not check(choose("Bosniak, Herzegovinian","Босняцкая, Герцеговинская") in local_words.text,"Lost second witness"):return false
        if es:
            var words:=node("member-introduction") as Label
            var has_words:=floori(subject/100.0) in [501,502,507,508]
            if not check((words!=null)==has_words,"Missing or invented Ibai introduction "+id):return false
            if subject in [50100,50101,50700,50701]:
                var favours:=subject in [50100,50701]
                var view:=choose("Regional autonomy — ","Автономия региона — ")+(choose("Support","За") if favours else choose("Oppose","Против"))
                if not check(view in words.text,"Local view assigned by group "+id):return false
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
            if ba and not check(plate==364+4*(floori(subject/100.0)-401)+subject%100,"Mismatched local print"):return false
            if es and not check(plate==420+4*(floori(subject/100.0)-501)+subject%100,"Mismatched Ibai print"):return false
            if subject==10300 and not check(plate==7 and "Teodor Jović" in face.accessibility_name,"Niš founder reassigned"):return false
            if OS.get_cmdline_user_args().has("--print-tone"):
                var print_image:=face.texture.get_image()
                if not check(print_image.get_size()==Vector2i(256,256),"Incorrect print dimensions"):return false
                for y in range(0,256,11):
                    for x in range(0,256,11):
                        var sample:=print_image.get_pixel(x,y)
                        if not check(sample.r8==sample.g8 and sample.g8==sample.b8,"Color print "+str(plate)):return false
            var code := "P-%03d"%plate
            if not check(face.get_meta("portrait_sheet")==17 and plate in (range(420,484) if es else range(364,420) if ba else range(313,361) if by_region else range(1,265)) and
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
            if subject in [10300,10100,10101,20100,20101,30100,30102,30901,30902,40100,40101,40202,40301,40502,41403,50100,50101,50202,50700,50701,50803,51302,51603]:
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
    if OS.get_cmdline_user_args().has("--stored-choice") or OS.get_cmdline_user_args().has("--conflicting-choice"):
        # Synthetic preferences, exclusively in this isolated random profile.
        var pref := "user://circuit-portraits-v1.cfg"
        if not check(not FileAccess.file_exists(pref) and
                DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())==OK,"Cannot create isolated preference"):return
        var setup := ConfigFile.new()
        setup.set_value("plates","30000000-0000-0005-0000-%012x"%20101,267)
        if OS.get_cmdline_user_args().has("--conflicting-choice"):
            setup.set_value("plates","30000000-0000-0005-0000-%012x"%20102,267)
        if not check(setup.save(pref)==OK,"Cannot store synthetic preference"):return
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing launcher"):return
    await scene_changed
    await settle_founders()
    var menu := node("start-format") as OptionButton
    var by_region:=OS.get_cmdline_user_args().has("--berezina")
    var ba:=OS.get_cmdline_user_args().has("--neretva")
    var es:=OS.get_cmdline_user_args().has("--ibai")
    var entry:=12 if es else 11 if ba else 10 if by_region else 8
    if not check(menu!=null and menu.get_item_index(entry)>=0,"Missing country campaign"):return
    menu.select(menu.get_item_index(entry))
    menu.item_selected.emit(menu.selected)
    (node("start-seed") as LineEdit).text = "99"
    if not await click("start-new",true):return
    for i in 12:await process_frame
    if OS.get_cmdline_user_args().has("--portrait-choice"):
        await choose_personal_art()
        return
    var picker := node("campaign-group") as OptionButton
    if not check(picker!=null and picker.item_count>=(16 if es else 14 if ba else 12 if by_region else 67),"Missing groups"):return
    var full := es or ba or by_region or OS.get_cmdline_user_args().has("--all-circuit")
    var focus_nis := OS.get_cmdline_user_args().has("--nis")
    var clubs := []
    for i in picker.item_count:
        var title := picker.get_item_text(i)
        if focus_nis:
            if str(picker.get_item_metadata(i))=="20000000-0000-0005-0000-000000000067":clubs.append(title)
        elif es or by_region or ba:
            var id:=str(picker.get_item_metadata(i))
            var scope:=range(501,517) if es else range(401,415) if ba else range(301,313)
            if id.begins_with("20000000-0000-0005-") and id.right(12).hex_to_int() in scope:clubs.append(title)
        elif "   /   " in title and (full or title.get_slice("   /   ",0) in ["Die Spanschachtel","Peta skela"]):clubs.append(title)
    if not check(clubs.size()==(1 if focus_nis else 16 if es else 14 if ba else 12 if by_region else 67 if full else 2), "Unexpected group count "+str(clubs)):return
    for title in clubs:
        if not await read_group(title,false):return
    if not await click("campaign-save-command",true) or not await click("campaign-load-command",true):return
    var until := Time.get_ticks_msec()+60000
    while current_scene.has_node("campaign-loading") and Time.get_ticks_msec()<until:await process_frame
    if not check(not current_scene.has_node("campaign-loading") and FileAccess.file_exists(save_path),"Missing save or reload"):return
    await settle_founders()
    if (es or by_region or ba) and not check(node("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return
    for title in clubs:
        if not await read_group(title,true):return
    if focus_nis and not check(original.size()==3 and original.has("30000000-0000-0005-0000-00000000283c"),"Incomplete Niš roster"):return
    if full and not check(original.size()==(64 if es else 56 if ba else 48 if by_region else 264),"Incomplete registry"):return
    if es:
        print("GODOT IBAI ART PASS ",choose("EN","RU")," ",root.size," groups=16 people=64 reload=1 art=",pictures)
        root.close_requested.emit()
        return
    if ba:
        print("GODOT NERETVA ART PASS ",choose("EN","RU")," ",root.size," groups=14 people=56 reload=1 art=",pictures)
        root.close_requested.emit()
        return
    if by_region:
        print("GODOT BEREZINA ART PASS ",choose("EN","RU")," ",root.size," groups=12 people=48 reload=1 art=",pictures)
        root.close_requested.emit()
        return
    print("GODOT CIRCUIT ART PASS ",choose("EN","RU")," ",root.size," · ",clubs.size()," groups · ",
        original.size()," identities x 2 · ",pictures," illustrations · ",original.size()-pictures," initials")
    root.close_requested.emit()

func profile_print() -> TextureRect:
    for img in node("career-identity").find_children("*","TextureRect",true,false):
        if img.has_meta("portrait_id"):return img
    return null

func choose_personal_art() -> void:
    if not await click("campaign-career-mode", true):return
    var clubs := node("career-club") as OptionButton
    clubs.select(0)
    clubs.item_selected.emit(0)
    await settle_founders()
    var candidates := node("career-candidate") as OptionButton
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Cora Liebig"):
            candidates.select(i)
            candidates.item_selected.emit(i)
            break
    await settle_founders()
    if not await click(choose("Begin as ", "Начать за: ")+"Cora Liebig"):return
    if not await click("read-personal-profile", true):return
    await settle_founders()
    var print_before := profile_print()
    if OS.get_cmdline_user_args().has("--stored-choice"):
        if not check(print_before!=null and print_before.get_meta("portrait_cell",0)==267,"Stored preference lost at launch"):return
        print("GODOT PORTRAIT STORED PASS · isolated P-267 loaded on cold launch")
        root.close_requested.emit()
        return
    if not check(print_before!=null and print_before.get_meta("portrait_cell",0)==59, "Unexpected original profile"):return
    var before := hash(print_before.texture.get_image().get_data())
    if not await click("portrait-options",true):return
    if not await click("portrait-next",true) or not await click("portrait-previous",true):return
    if not check(hash(profile_print().texture.get_image().get_data())==before,"Browsing assigned a portrait"):return
    var sample := node("portrait-pick-267") as Button
    if OS.get_cmdline_user_args().has("--conflicting-choice"):
        var pref := "user://circuit-portraits-v1.cfg"
        var initial := FileAccess.get_sha256(pref)
        if not await click("portrait-pick-267",true):return
        if not check(hash(profile_print().texture.get_image().get_data())==before and
                initial.length()==64 and FileAccess.get_sha256(pref)==initial and
                text_visible(choose("Could not save this portrait", "Портрет не удалось сохранить")),
                "Conflicting file was applied or overwritten"):return
        print("GODOT PORTRAIT CONFLICT PASS · rejected duplicate without overwrite")
        root.close_requested.emit()
        return
    var alternate := hash(sample.icon.get_image().get_data())
    if not check(alternate!=before,"Copied a default picture"):return
    var draft := choose("Draft","Черновик")
    var scarf := choose("Red scarf","Красный шарф")
    (node("career-citizenships") as LineEdit).text=draft
    (node("career-appearance") as LineEdit).text=scarf
    if not await click("portrait-pick-267",true):return
    await settle_founders()
    if not check((node("career-citizenships") as LineEdit).text==draft and
            (node("career-appearance") as LineEdit).text==scarf,"Lost unsaved profile text"):return
    if not check(hash(profile_print().texture.get_image().get_data())==alternate and
            profile_print().get_meta("portrait_cell",0)==267,"Wrong local portrait"):return
    var cfg := ConfigFile.new()
    var key := str(profile_print().get_meta("portrait_id"))
    if not check(cfg.load("user://circuit-portraits-v1.cfg")==OK and cfg.get_value("plates",key,0)==267,
            "Missing per-character preference"):return
    if not await capture_folio("choice.png",profile_print()):return
    if not await click("campaign-save-command",true) or not await reload_career():return
    if not await click("campaign-career-mode", true):return
    var picker := node("campaign-group") as OptionButton
    var club_name := ""
    for i in picker.item_count:
        if picker.get_item_text(i).begins_with("Die Spanschachtel"):club_name=picker.get_item_text(i)
    if not await open_club(club_name):return
    var members := node("group-register-members") as ItemList
    members.grab_focus()
    await step(KEY_HOME)
    var found := false
    for i in members.item_count:
        if i>0:await step(KEY_DOWN)
        await settle_founders()
        var texture := hash(members.get_item_icon(i).get_image().get_data())
        if members.get_item_text(i)=="Cora Liebig":
            found=true
            if not check(texture==alternate and (node("member-portrait-credit") as Label).text.contains("P-267"),
                    "Profile and membership did not match"):return
            if not await capture_folio("register-choice.png",node("group-register-sheet")):return
        elif not check(texture!=alternate,"Another founder borrowed a reserved print"):return
    if not check(found,"Missing member after career choice"):return
    if not await click("campaign-career-mode",true) or not await click("read-personal-profile", true):return
    await settle_founders()
    if not check(hash(profile_print().texture.get_image().get_data())==alternate and
            (node("career-citizenships") as LineEdit).text=="" and
            (node("career-appearance") as LineEdit).text=="","Choice mutated the campaign or was lost"):return
    if not await click("portrait-options",true) or not await click("portrait-restore",true):return
    await settle_founders()
    cfg.clear()
    if not check(hash(profile_print().texture.get_image().get_data())==before and
            profile_print().get_meta("portrait_cell",0)==59 and cfg.load("user://circuit-portraits-v1.cfg")==OK and
            not cfg.has_section_key("plates",key),"Lost default or override survived reset"):return
    if not await capture_folio("restored.png",profile_print()):return
    if not await click("campaign-career-mode", true):return
    if not await open_club(club_name):return
    members = node("group-register-members") as ItemList
    for i in members.item_count:
        if members.get_item_text(i)=="Cora Liebig" and not check(hash(members.get_item_icon(i).get_image().get_data())==before,
                "Stale portrait remained after reset"):return
    print("GODOT PORTRAIT CHOICE PASS ", choose("EN","RU"), " ",root.size," · P-059 to P-267 to P-059 · retained unsaved edits, local only")
    root.close_requested.emit()
