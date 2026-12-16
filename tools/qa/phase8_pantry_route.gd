extends "phase8_depot_placement_route.gd"

func run() -> void:
    var dir := "terrace-pantry-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe pantry slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var reserve:=not OS.get_cmdline_user_args().has("--hold")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Vera Antonova") or not await click("work-Unemployed",true):return
    if not await click("campaign-career-mode",true) or not await depot() or not await click("depot-follow",true):return
    if not check(node("pantry-pay")==null,"Order before disruption"):return
    for week in 7:
        if not await click("campaign-advance-week",true):return
    if not await click("nav-culture",true) or not await click("read-programme",true):return
    var selector:=node("community-programme-kind") as OptionButton
    if not check(selector!=null and selector.item_count>=2 and not node("community-pantry").visible,
        "Expected the ordinary cultural offer"):return
    selector.select(1)
    selector.item_selected.emit(1)
    for frame in 6:await process_frame
    if not await capture_folio("00-drive.png",node("community-pantry")) or not await click("community-pantry",true):return
    if not check(node("pantry-collect")!=null and (node("pantry-pay") as Button).disabled,"No restriction on ordinary cash"):return
    if not await capture_folio("01-terms.png",node("pantry-terms")) or not await click("pantry-collect",true):return
    var held:=await read_pointer_save()
    if not check(held.CurrentDate=="2026-08-19" and not held.has("Pantry") and held.Transactions.back().Amount==30 and
        held.Transactions.back().Category=="Restricted fundraising" and node("pantry-collect")==null,"No restricted gifts"):return
    if not await capture_folio("02-fund.png",node("pantry-terms")):return
    if reserve:
        if not await click("pantry-pay",true):return
        var paid:=await read_pointer_save()
        var charge:Dictionary=paid.Transactions.back()
        var fund:Dictionary=paid.RestrictedFunds.filter(func(f):return f.Id==paid.Pantry.Fund.Value)[0]
        if not check(paid.FormatVersion>=95 and paid.Pantry.Delivery==null and charge.Id==paid.Pantry.Payment and
            charge.Amount==-30 and fund.ClosedOn==paid.CurrentDate and fund.Movements.size()==2 and
            fund.Movements.back().TransactionId==charge.Id and fund.Movements.back().HistoryId==paid.Pantry.Order.Value,
            "The order, receipt and restricted balance diverged"):return
        if not await reload_career() or not await depot():return
        if not check(node("pantry-pay")==null and node("pantry-slip")==null,"Repeat order or early delivery"):return
        if not await capture_folio("03-order.png",node("pantry-order")):return
    if not await click("campaign-career-mode",true) or not await click("read-day",true):return
    if not check((node("career-pantry")!=null)==reserve,"Wrong private forecast"):return
    if not await capture_folio("04-household.png",node("career-household")):return
    if not await click("campaign-advance-week",true):return
    var current:=await read_pointer_save()
    if not check(current.PersonalCareer.IsPersonalMode,"No personal mode in the saved household"):return
    if not await reload_career():return
    var panel:=node("career-household")
    if panel==null or not panel.is_visible_in_tree():
        if not await click("read-day",true):return
    var after:=await read_pointer_save()
    if not check(current==after,"The household changed after loading"):return
    var bills:Array=after.Transactions.filter(func(t):return t.Category=="Personal: Household essentials")
    var delivered:Array=after.History.filter(func(h):return h.Type=="DepotFoodDelivered")
    var private_id:String=after.PersonalCareer.CharacterId.Value
    var health:int=after.PersonalCareer.Health
    print("Household ",after.CurrentDate," bills=",bills.size()," health=",health," slips=",delivered.size())
    if not check(bills.size()==4 and bills.back().Amount==-19 and bills.back().Date=="2026-08-24" and
        bills.back().Source==private_id and health==(100 if reserve else 95) and delivered.size()==(1 if reserve else 0) and
        (node("career-pantry")!=null)==reserve,"Incorrect household debit, shortage or delivery count"):return
    if not await capture_folio("05-result.png",node("career-household")):return
    if OS.get_cmdline_user_args().has("--brief") and not await notice_case(after):return
    if not await click("campaign-career-mode",true) or not await depot():return
    if reserve:
        var slip:Dictionary=delivered[0]
        if not check(slip.Id==after.Pantry.Delivery.Value and slip.Date=="2026-08-24" and
            not private_id in slip.RelatedEntityIds and not "Vera" in slip.Description and slip.RestrictedTo.size()==1,
            "The slip is public or exposes a private household"):return
        if not await click("pantry-slip",true):return
        for frame in 8:await process_frame
        var paper:=node("archive-open-document")
        if not check(paper!=null and paper.get_meta("history_id","")==slip.Id.replace("-",""),"Wrong slip"):return
        var records:=node("archive-records") as ItemList
        var rows:=PackedStringArray()
        for i in records.item_count:rows.append(records.get_item_text(i))
        var all_rows:="\n".join(rows)
        if not check(choose("Member collection","Целевой сбор") in all_rows and not "Fundraiser held" in all_rows and
            not "members gave" in all_rows,"The gifts are missing or outside the selected language"):return
        if not await capture_folio("06-receipt.png",paper):return
    elif not check(node("pantry-slip")==null and not after.has("Pantry"),"Holding donations gave aid"):return
    print("GODOT PANTRY PASS ",choose("EN","RU")," ",root.size," supplied=",reserve," health=",health," debit=19")
    root.close_requested.emit()

