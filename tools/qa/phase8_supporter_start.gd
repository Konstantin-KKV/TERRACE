extends "phase8_application_route.gd"

func run() -> void:
    var dir:="terrace-profile-start-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new"):return
    if not await acceptance_profile():return
    var flags:=OS.get_cmdline_user_args()
    if "--direct" in flags:
        var note:=node("start-slot-state") as Label
        var button:=node("start-supporter") as Button
        if not check(note!=null and button!=null and note.text.contains(choose("Practice","Практика")) and
            note.text.contains(choose("World editor","редакторе мира")) and note.text.contains(choose("continue","продолжить")) and
            button.accessibility_description.length()>15 and button.is_visible_in_tree(),"Missing first actions"):return
        for frame in 6:await process_frame
        if not await capture("00-menu.png"):return
        if not await click("start-supporter",true) or not await wait_for("career-route"):return
    else:
        if not await click("start-new",true) or not await click("campaign-career-mode",true):return
    if not check(not FileAccess.file_exists(save_path),"Career selection already wrote a save"):return
    var id:=0
    var names:=["Nikita Lebedev","Aida Karimova","Vera Antonova","Yuri Gromov","Pavel Morozov"]
    var roles:=["--casual","--active","--volunteer","--artist","--organizer"]
    for i in roles.size():
        if roles[i] in flags:id=i
    var unchanged:=await read_pointer_save()
    if not check(unchanged.get("PersonalCareer")==null and unchanged.CurrentDate=="2026-07-01","An opening chose a person or spent time"):return
    if not await option("career-route",id+1):return
    for frame in 6:await process_frame
    if not await applicant(names[id]) or not await edit():return
    var goal:int=[1,11,11,2,4][id]
    var job:int=[0,1,2,0,0][id]
    if not check((node("career-opening") as OptionButton).selected==job and
        (node("application-goal") as OptionButton).get_selected_id()==goal,"Wrong opening or goal"):return
    (node("application-details") as FoldableContainer).folded=true
    for frame in 4:await process_frame
    if not await capture_folio("01-route.png",node("career-chooser-jacket")):return
    if not acceptance_bounds(node("career-route-title")):return
    if not await check_opening_week(job):return
    if not await click("application-start",true):return
    var data:=await read_pointer_save()
    if not check(data.FormatVersion==205 and data.PersonalCareer!=null,"Missing start"):return
    var c:Dictionary=data.PersonalCareer
    if not check(c.StartAs.Route==id and c.Aims[0].Aim==goal and c.StartAs.Person==c.CharacterId and
        (c.Opening if c.get("Opening")!=null else 0)==job and unchanged.Characters==data.Characters and
        unchanged.Organizations==data.Organizations and unchanged.Relationships==data.Relationships,
        "Role changed cast, seats, connections or employment"):return
    if not await reload_career() or not check(data==await read_pointer_save(),"Changed after load"):return
    if not await click("read-career-path",true) or not await click("career-path-Life",true):return
    var rows:=node("career-path-events") as ItemList
    for i in rows.item_count:
        rows.select(i)
        rows.item_selected.emit(i)
        for frame in 4:await process_frame
        if node("story-start-route")!=null:break
    if not check(node("story-start-route")!=null,"Missing opening context"):return
    if not await capture_folio("02-proof.png",node("story-start-route")):return
    if not acceptance_bounds(node("story-start-route")):return
    if not await inspect_opening(data):return
    if "--play-role" in flags and not await play_first_date(data,id):return
    print("GODOT ROLE PASS ",root.size," ",choose("EN","RU")," ",names[id]," contacts ",c.StartAs.Known)
    root.close_requested.emit()

func check_opening_week(job:int)->bool:
    var hours:Array=[[7,7,7,10,6,7,7],[7,5,7,10,6,7,5],[4,4,4,7,6,4,4]][job]
    for i in 7:
        var marker:=node("opening-hours-"+str(i)) as Label
        if not check(marker and marker.text==str(hours[i]) and marker.accessibility_name.length()>8,
            "Wrong opening time for day "+str(i)):return false
        if not acceptance_bounds(marker):return false
    var pay:=node("opening-pay") as Label
    if not check(pay and (str([30,22,52][job])+choose("\u00a0CU","\u00a0ед.")) in pay.text and node("opening-household")!=null,
        "Expected local payroll and first household date"):return false
    var goal:=node("application-goal") as OptionButton
    if not check(goal.get_item_text(goal.selected) in (node("opening-goal") as Label).text and
        not node("opening-languages").is_visible_in_tree() and (node("opening-languages") as Label).text.is_empty() and
        node("opening-residence")!=null and node("opening-contacts")!=null,
        "Missing selected goal, residence or blank language"):return false
    var dues:=node("opening-dues") as Label
    if not check((dues!=null)==(job==1),"Monthly dues do not reflect the chosen membership"):return false
    if dues and not acceptance_bounds(dues):return false
    for part in ["career-candidate","opening-goal","opening-pay","opening-household","application-start"]:
        if not acceptance_bounds(node(part)):return false
    print("GODOT OPENING WEEK ",hours," ",pay.text)
    return true

