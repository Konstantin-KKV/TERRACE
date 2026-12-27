extends "career_path_route.gd"

func market() -> bool:
    return await click("read-travel-book",true) and await click("programme-market",true)

func entry(id: String) -> bool:
    var picker:=node("programme-pick") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i).contains(id.replace("-","").left(10).to_upper()):
            picker.select(i)
            picker.item_selected.emit(i)
            for frame in 6:await process_frame
            return check(node("programme-cover").get_meta("serial","")==id,"Wrong physical programme")
    return check(false,"The programme has disappeared")

func run() -> void:
    var dir:="terrace-paper-fair-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing main menu"):return
    await scene_changed
    await process_frame
    var legacy:=OS.get_cmdline_user_args().has("--legacy")
    if not await career_open("Aida Karimova") or not await click("trip-HomeTicket",true):return
    for week in 2:
        if not await click("campaign-advance-week",true):return
    if legacy:
        if not await click("read-day",true) or not await click("act-Family",true):return
        if not await click("read-travel-book",true) or not await click("origin-open",true):return
        var reasons:=node("origin-reason") as OptionButton
        reasons.select(3)
        reasons.item_selected.emit(3)
        if not await click("origin-save",true):return
    if not await market() or not await capture("01-wednesday.png"):return
    if not check(node("programme-balance").size.y<70,"Date or wallet wraps vertically"):return
    var original:=str(node("programme-cover").get_meta("serial"))
    var fixture:=str(node("programme-cover").get_meta("fixture"))
    if not await click("programme-stamp",true):return
    if not check(root.gui_get_focus_owner()!=null and root.gui_get_focus_owner().get_meta("fixture_id","")==fixture,
        "Expected the original personal fixture"):return
    if not await market():return
    if not check(node("programme-buy")==null and node("programme-inherit")==null,"Early release"):return
    if legacy:
        for i in 4:
            if not await click("campaign-advance-week",true):return
        if not await click("read-day",true) or not await click("act-Family",true):return
        if not await market():return
        var picker:=node("programme-pick") as OptionButton
        picker.select(picker.item_count-1)
        picker.item_selected.emit(picker.item_count-1)
        for t in 8:await process_frame
    else:
        for i in 3:
            if not await click("campaign-advance-day",true):return
        if not await market():return
    var before:=await read_pointer_save()
    var action:="programme-inherit" if legacy else "programme-buy"
    if not await capture("02-offer.png") or not await click(action,true):return
    if not await click("programme-cancel",true) or not check(before==await read_pointer_save(),"Cancellation charged"):return
    if not await click(action,true) or not await click("programme-confirm",true):return
    var acquired:=await read_pointer_save()
    if not check(acquired.FormatVersion>=186 and acquired.PersonalCareer.Programmes.size()==1,"Missing private accession"):return
    var first:Dictionary=acquired.PersonalCareer.Programmes[0]
    var held:=str(first.Item.Serial)
    if not check(first.Action==(3 if legacy else 0) and (held!=original)==legacy and acquired.PassportStamps==before.PassportStamps and
        (acquired.Transactions==before.Transactions if legacy else acquired.Transactions.back().Id==first.Debit and
        acquired.Transactions.back().Amount==-first.Paid and first.Paid>0),"Payment or custody mismatch"):return
    if not await capture("03-title.png") or not await reload_career():return
    if not await click("read-travel-book",true) or not await click("personal-holdings",true):return
    var list:=node("personal-holdings-detail") as Label
    if not check(list.get_meta("serial","")==held,"Wrong item after reload"):return
    if not await click("personal-holdings-open",true) or not check(node("programme-cover").get_meta("serial","")==held,"Wrong copy"):return
    if not await click("programme-source-",true,true) or not check(current_record()==first.Record.Value,"Wrong diary entry"):return
    if not await capture("04-diary.png"):return
    if legacy:
        if not await click("programme-family",true) or not check(current_record()==first.Legacy.Origin.Value,"Missing family account"):return
    else:
        if not await click("programme-original",true) or not await click("campaign-advance-week",true) or not await market():return
        if not check(node("programme-stamp")==null,"An unvisited match gained a stamp"):return
        if not await click("programme-swap",true) or not await capture("05-exchange.png"):return
        var prior:=await read_pointer_save()
        if not await click("programme-confirm",true):return
        var result:=await read_pointer_save()
        var swap:Dictionary=result.PersonalCareer.Programmes[1]
        if not check(swap.Action==1 and swap.Outgoing==held and swap.Previous==first.Record and prior.Transactions==result.Transactions,
            "Exchange failed to release original or charged cash"):return
        if not await entry(held) or not check(node("programme-buy")==null and node("programme-gift")==null,"Stale title"):return
        held=str(swap.Item.Serial)
    if not await click("campaign-advance-day",true) or not await market() or not await entry(held):return
    if not await click("programme-gift",true) or not await capture("06-gift.png"):return
    var prior_gift:=await read_pointer_save()
    if not await click("programme-confirm",true):return
    var sent:=await read_pointer_save()
    var gift:Dictionary=sent.PersonalCareer.Programmes.back()
    if not check(gift.Action==2 and gift.Outgoing==held and gift.Recipient!=gift.Actor and
        sent.Transactions==prior_gift.Transactions,"Gift lost its owner or charged money"):return
    if not await reload_career() or not await market() or not await entry(held):return
    if not check(node("programme-gift")==null and node("programme-inherit")==null and node("programme-buy")==null and
        sent==await read_pointer_save(),"Former owner could dispose of the item after reload"):return
    if not await capture("07-history.png"):return
    print("GODOT PROGRAMME FAIR PASS ",root.size," ",choose("EN","RU")," legacy=",legacy," changes=",sent.PersonalCareer.Programmes.size())
    root.close_requested.emit()
