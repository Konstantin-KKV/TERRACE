extends "phase8_study_council_route.gd"

func club_desk() -> bool:
    for label in ["trust-desk","trust-result","trust-rejected","ownership-follow","trust-credentials"]:
        var control := node(label)
        if control != null and control.is_visible_in_tree(): return true
    if not await click("nav-world",true): return false
    return await click("world-open-rules",true)

func run() -> void:
    var dir := "terrace-mandate-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),"Unsafe share slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var split:=OS.get_cmdline_user_args().has("--opposed")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    if not await wait_for("start-new") or not await career_open("Aida Karimova"):return
    if not await click("read-personal-profile",true) or not await click("profile-tab-2",true):return
    if not await option("self-topic",9 if split else 11) or not await option("self-view",4):return
    if not check((node("self-instruct") as Button).disabled,"Private stance supplied consent"):return
    if not await option("self-audience",2) or not await option("self-importance",0):return
    if not check((node("self-instruct") as Button).disabled,"Low importance supplied consent"):return
    if not await option("self-importance",1) or not await click("self-instruct",true):return
    if not await capture_folio("01-choice.png",node("self-instruct")) or not await click("self-confirm-view",true):return
    var instructions:=await read_pointer_save()
    if not check(instructions.FormatVersion==215 and instructions.PersonalCareer.Descriptions[-1].View.InstructBallot,"Instruction not filed"):return
    if not await reload_career() or not await click("campaign-career-mode",true):return
    if not await club_desk() or not await click("ownership-follow",true):return
    for i in 3:
        if not await click("campaign-advance-day",true):return
    if not await club_desk() or not await click("trust-split" if split else "trust-full",true):return
    if not await click("trust-review",true) or not await capture_folio("02-vote.png",node("trust-desk")):return
    var before:=await read_pointer_save()
    if not check(not before.has("ClubTrust"),"Preview spent funds") or not await click("trust-submit",true):return
    var state:=await read_pointer_save()
    if split:
        if not check(state.ClubTrust.Deposit==null and state.Transactions==before.Transactions,"No consent but deposit taken"):return
    elif not check(state.ClubTrust.Deposit==state.Transactions[-1].Id and state.Transactions[-1].Amount==-50 and
        state.Transactions.size()==before.Transactions.size()+1,"Full mandate not applied"):return
    if not await reload_career() or not check(state==await read_pointer_save(),"Vote changed on load"):return
    print("GODOT REPRESENTATION PASS ",root.size," ",choose("EN","RU")," opposed=",split," debt=",state.Transactions.size()-before.Transactions.size())
    root.close_requested.emit()
