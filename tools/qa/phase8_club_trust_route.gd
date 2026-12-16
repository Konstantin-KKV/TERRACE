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
    if OS.get_cmdline_user_args().has("--room"):
        await room_season()
        return
    if not await click("campaign-career-mode",true) or not await capture_folio("07-outcome.png",node("trust-personal")): return
    if not await click("trust-my-receipt",true): return
    if miss:
        if not check(current_record()==result.PrivateReturn.Value,"Wrong personal refund record"): return
        if not await source_payment(current_record(),result.ReturnToDonor,"08-refund"): return
    elif not check(current_record()==donor.ClubTrust.Subscription.Receipt.Value,"Wrong original receipt after approval"): return
    print("GODOT TRUST PASS ",choose("EN","RU")," ",root.size," refund=",miss," 35+15, archive and reload")
    root.close_requested.emit()

func room_desk() -> bool:
    if not await club_desk(): return false
    if node("room-back") != null and node("room-back").is_visible_in_tree(): return true
    return await click("room-open",true)

func room_season() -> void:
    var fail := OS.get_cmdline_user_args().has("--no-witness")
    if not await room_desk() or not await capture("07-terms.png"): return
    if not await click("room-apply",true) or not await capture("08-reserve.png"): return
    var reserve := await read_pointer_save()
    if not check(reserve.FormatVersion>=86 and reserve.NorthRoom.Mandate==reserve.ClubTrust.Ruling.Record and
        reserve.Transactions[-2].Amount==-8 and reserve.Transactions[-1].Amount==-42,
        "Expected the cooperative mandate and two dated charges"): return
    if not fail and not await click("room-trial",true): return
    if not await click("campaign-advance-week",true) or not await room_desk(): return
    if not check((node("room-witness")!=null)!=fail,"Wrong proof from the founding meeting"): return
    if not await capture("09-evidence.png"): return
    for week in 49:
        if not await click("campaign-advance-week",true): return
    var before := await read_pointer_save()
    if not check(before.NorthRoom.Outcome==null and before.CurrentDate=="2027-06-26","Expected a pending case before 1 July"): return
    if not await reload_career() or not await click("campaign-advance-week",true) or not await room_desk(): return
    if not await capture("10-decision.png"): return
    var settled := await read_pointer_save()
    var result: Dictionary = settled.NorthRoom.Outcome
    if not check(result.Decision==(0 if fail else 3) and result.Dues>=40 and
        settled.Transactions.filter(func(t):return t.Id==result.Settlement and t.Date=="2027-07-01" and t.Amount==(42 if fail else -42)).size()==1,"Wrong dated contract or works refund"): return
    if not fail:
        if not await click("room-book",true) or not await click("campaign-advance-week",true) or not await room_desk(): return
        if not await capture("11-used.png"): return
        var opened := await read_pointer_save()
        var night: Dictionary = opened.CommunityEvents.filter(func(e):return e.Id==opened.NorthRoom.Nights[0].Value)[0]
        if not check(night.Venue=="North Bank · reading room" and night.Cost==18 and night.Outcome.Participants.size()>=2 and
            night.Outcome.CollectibleId!=null and node("room-report")!=null,"Missing paid event, participants or programme"): return
    elif not check(node("room-book")==null,"Refused venue accepted an order"): return
    if not await click("room-receipt",true): return
    var receipt := node("archive-open-document")
    if not check(receipt != null and str(receipt.get_meta("history_id","")) == str(result.Entry.Value).replace("-",""),"Wrong room ruling"): return
    if not await capture_folio("12-ruling.png",receipt) or not await reload_career() or not await room_desk(): return
    var reopened := await read_pointer_save()
    if not check(reopened.NorthRoom.Outcome==result and reopened.NorthRoom.Nights.size()==(0 if fail else 1),"Room changed across load"): return
    print("GODOT READING ROOM PASS ",choose("EN","RU")," ",root.size," use=",not fail," survey=8 works=42 decision=2027-07-01")
    root.close_requested.emit()
