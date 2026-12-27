extends "phase8_self_route.gd"

func earlier() -> bool:
    var fold:=node("former-homes") as FoldableContainer
    if not check(fold!=null,"Missing earlier address page"):return false
    fold.folded=false
    for i in 4:await process_frame
    return true

func former(n:int,from:String,until:String,city:String,country:String) -> bool:
    var key:="-"+str(n)
    if not await click("former-add",true):return false
    return await fill_field("former-from"+key,from) and await fill_field("former-until"+key,until) and await fill_field("former-city"+key,city) and await fill_field("former-country"+key,country)

func run() -> void:
    var dir:="terrace-before-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Vera Antonova"):return
    if not await click("read-personal-profile",true):return
    if not await fill_field("career-citizenships","France; Brazil") or not await fill_field("career-ancestries","Brittany; Bahia"):return
    if not await click("career-identity-save",true) or not await click("profile-tab-1",true):return
    var before:=await read_pointer_save()
    if not await fill_field("self-birth","Salvador") or not await fill_field("self-region","Quays") or not await click("self-share-place",true):return
    if not await earlier() or not await fill_field("former-origin","Brazil"):return
    if not await former(0,"2004","2008","Recife","Brazil") or not await former(1,"2008","2018","Brest","France"):return
    if not await click("self-commit",true) or not check(before==await read_pointer_save(),"Overlapping periods were saved"):return
    if not await click("former-remove-1",true) or not await former(2,"2011","2018","Brest","France"):return
    if not await capture_folio("01-before.png",node("former-homes")) or not await click("self-commit",true):return
    var saved:=await read_pointer_save()
    if not check(saved.FormatVersion==190 and saved.PersonalCareer.Identity==before.PersonalCareer.Identity and
        saved.Characters==before.Characters and saved.Transactions==before.Transactions and saved.PassportStamps==before.PassportStamps and
        saved.PersonalCareer.Descriptions[0].Description.PreviousHomes.size()==2,"Private declaration changed gameplay or failed to persist"):return
    if not await reload_career() or not await click("read-personal-profile",true) or not await click("profile-sharing",true):return
    var text:=(node("sharing-current") as Label).text
    if not check("Quays" in text and "Brazil" not in text and "Brest" not in text and "Salvador" not in text,"Private cities exposed"):return
    if not await capture("02-public.png") or not await click("read-career-path",true) or not await click("biography-toggle",true):return
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_END)
    if not check(node("former-entry-1")!=null and "Brest" in (node("former-entry-1") as Label).text and
        node("biography-residence").get_meta("address","")=="Kalinovka","Current home or dated memory changed"):return
    if not await capture_folio("03-diary.png",node("career-path")) or not await click("read-personal-profile",true) or not await click("profile-tab-1",true):return
    if not await earlier() or not await click("former-remove-0",true) or not await click("self-commit",true):return
    var after:=await read_pointer_save()
    if not check(after.PersonalCareer.Descriptions.size()==2 and after.PersonalCareer.Descriptions[0]==saved.PersonalCareer.Descriptions[0] and
        after.PersonalCareer.Descriptions[1].Description.PreviousHomes.size()==1,"A later correction rewrote the original"):return
    if not await reload_career() or not check(await read_pointer_save()==after,"Changed on second load"):return
    print("GODOT FORMER HOMES PASS ",root.size," ",choose("EN","RU")," two residences, private correction and disclosure")
    root.close_requested.emit()
