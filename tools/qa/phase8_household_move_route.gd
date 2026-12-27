extends "career_path_route.gd"

func open_terms(label:String) -> bool:
    var fold:=node(label) as FoldableContainer
    if not check(fold!=null and fold.is_visible_in_tree(),"Missing household terms "+label):return false
    fold.folded=false
    for frame in 5:await process_frame
    return true

func weeks(n:int) -> bool:
    for i in n:
        if not await click("campaign-advance-week",true):return false
    return true

func actor(data:Dictionary) -> Dictionary:
    return data.Characters.filter(func(c):return c.Id==data.PersonalCareer.CharacterId.Value)[0]

func run() -> void:
    var dir := "terrace-household-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe household slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var stay:=OS.get_cmdline_user_args().has("--stay")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Vera Antonova") or not await click("trip-HomeTicket",true):return
    if not await weeks(5) or not await click("read-day",true) or not await open_terms("career-lease"):return
    if not await click("career-lease-NearWork",true) or not await weeks(1):return
    var initial:=await read_pointer_save()
    if not check(actor(initial).Locality=="Kalinovka" and initial.PersonalCareer.Leases.size()==1 and
        not initial.PersonalCareer.has("Moves"),"A room changed residence"):return
    if not await click("read-city-life",true):return
    if not check(node("city-attend")==null,"Nonresident admitted to city event"):return
    if not await capture("01-town.png") or not await click("city-move",true) or not await open_terms("move-terms"):return
    if not await capture_folio("02-offer.png",node("move-terms")):return
    if stay:
        if not await weeks(13) or not await click("read-day",true):return
        var waiting:=await read_pointer_save()
        if not check(actor(waiting).Locality=="Kalinovka" and not waiting.PersonalCareer.has("Moves") and
            not waiting.Transactions.any(func(t):return t.Category=="Personal: Moving fare"),"Ignoring an offer caused a move or bill"):return
        if not await reload_career() or not await click("read-city-life",true):return
        if not check(node("city-attend")==null,"Staying changed eligibility") or not await capture("03-stay.png"):return
        print("GODOT RESIDENCE PASS ",choose("EN","RU")," ",root.size," moves=0 fare=0")
        root.close_requested.emit()
        return
    if not await click("move-today",true):return
    var paid:=await read_pointer_save()
    var first:Dictionary=paid.PersonalCareer.Moves[0]
    var private_note:Array=paid.History.filter(func(h):return h.Id==first.Record.Value)
    if not check(paid.FormatVersion>=92 and actor(paid).Locality=="Moscow" and
        paid.PassportStamps==initial.PassportStamps and paid.Transactions.size()==initial.Transactions.size()+1 and
        paid.Transactions.back().Id==first.Payment and paid.Transactions.back().Amount==-25 and
        private_note.size()==1 and private_note[0].RestrictedTo==[],"Wrong move, public fare or added visit"):return
    if not await reload_career() or not await click("read-day",true) or not await click("move-source",true):return
    if not check(current_record()==first.Record.Value,"Wrong residence entry"):return
    if not await capture_folio("03-receipt.png",node("career-path-detail")):return
    if not await source_payment(first.Record.Value,first.Payment,"04-debit"):return
    if not await click("move-lease",true) or not check(current_record()==first.Lease.Value,"Lost room"):return
    if not await click("read-city-life",true) or not await capture("05-capital.png"):return
    if not await click("city-attend",true):return
    var work:=await read_pointer_save()
    if not check(work.PersonalCareer.CityVisits.size()==1 and work.PersonalCareer.CityVisits[0].City=="Moscow","Meeting unavailable after move"):return
    if not await weeks(13) or not await click("read-day",true):return
    if not check(node("move-terms")==null,"Return offered with no family visit"):return
    if not await click("act-Family",true) or not await click("campaign-advance-day",true) or not await click("read-day",true):return
    if not await open_terms("move-terms") or not await capture_folio("06-family.png",node("move-terms")):return
    if not await click("move-today",true):return
    var back:=await read_pointer_save()
    if not check(actor(back).Locality=="Kalinovka" and actor(back).ClubAffinityId==actor(initial).ClubAffinityId and
        back.PersonalCareer.Moves.size()==2 and back.PersonalCareer.Moves[1].Previous.Value==first.Record.Value and
        back.PersonalCareer.CityVisits==work.PersonalCareer.CityVisits and back.Transactions.back().Amount==-25,
        "Lost earlier session, original club or address"):return
    if not await reload_career() or not await click("read-day",true) or not await click("move-source",true):return
    if not check(current_record()==back.PersonalCareer.Moves[1].Record.Value,"Lost return") or not await capture("07-back.png"):return
    if not await click("biography-toggle",true) or not await check_address(back.PersonalCareer.Moves[1].Record.Value,"Kalinovka","08-return"):return
    if not await click("move-previous",true) or not check(current_record()==first.Record.Value,"Lost first move"):return
    if not node("biography-moment").is_visible_in_tree() and not await click("biography-toggle",true):return
    if not await check_address(first.Record.Value,"Moscow","09-address"):return
    if not await click("career-path-All",true):return
    var ledger:=node("career-path-events") as ItemList
    ledger.grab_focus()
    await step(KEY_HOME)
    if not await check_address(back.PersonalCareer.StartedId.Value,"Kalinovka","10-opening"):return
    if not await click("read-city-life",true) or not check(node("city-attend")==null,"Still a Moscow resident"):return
    if not check(await read_pointer_save()==back,"Residence changed on restore"):return
    print("GODOT RESIDENCE PASS ",choose("EN","RU")," ",root.size," moves=2 fare=50")
    root.close_requested.emit()

func check_address(source:String,city:String,file:String) -> bool:
    var address:=node("biography-residence")
    if not check(current_record()==source and node("biography-moment").get_meta("source","")==source and
        address!=null and address.get_meta("address","")==city,"Wrong historical address "+city):return false
    var heading:=node("biography-date")
    if not check(heading!=null and heading.size.y<65 and heading.size.x>250,"Historical date collapsed"):return false
    return await capture_folio(file+".png",node("career-path"))
