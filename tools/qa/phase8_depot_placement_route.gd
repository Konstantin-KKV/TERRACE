extends "career_path_route.gd"

const CLERK := "30000000-0000-0000-0000-00000000000b"

func depot() -> bool:
    for label in ["depot-follow","depot-residents"]:
        var item:=node(label)
        if item!=null and item.is_visible_in_tree():return true
    if not await click("nav-world",true):return false
    return await click("world-open-economy",true)

func shift(state: Dictionary) -> Dictionary:
    return state.Characters.filter(func(c):return c.Id==CLERK)[0]

func moves(state: Dictionary) -> Array:
    return state.History.filter(func(h):return h.Type.begins_with("DepotPlacement"))

func posted(count: int, file: String) -> bool:
    if not await depot():return false
    var people:=node("depot-residents") as Label
    if not check(people!=null and people.text.ends_with(str(count)),"Dispatch lost resident count"):return false
    return await capture_folio(file,people)

func source(id: String,file: String) -> bool:
    if not await click("depot-placement-source",true):return false
    for frame in 8:await process_frame
    var page:=node("archive-open-document")
    if not check(page!=null and page.get_meta("history_id","")==id.replace("-",""),"Wrong depot event"):return false
    return await capture_folio(file,page)

func register(aid:bool) -> bool:
    if not await click("nav-world",true):return false
    var selector:=node("world-atlas-layer") as OptionButton
    if not check(selector!=null and selector.is_visible_in_tree(),"Atlas not reachable from depot"):return false
    selector.select(2)
    selector.item_selected.emit(2)
    for frame in 5:await process_frame
    if not await click("world-atlas-city-Moscow",true):return false
    for frame in 5:await process_frame
    var sites:=node("atlas-residence-town") as OptionButton
    var period:=node("atlas-residence-year") as OptionButton
    if not check(sites!=null and sites.item_count==2 and period!=null and period.item_count==(1 if aid else 2),
        "Wrong places or years on resident sheet"):return false
    sites.select(1)
    sites.item_selected.emit(1)
    if not aid:
        period.select(1)
        period.item_selected.emit(1)
    for frame in 4:await process_frame
    var roll:=node("atlas-moves")
    var expected:=0 if aid else 1
    if not check((node("atlas-resident-count") as Label).text.ends_with("3") and
        roll.get_meta("arrived")==expected and roll.get_meta("left")==expected,
        "Round trip became a net-only movement or the shared ride changed residence"):return false
    if not check(not node("world-atlas-next").visible and node("season-open-next").is_visible_in_tree(),
        "A duplicate ticket competed with the next match or both links disappeared"):return false
    if not await capture_folio("07-register.png",node("world-atlas-city-title")):return false
    selector.select(0)
    selector.item_selected.emit(0)
    for frame in 5:await process_frame
    return check(node("world-atlas-next").visible,"Original city ticket missing outside the group layer")

