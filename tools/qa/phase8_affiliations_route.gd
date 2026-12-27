extends "phase8_visibility_route.gd"

func published(yes:bool) -> bool:
    var card:=node("sharing-current") as Label
    if not check(card!=null and card.is_visible_in_tree(),"No membership card"):return false
    return check(("Юг" in card.text)==yes and ("Canal" in card.text)==yes and
        "North" not in card.text and "Hills" not in card.text and "Port" not in card.text and
        "Union" not in card.text,"Wrong facts in book: "+card.text)

func run() -> void:
    var dir:="terrace-affiliations-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await career_open("Nikita Lebedev"):return
    if not await click("read-personal-profile",true):return
    if not await fill_field("career-citizenships","North; Юг") or not await fill_field("career-ancestries","Hills"):return
    if not await click("career-identity-save",true) or not await click("profile-tab-1",true):return
    if not await fill_field("self-nation","Union") or not await fill_field("self-culture","Canal; Port"):return
    if not await click("self-commit",true) or not await click("profile-sharing",true):return
    var before:=await read_pointer_save()
    if not published(false) or not await click("sharing-citizenship-1",true) or not await click("sharing-culture-0",true):return
    if not published(false) or not check(before==await read_pointer_save(),"Unconfirmed disclosure"):return
    if not await click("sharing-save",true) or not published(true) or not await capture("01-book.png"):return
    var seen:=await read_pointer_save()
    var sharing:Dictionary=seen.PersonalCareer.Sharing
    if not check(seen.FormatVersion==213 and sharing.Cultures==["Canal"] and sharing.Citizenships==["Юг"],"Stored choices differ"):return
    if not await reload_career() or not await show_book() or not published(true):return
    if not await click("profile-tab-2",true) or not check((node("self-preview") as Label).text==(node("sharing-current") as Label).text,"Mismatch after load"):return
    if not await click("profile-sharing",true) or not await click("sharing-clear",true) or not published(true):return
    if not await click("sharing-save",true) or not published(false):return
    if not check(before==await read_pointer_save(),"Private state changed before reload"):return
    if not await reload_career() or not await show_book() or not published(false):return
    if not check(before==await read_pointer_save(),"Revocation changed private particulars or journal"):return
    if not await capture("02-private.png"):return
    print("GODOT AFFILIATIONS PASS ",root.size," ",choose("EN","RU")," separate citizenship and culture retained through reload then revoked")
    root.close_requested.emit()
