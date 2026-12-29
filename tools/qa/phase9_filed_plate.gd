extends "phase8_platform_route.gd"

func subject_face(page:String,id:String)->TextureRect:
    for pic in node(page).find_children("*","TextureRect",true,false):
        if pic.is_visible_in_tree() and pic.get_meta("portrait_id","")==id:return pic
    return null

func contribution(before:Dictionary)->bool:
    var owner:String=before.PersonalCareer.CharacterId.Value
    var missing:=OS.get_cmdline_user_args().has("--missing")
    if not check(before.PersonalCareer.Identity.Citizenships.size()==2 and before.PersonalCareer.Identity.Ancestries.size()==2 and
        before.PersonalCareer.Portraits.back().Number==267,"Expected mixed background and P-267"):return false
    if not await click("read-personal-profile",true):return false
    var face:=subject_face("career-identity",owner)
    if not check(face and face.texture,"Missing profile image"):return false
    var kind:String=face.get_meta("portrait_kind","")
    var stamp:=hash(face.texture.get_image().get_data())
    if not await capture_folio("01-profile.png",face):return false
    print("SAVED CHOICE ",kind," ",face.get_meta("portrait_cell",0))
    if not check(kind==("initials" if missing else "illustration") and
        face.get_meta("portrait_cell",0)==(0 if missing else 267),"An unavailable choice became another face"):return false
    var label:=platform_control("portrait-missing") as Label
    if not check(("P-267" in label.text if label else false)==missing,
        "An absent choice needs its own file number"):return false
    if not await click("read-career-path",true) or not await click("biography-toggle",true):return false
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_END)
    for frame in 5:await process_frame
    var cover:=node("biography-cover") as TextureRect
    if not check(cover and cover.texture and cover.get_meta("plate",0)==267 and
        hash(cover.texture.get_image().get_data())==stamp,"Biography changed identity or left a blank square"):return false
    if not await capture_folio("02-latest.png",cover):return false
    await step(KEY_UP)
    for frame in 4:await process_frame
    if not check(cover.get_meta("plate",0)==266 and cover.texture and
        hash(cover.texture.get_image().get_data())!=stamp and node("portrait-record") and
        node("portrait-record").get_meta("plate",0)==266,"Retconned an earlier print"):return false
    if not await capture_folio("03-prior.png",cover):return false
    if not await click("campaign-career-mode",true) or not await click("nav-group",true):return false
    var register:=node("group-register") as FoldableContainer
    if register.folded:
        register.grab_focus()
        await step(KEY_SPACE)
    if not await click("group-register-page-1",true):return false
    var members:=node("group-register-members") as ItemList
    members.grab_focus()
    await step(KEY_HOME)
    for row in members.item_count:
        if row>0:await step(KEY_DOWN)
        for frame in 4:await process_frame
        face=subject_face("group-register-profile",owner)
        if face:break
    if not check(face and face.texture and face.get_meta("portrait_kind","")==kind and
        hash(face.texture.get_image().get_data())==stamp,"Council changed the saved portrait"):return false
    var seats:=0
    for img in current_scene.find_children("*","TextureRect",true,false):
        if register.is_ancestor_of(img) or not img.is_visible_in_tree() or img.get_meta("portrait_id","")!=owner:continue
        if not check(img.texture==face.texture,"Changing views changed the council image"):return false
        seats+=1
    var credit:=node("member-portrait-credit") as Label
    var icon:=members.get_item_icon(members.get_selected_items()[0])
    if not check(seats>0 and icon==face.texture and credit and
        (choose("Initials","Инициалы") in credit.text if missing else "P-267" in credit.text),
        "Register thumbnail, credit or actual seat missing"):return false
    if not await capture_folio("04-register.png",face):return false
    if not await click("campaign-career-mode",true):return false
    if not check(before==await read_pointer_save(),"Reading identity changed the save"):return false
    if not await reload_career() or not await click("read-personal-profile",true):return false
    face=subject_face("career-identity",owner)
    if not check(face and hash(face.texture.get_image().get_data())==stamp and before==await read_pointer_save(),
        "Lost a campaign print or mixed identity on reload"):return false
    if missing:
        if not await click("portrait-options",true) or not await click("portrait-restore",true):return false
        for frame in 5:await process_frame
        face=subject_face("career-identity",owner)
        if not check(face and face.get_meta("portrait_kind","")=="photograph" and
            not platform_control("portrait-missing"),"Original photograph restored with a stale missing notice"):return false
        var restored:=await read_pointer_save()
        var choices:Array=restored.PersonalCareer.Portraits
        if not check(choices.size()==3 and choices.back().Number==0 and choices[1].Number==267 and
            restored.PersonalCareer.Identity==before.PersonalCareer.Identity and before.Transactions==restored.Transactions,
            "Explicit restore erased history or edited the person"):return false
        if not await reload_career() or not await click("read-personal-profile",true):return false
        if not check(not platform_control("portrait-missing") and restored==await read_pointer_save(),
            "Withdrawal did not survive load"):return false
        if not await capture_folio("05-restored.png",subject_face("career-identity",owner)):return false
    print("GODOT PORTRAIT FILE PASS ",root.size," missing=",missing," source=",kind)
    return true