func pref_key(panel:Window,id:String) -> bool:
    var command:=panel.find_child("presentation-"+id,true,false) as Button
    if not check(command!=null and command.is_visible_in_tree() and not command.disabled,
        "Expected an enabled preference "+id):return false
    command.grab_focus()
    await process_frame
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=KEY_SPACE
        panel.push_input(event,true)
        await process_frame
    for i in 8:await process_frame
    return true

func set_notices(before:bool,apply:bool,shot:=false)->bool:
    if not await click("presentation-open",true):return false
    var panel:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    var setting:=panel.find_child("presentation-brief-notices",true,false) as CheckButton
    if not check(setting!=null and setting.button_pressed==before and not setting.tooltip_text.is_empty(),
        "Missing, reset or unexplained preference"):return false
    if not await pref_key(panel,"brief-notices"):return false
    var available:=root.get_visible_rect()
    if not check(setting.button_pressed!=before and Rect2(Vector2.ZERO,panel.size).encloses(setting.get_global_rect()) and
        available.encloses(Rect2(panel.position,panel.size)),"Preference or dialog clipped "+str([available,panel.position,panel.size,setting.get_global_rect(),setting.button_pressed])):return false
    if shot and not await capture("05a-setting.png"):return false
    if not await pref_key(panel,"apply" if apply else "cancel"):return false
    var config:=ConfigFile.new()
    if not check(config.load("user://presentation.cfg")==OK and
        config.get_value("presentation","brief_notices",-1)==int(not before if apply else before),
        "Invalid saved preference"):return false
    return true

func notice_case(after:Dictionary)->bool:
    var warning:=node("career-household-warning") as Label
    if not check(warning!=null and choose("Each shortfall","Каждую неделю") in warning.text,"Missing initial detail"):return false
    var original:=warning.text
    if not await set_notices(false,true,true):return false
    warning=node("career-household-warning") as Label
    if not check(warning!=null and warning.is_visible_in_tree() and warning.text!=original and
        choose("Last week","Прошлая неделя") in warning.text and "−5" in warning.text and "−8" in warning.text,
        "Expected a brief summary, both consequences and a live refresh"):return false
    var brief:=warning.text
    if not await capture_folio("05b-brief.png",node("career-household")):return false
    if not await set_notices(true,false) or not check((node("career-household-warning") as Label).text==brief and
        await read_pointer_save()==after,"Cancel changed the campaign or preference"):return false
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Could not return to menu"):return false
    await scene_changed
    for i in 6:await process_frame
    if not await click("start-continue",true):return false
    var deadline:=Time.get_ticks_msec()+30000
    while node("read-day")==null and Time.get_ticks_msec()<deadline:await process_frame
    if not await click("read-day",true):return false
    if not check((node("career-household-warning") as Label).text==brief,"Lost brief status on scene change"):return false
    if not await set_notices(true,true):return false
    if not check((node("career-household-warning") as Label).text==original and await read_pointer_save()==after,
        "Failed to recover the original detail and ledger"):return false
    print("GODOT NOTICES PASS ",choose("EN","RU")," ",root.size," apply cancel reopen restore")
    return true
