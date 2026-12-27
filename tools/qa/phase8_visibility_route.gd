extends "phase8_self_route.gd"

func show_book() -> bool:
    return await click("read-personal-profile",true) and await click("profile-sharing",true)

func audience(allowed:bool) -> bool:
    var card:=node("sharing-current") as Label
    if not check(card!=null and card.is_visible_in_tree(),"Membership preview missing"):return false
    if not check(choose("Independence from","Независимость от") not in card.text,"An earlier political statement was published"):return false
    return check(("English" in card.text)==allowed and (choose("Volunteering","Волонтёрство") in card.text)==allowed and
        "Italian" not in card.text and "North" not in card.text and "West" not in card.text,"Unexpected disclosure: "+card.text)

func run() -> void:
    var dir:="terrace-sharing-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Nikita Lebedev"):return
    if not await click("read-day",true) or not await click("act-Volunteer",true):return
    if not await click("read-personal-profile",true) or not await fill_field("career-languages","English; Italian"):return
    if not await fill_field("career-citizenships","North; South") or not await fill_field("career-ancestries","West; East"):return
    if not await click("career-identity-save",true) or not await click("profile-sharing",true):return
    var before:=await read_pointer_save()
    if not audience(false) or not check(not before.PersonalCareer.has("Sharing"),"Nonempty defaults"):return
    if not await click("sharing-language-0",true) or not await click("sharing-interest-Community",true):return
    if not audience(false) or not check(before==await read_pointer_save(),"Unsaved choices published"):return
    if not await capture("01-draft.png") or not await click("sharing-save",true):return
    if not audience(true) or not await capture("02-book.png"):return
    var seen:=await read_pointer_save()
    var sharing:Dictionary=seen.PersonalCareer.Sharing
    if not check(seen.FormatVersion==188 and sharing.Languages==["English"],"Wrong format or language"):return
    if not check(sharing.Interests.size()==1 and sharing.Interests[0]==11,"Wrong interest"):return
    if not check(seen.History==before.History and seen.Transactions==before.Transactions,"Disclosure changed records"):return
    if not await reload_career() or not await show_book() or not audience(true):return
    if not await click("profile-tab-2",true):return
    if not check((node("self-preview") as Label).text==(node("sharing-current") as Label).text,"Two public views disagree"):return
    if not await click("profile-sharing",true) or not await click("sharing-clear",true):return
    if not audience(true) or not await click("sharing-save",true) or not audience(false):return
    if not check(await read_pointer_save()==before,"Withdrawal changed private or unrelated data"):return
    if not await reload_career() or not await show_book() or not audience(false):return
    if not check(await read_pointer_save()==before,"Withdrawal failed to preserve the original save"):return
    if not await capture("03-withdrawn.png"):return
    print("GODOT VISIBILITY PASS ",root.size," ",choose("EN","RU")," private defaults, selective disclosure and revocation")
    root.close_requested.emit()