func run() -> void:
    var dir := "terrace-shift-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe depot slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var aid:=OS.get_cmdline_user_args().has("--share")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")):return
    if not await depot() or not await click("depot-follow",true):return
    if not await posted(3,"01-crew.png"):return
    var reserve:=OS.get_cmdline_user_args().has("--book")
    var purchase:=""
    for week in 5:
        if not await click("campaign-advance-week",true):return
        if week==0 and reserve:
            if not await depot():return
            var alone:=node("depot-rail-only") as Button
            var both:=node("depot-rail-contract") as Button
            var terms:=node("depot-rail-terms") as Label
            if not check(alone!=null and both!=null and not alone.disabled and not both.disabled and
                float(alone.get_meta("charge"))==135 and float(both.get_meta("charge"))==210 and
                "75" in terms.text and "120" in terms.text and "90" in terms.text,"Wrong contract or fare"):return
            if not await capture_folio("01b-compare.png",node("depot-rail-game")):return
            var prior:=await read_pointer_save()
            purchase=alone.get_meta("match")
            if not await click("depot-rail-contract" if aid else "depot-rail-only",true):return
            var filed:=await read_pointer_save()
            var bill:Array=filed.Transactions.slice(prior.Transactions.size())
            var plans:Array=filed.MatchdayPlans.filter(func(p):return p.FixtureId==purchase and p.OrganizationId==prior.SelectedOrganizationId)
            if not check(plans.size()==1 and bill.size()==(2 if aid else 1) and bill.back().Id==plans[0].TransactionId and
                bill.back().Amount==(-90 if aid else -135) and (not aid or bill[0].Amount==-120),"Unexpected depot debit"):return
            if not await reload_career() or not check(filed==await read_pointer_save(),"Depot orders changed at reload"):return
            if not await depot() or not await posted(3,"02-coach.png"):return
            if not check((node("depot-petition")==null)==aid,"Wrong hearing mandate"):return
        elif week==0 and aid:
            if not await depot() or not await click("depot-share",true):return
            if not await posted(3,"02-coach.png"):return
    var mid:=await read_pointer_save()
    print("Placement ",mid.CurrentDate," ",shift(mid).Locality," ",moves(mid).size())
    if not check(shift(mid).Locality==("Kalinovka" if aid else "Moscow") and moves(mid).size()==(0 if aid else 1),
        "The work posting ignored the coach decision"):return
    if not await reload_career() or not await posted(3 if aid else 2,"03-shifts.png"):return
    if reserve:
        var settled:Array=mid.MatchdayPlans.filter(func(p):return p.FixtureId==purchase and p.OrganizationId==mid.SelectedOrganizationId)
        if not check(settled.size()==1 and settled[0].Outcome.AttendeeIds.size()==2 and settled[0].Cost==(90 if aid else 135),
            "Wrong attendance or repriced receipt"):return
        var flows:=node("depot-moves")
        if not check(flows!=null and flows.get_meta("arrivals")==0 and flows.get_meta("departures")==int(not aid),
            "Flow counter disagrees with work address"):return
    if not check(node("depot-petition")==null and node("depot-share")==null,"Hearing controls survived the deadline"):return
    if not await click("depot-branch",true):return
    for frame in 6:await process_frame
    var names:=node("branch-founder-requirements") as Label
    if not check(names!=null and names.is_visible_in_tree() and
        (choose("Known locals  ","Знакомых в городе  ")+str(3 if aid else 2)) in names.text,
        "Founding roll and dispatch disagree"):return
    if not await capture_folio("03b-roll.png",names) or not await depot():return
    if aid:
        if not check(mid.Transactions.filter(func(t):return t.Category=="Crisis mutual aid" and t.Amount==-120).size()==1 and
            node("depot-placement-source")==null,"Shared coach charge missing or spurious move"):return
    elif not await source(moves(mid)[0].Id,"04-outward.png"):return
    for week in 4:
        if not await click("campaign-advance-week",true):return
    var back:=await read_pointer_save()
    if not check(shift(back).Locality=="Kalinovka" and moves(back).size()==(0 if aid else 2) and
        shift(back).ClubAffinityId==shift(mid).ClubAffinityId and shift(back).Skills==shift(mid).Skills,
        "Posting failed to end or changed the person"):return
    if not await reload_career() or not await posted(3,"05-return.png"):return
    if reserve and not aid:
        var returned:=node("depot-moves")
        if not check(returned!=null and returned.get_meta("arrivals")==1 and returned.get_meta("departures")==1,
            "The bulletin dropped a prior movement"):return
    if not aid:
        if not check(moves(back)[1].RelatedEntityIds.back()==moves(mid)[0].Id,"Lost outward record"):return
        if not await source(moves(back)[1].Id,"06-homeward.png"):return
    if not check(await read_pointer_save()==back,"Recovered campaign differs"):return
    if not await register(aid):return
    print("GODOT DEPOT PASS ",choose("EN","RU")," ",root.size," moves=",moves(back).size()," residents=3")
    root.close_requested.emit()