func inspect_opening(_data:Dictionary)->bool:
    return true

# Follow a personal opening into a real home match and distinguish the
# individual's purchase from the group's display order and final gate scan.
func play_first_date(data:Dictionary,role:int)->bool:
    if not await click("journal-back",true):return false
    var who:String=data.PersonalCareer.CharacterId.Value
    if not await click("trip-HomeTicket",true):return false
    var ticket:=await read_pointer_save()
    if not check(ticket.PersonalCareer.Trips.size()==1 and ticket.Organizations==data.Organizations and
        ticket.PersonalCareer.Trips[0].Cost>0 and ticket.MatchdayPlans==data.MatchdayPlans,
        "An individual booking changed the group order"):return false
    var trip:Dictionary=ticket.PersonalCareer.Trips[0]
    var fixture:String=trip.FixtureId.Value
    if not await capture("03-ticket.png"):return false
    var organizer:=role==4
    var owner:=""
    if organizer:
        if not await click("campaign-career-mode",true):return false
        var picker:=node("campaign-group") as OptionButton
        for i in picker.item_count:
            if picker.get_item_text(i).begins_with("Railway Terrace Group"):
                picker.select(i)
                picker.item_selected.emit(i)
                for frame in 7:await process_frame
                break
        var selected:=await read_pointer_save()
        owner=selected.SelectedOrganizationId
        if not check(selected.Organizations.any(func(o):return o.Id==owner and o.LeaderId==who),
            "Wrong leader or active group"):return false
        if not await click("nav-matchday",true) or not await click("matchday-book-on-ticket-home-banner",true):return false
        var group:=await read_pointer_save()
        if not check(group.PersonalCareer.Trips==ticket.PersonalCareer.Trips and
            group.MatchdayPlans.any(func(p):return p.OrganizationId==owner and p.FixtureId==fixture and p.Cost==80),
            "The group order replaced the personal ticket"):return false
        if not await capture("04-group.png"):return false
        if not await click("campaign-career-mode",true):return false
    if not await reload_career():return false
    for week in 2:
        if not await click("campaign-advance-week",true):return false
    var played:=await read_pointer_save()
    var scans:Array=played.PassportStamps.filter(func(t):return t.FixtureId==fixture and t.CharacterId==who)
    var ended:Dictionary=played.PersonalCareer.Trips[0]
    if not check(played.CurrentDate=="2026-07-15" and ended.get("OutcomeId")!=null and
        played.PersonalCareer.StartAs==data.PersonalCareer.StartAs and
        played.Transactions.filter(func(t):return t.Id==trip.TransactionId).size()==1 and
        scans.size()==1 and ended.Result==int(organizer) and
        (scans[0].get("OrganizationId")==owner if organizer else scans[0].get("PersonalTripId")==trip.Id.Value),
        "Expected exactly one visit for the actual holder "+str(ended.get("Result"))+" scans="+str(scans.size())):return false
    if not await reload_career() or not check(played==await read_pointer_save(),"Result changed after load"):return false
    if not find_button("read-career-path",true) and not await click("campaign-career-mode",true):return false
    if not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    var visits:=node("career-path-events") as ItemList
    var count:=0
    for i in visits.item_count:
        if visits.get_item_metadata(i)==ended.OutcomeId.Value:
            visits.select(i)
            visits.item_selected.emit(i)
            count+=1
    if not check(count==1,"Expected a single match outcome in the biography"):return false
    if not await capture_folio("05-visit.png",visits):return false
    print("GODOT ROLE MATCH PASS ",root.size," ",choose("EN","RU")," role=",role," paid=",trip.Cost,
        " group=",int(organizer)," scans=",scans.size()," reloads=2")
    return true
