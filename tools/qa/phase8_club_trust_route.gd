extends "career_path_route.gd"

func club_desk() -> bool:
    for label in ["trust-desk","trust-result","trust-rejected","ownership-follow","trust-credentials"]:
        var control := node(label)
        if control != null and control.is_visible_in_tree(): return true
    if not await click("nav-world",true): return false
    return await click("world-open-rules",true)

func run() -> void:
    var dir := "terrace-cshare-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == dir and not FileAccess.file_exists(save_path),"Unsafe share slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var miss := OS.get_cmdline_user_args().has("--refund")
    var reject := OS.get_cmdline_user_args().has("--reject")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK,"Missing menu"): return
    await scene_changed
    await process_frame
    if not await career_open("Nikita Lebedev") or not await click("campaign-career-mode",true): return
    if not await club_desk() or not await click("ownership-follow",true): return
    for i in 3:
        if not await click("campaign-advance-day",true): return
    if not await club_desk() or not await capture("01-desk.png"): return
    if not await click("trust-full",true) or not await click("trust-review",true): return
    if not await capture_folio("02-guarantee.png",node("trust-desk")): return
    if not await click("trust-cancel",true): return
    var unchanged := await read_pointer_save()
    if not check(not unchanged.has("ClubTrust") and unchanged.FormatVersion<85,"A preview committed a pledge"): return
    if not reject and not await click("trust-split",true): return
    if not await click("trust-review",true) or not await click("trust-submit",true): return
    var filed := await read_pointer_save()
    if not check(filed.FormatVersion>=85 and filed.ClubTrust.Roll.size()==2,"Missing mandate"): return
    if reject:
        if not check(node("trust-rejected") != null and filed.ClubTrust.Deposit==null and filed.Transactions==unchanged.Transactions,"Rejected plan paid"): return
        if not await capture("03-reject.png") or not await reload_career() or not await club_desk(): return
        if not check(node("trust-rejected") != null and node("trust-submit")==null,"Duplicated ballot"): return
        print("GODOT TRUST PASS ",choose("EN","RU")," ",root.size," declined, no charge, reload")
        root.close_requested.emit()
        return
    if not check(filed.Transactions.back().Id==filed.ClubTrust.Deposit and filed.Transactions.back().Amount==-35,"Group stake missing"): return
    if not await capture("03-held.png") or not await click("campaign-career-mode",true): return
    if not await capture_folio("03b-private.png",node("trust-personal")) or not await click("trust-give",true): return
    var donor := await read_pointer_save()
    if not check(donor.ClubTrust.Subscription.Debit==donor.Transactions.back().Id and donor.Transactions.back().Amount==-15 and node("trust-give")==null,"Gift not private or repeated"): return
    if not await capture_folio("04-funded.png",node("trust-personal")): return
    if not await click("trust-my-receipt",true): return
    if not check(current_record()==donor.ClubTrust.Subscription.Receipt.Value,"Wrong pledge record"): return
    if not await source_payment(current_record(),donor.ClubTrust.Subscription.Debit,"04b-payment"): return
    if not await reload_career(): return
    if not await click("campaign-career-mode",true) or not await club_desk(): return
    if not miss:
        if not await click("trust-credentials",true) or not await click("trust-match",true): return
        if not await click("matchday-book-on-ticket-home-banner",true): return
    if not await click("campaign-advance-fixture",true) or not await click("campaign-advance-day",true): return
    if not await club_desk() or not await capture("05-ruling.png"): return
    var settled := await read_pointer_save()
    var result: Dictionary = settled.ClubTrust.Ruling
    var first: Variant = result.ReturnToGroup if miss else result.Licence
    var second: Variant = result.ReturnToDonor if miss else result.Share
    if not check(result.Decision==(1 if miss else 3) and
        settled.Transactions.filter(func(t):return t.Id==first and t.Amount==(35 if miss else -35)).size()==1 and
        settled.Transactions.filter(func(t):return t.Id==second and t.Amount==(15 if miss else -15)).size()==1 and
        (result.PrivateReturn != null)==miss,"Unbalanced club or personal settlement"): return
    if not await click("trust-paper",true): return
    var receipt := node("archive-open-document")
    if not check(receipt != null and receipt.is_visible_in_tree() and str(receipt.get_meta("history_id","")) == str(result.Record.Value).replace("-",""),"Wrong ruling in archive"): return
    if not await capture_folio("06-decision.png",receipt) or not await reload_career() or not await club_desk(): return
    var restored := await read_pointer_save()
    if not check(restored.ClubTrust==settled.ClubTrust and restored.Transactions==settled.Transactions and node("trust-result")!=null,"Ruling changed on load"): return
    if not await click("campaign-career-mode",true) or not await capture_folio("07-outcome.png",node("trust-personal")): return
    if not await click("trust-my-receipt",true): return
    if miss:
        if not check(current_record()==result.PrivateReturn.Value,"Wrong personal refund record"): return
        if not await source_payment(current_record(),result.ReturnToDonor,"08-refund"): return
    elif not check(current_record()==donor.ClubTrust.Subscription.Receipt.Value,"Wrong original receipt after approval"): return
    print("GODOT TRUST PASS ",choose("EN","RU")," ",root.size," refund=",miss," 35+15, archive and reload")
    root.close_requested.emit()
