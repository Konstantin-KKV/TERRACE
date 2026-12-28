extends "phase8_platform_route.gd"

func roll_key(code:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=code
        event.pressed=down
        root.push_input(event)
        await process_frame

func search_for(who:String)->bool:
    var search:=platform_control("assembly-sponsor-search") as LineEdit
    var names:=platform_control("assembly-sponsor-list") as ItemList
    if search==null or names==null:return false
    search.grab_focus()
    search.text=who
    search.text_changed.emit(who)
    for frame in 4:await process_frame
    if who=="xxx":
        return check(names.item_count==0 and (platform_control("assembly-vouch") as Button).disabled,
            "An empty search kept a stale sponsor")
    return check(names.item_count==1 and who.to_lower() in names.get_item_text(0).to_lower(),"Wrong search result")

func capacity(before:Dictionary)->bool:
    var success:=OS.get_cmdline_user_args().has("--sign")
    var owner:String=before.SelectedOrganizationId
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    var people:=platform_control("assembly-sponsor-list") as ItemList
    var book:=platform_control("assembly-sponsor-book")
    var hint:=platform_control("assembly-sponsor-tie") as Label
    if not check(people!=null and people.item_count>4 and hint!=null,"Missing the sponsor register"):return false
    var count:=people.item_count
    if not await capture_folio("01-register.png",book):return false
    people.grab_focus()
    for frame in 3:await process_frame
    await roll_key(KEY_END)
    if not check(people.get_selected_items()[0]==people.item_count-1,"End did not reach last sponsor"):return false
    await roll_key(KEY_HOME)
    if not check(people.get_selected_items()[0]==0,"Home did not reach first sponsor"):return false
    if not await search_for("xxx") or not await search_for("miKHail"):return false
    if not await click("assembly-vouch",true):return false
    if not await search_for("Mikhail"):return false
    hint=platform_control("assembly-sponsor-tie") as Label
    if not check((platform_control("assembly-vouch") as Button).disabled and
        choose("not prepared","отказ") in hint.text,"A refusal could be asked twice"):return false
    if not await capture_folio("02-refused.png",platform_control("assembly-sponsor-book")):return false
    if success:
        if not await search_for("Aida"):return false
        if not check(choose("likely","Вероятно") in hint.text,"Lost known support"):return false
        if not await click("assembly-vouch",true):return false
        if not await capture_folio("03-signed.png",platform_control("assembly-candidate-grounds")):return false
        if not await click("assembly-admit-member",true):return false
    var after:=await read_pointer_save()
    var bid:Dictionary=after.MembershipCandidacies.filter(func(b):return b.OrganizationId==owner and b.Refusals.size()==1)[-1]
    if not check(bid.Refusals[0].CharacterId.ends_with("000001") and
        (bid.Recommendation.CharacterId.ends_with("000002") and bid.AdmittedBy==0 if success else
        bid.Recommendation==null and bid.ResolvedOn==null),"The wrong signature or decision was filed"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Sponsor changed on reload"):return false
    print("SPONSOR LIST ",count," signed=",success)
    return true
