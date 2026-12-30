extends "phase8_self_route.gd"

func applicant(person:String) -> bool:
    person=pilot_spelling(person)
    var picker:=node("career-candidate") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i).begins_with(person):
            picker.select(i)
            picker.item_selected.emit(i)
            for k in 6:await process_frame
            return true
    return check(false,"Missing candidate "+person)

func edit() -> bool:
    var fold:=node("application-details") as FoldableContainer
    if not check(fold!=null,"Missing application"):return false
    fold.folded=false
    for frame in 5:await process_frame
    return true

func run() -> void:
    var dir:="terrace-profile-start-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await click("start-new",true) or not await click("campaign-career-mode",true):return
    if not await applicant("Vera Antonova") or not await edit() or not await fill_field("application-given","First"):return
    if not await applicant("Nikita Lebedev") or not await edit():return
    if not check((node("application-given") as LineEdit).text=="","Draft transferred to another candidate"):return
    if not await fill_field("application-given","Alex") or not await fill_field("application-family","Mora"):return
    if not await fill_field("application-hometown","Lyon") or not await fill_field("application-birth","Salvador"):return
    if not await fill_field("application-origin","Brazil") or not await fill_field("application-citizenships","France; Brazil"):return
    if not await fill_field("application-roots","Brittany; Bahia") or not await fill_field("application-languages","French; Italian"):return
    if not await fill_field("application-appearance","Blue coat") or not await click("application-share",true):return
    var unchanged:=await read_pointer_save()
    if not await click("application-start",true):return
    if not check(node("application-warning")!=null and node("application-warning").is_visible_in_tree() and
        unchanged==await read_pointer_save(),"Invalid profile started or paid"):return
    if not await fill_field("application-nickname","Pier") or not await option("application-goal",10):return
    if not await option("application-portrait",3) or not await option("career-opening",1):return
    for frame in 6:await process_frame
    if not await edit() or not check((node("application-given") as LineEdit).text=="Alex" and
        (node("application-portrait") as OptionButton).get_selected_id()==267,"Terms erased private draft"):return
    if not check("Alex Mora" in (node("application-start") as Button).text,"Start button lost the private name"):return
    var current:=node("application-goal") as OptionButton
    if not check(current.get_item_text(current.selected) in (node("opening-goal") as Label).text and
        node("opening-languages").is_visible_in_tree() and "French, Italian" in (node("opening-languages") as Label).text and
        (node("opening-hours-1") as Label).text=="5" and "22" in (node("opening-pay") as Label).text,
        "Editing identity or contract left a stale first week"):return
    if not await capture_folio("01-register.png",node("application-details")):return
    if not await click("application-start",true):return
    var data:=await read_pointer_save()
    if not check(data.get("FormatVersion",0)==191 and data.get("PersonalCareer")!=null,"Career did not start"):return
    var c:Dictionary=data.PersonalCareer
    if not check(c.Aims[0].Aim==10 and c.Portraits[0].Number==267 and c.Names[0].Nickname=="Pier" and c.Names[0].Public and
        c.Descriptions[0].Description.PrivateNames.Hometown=="Lyon" and c.Identity.Citizenships==["France","Brazil"] and
        c.Opening==1 and data.Characters==unchanged.Characters and data.Transactions.size()==unchanged.Transactions.size()+1,
        "Lost a detail or changed the cast or starting balance"):return
    if not await reload_career() or not await click("read-career-path",true) or not await click("biography-toggle",true):return
    var rows:=node("career-path-events") as ItemList
    rows.grab_focus()
    await step(KEY_END)
    if not check((node("biography-holder") as Label).text=="Alex Mora" and
        "Pier" in (node("biography-alias") as Label).text and node("biography-goal")!=null,"Name, signature or ambition lost"):return
    if not await capture_folio("02-goal.png",node("career-path")) or not await click("read-personal-profile",true):return
    if not await click("profile-sharing",true):return
    var visible:=(node("sharing-current") as Label).text
    if not check("Mora" not in visible and "French" not in visible and "Lyon" not in visible,"Private particulars leaked"):return
    if not await click("profile-tab-1",true) or not await fill_field("self-region","Quays") or not await click("self-commit",true):return
    var updated:=await read_pointer_save()
    if not check(updated.PersonalCareer.Descriptions.back().Description.PrivateNames==c.Descriptions[0].Description.PrivateNames,
        "Editing location removed the name"):return
    if not await reload_career() or not check(updated==await read_pointer_save(),"Changed after second load"):return
    print("GODOT APPLICATION PASS ",root.size," ",choose("EN","RU")," private name, goals, portrait, trainee, stable identity")
    root.close_requested.emit()
