extends "phase72_founders_route.gd"

const SLOTS:=[602,703,802,902,1002,1102,1204,1301,1403,1503,1604]
var expected:=0
var title_on_file:=""
var original_stamp:=0

func review_chair(restored:bool)->bool:
    var picker:=node("campaign-group") as OptionButton
    if not check(picker!=null,"Missing group selector"):return false
    var folder:String="20000000-0000-0005-0000-%012x"%SLOTS[expected]
    for i in picker.item_count:
        if str(picker.get_item_metadata(i))==folder:title_on_file=picker.get_item_text(i)
    if not check(title_on_file!="","Missing intended group "+folder) or not await open_club(title_on_file):return false
    var list:=node("group-register-members") as ItemList
    list.grab_focus()
    await step(KEY_HOME)
    var person:String="30000000-0000-0005-0000-%012x"%(SLOTS[expected]*100)
    for row in list.item_count:
        if row>0:await step(KEY_DOWN)
        await settle_founders()
        var face:TextureRect
        for img in node("group-register-profile").find_children("*","TextureRect",true,false):
            if img.has_meta("portrait_id"):face=img
        if not check(face and face.texture and face.texture==list.get_item_icon(row),"List and profile disagree"):return false
        if face.get_meta("portrait_id")!=person:continue
        var missing:=OS.get_cmdline_user_args().has("--no-chair-art")
        var label:=node("member-portrait-credit") as Label
        var plate:=484+expected
        if not check(label!=null and label.is_visible_in_tree() and
            face.get_meta("portrait_kind","")==("initials" if missing else "illustration") and
            face.get_meta("portrait_cell",0)==(0 if missing else plate) and
            (choose("Initials","Инициалы") if missing else "P-%03d"%plate) in label.text,
            "Missing credit or wrong illustration for "+person):return false
        var seats:=0
        for view in current_scene.find_children("*","TextureRect",true,false):
            if node("group-register").is_ancestor_of(view) or not view.is_visible_in_tree():continue
            if view.get_meta("portrait_id","")!=person:continue
            if not check(view.texture==face.texture,"Seat changed the active print"):return false
            seats+=1
        var stamp:=hash(face.texture.get_image().get_data())
        if not check(seats>0 and (not restored or stamp==original_stamp),"Changed after reload or absent from council"):return false
        original_stamp=stamp
        if not await capture_folio("02-return.png" if restored else "01-founder.png",node("group-register-sheet")):return false
        var clip:Rect2=node("campaign-scroll").get_global_rect()
        return check(clip.encloses(face.get_global_rect()) and clip.encloses(label.get_global_rect()),"Clipped photo or credit")
    return check(false,"Chair missing from register")

func run()->void:
    var args:=OS.get_cmdline_user_args()
    var slot:=-1
    for flag in args:
        if flag.begins_with("--chair="):slot=int(flag.trim_prefix("--chair="))
    expected=SLOTS.find(slot)
    var dir:="terrace-roster-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(expected>=0 and save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),
        "Missing subject or unsafe slot"):return
    russian=args.has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing launcher"):return
    await scene_changed
    await settle_founders()
    var menu:=node("start-format") as OptionButton
    var key:=menu.get_item_index(13+expected)
    if not check(key>=0,"Missing campaign"):return
    menu.select(key)
    menu.item_selected.emit(key)
    (node("start-seed") as LineEdit).text="99"
    if not await click("start-new",true):return
    for i in 12:await process_frame
    if not await review_chair(false):return
    if not await click("campaign-save-command",true) or not await click("campaign-load-command",true):return
    var until:=Time.get_ticks_msec()+60000
    while current_scene.has_node("campaign-loading") and Time.get_ticks_msec()<until:await process_frame
    if not check(not current_scene.has_node("campaign-loading") and FileAccess.file_exists(save_path),"Missing save or reload"):return
    await settle_founders()
    if not await review_chair(true):return
    print("GODOT FOUNDER PASS ",root.size," slot=",slot," plate=",484+expected," active=",not args.has("--no-chair-art"))
    root.close_requested.emit()
