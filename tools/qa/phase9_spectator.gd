extends "phase8_supporter_start.gd"

func press_inside(window:Window,key:Key)->void:
    for down in [true,false]:
        if not is_instance_valid(window) or not window.visible:return
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=key
        window.push_input(event)
        await process_frame

func reach(window:Window,action:String)->bool:
    var button:=window.find_child(action,true,false) as Button
    if not check(button and not button.disabled and button.is_visible_in_tree() and
        Rect2(Vector2.ZERO,window.size).encloses(button.get_global_rect()),"Missing or clipped "+action):return false
    for i in 25:
        if window.gui_get_focus_owner()==button:
            await press_inside(window,KEY_SPACE)
            for frame in 5:await process_frame
            return true
        await press_inside(window,KEY_TAB)
    return check(false,"Tab missed "+action)

func recorded_day(ticket:Dictionary)->Window:
    if not await click("career-stand-review",true):return null
    for frame in 6:await process_frame
    var replay:=current_scene.find_child("stand-review",true,false) as Window
    if not check(replay and replay.visible and replay.get_meta("personal_ticket")==ticket.Id.Value.replace("-","") and
        replay.get_meta("personal_stamp")==ticket.OutcomeId.Value.replace("-","") and
        replay.find_child("review-memory",true,false).get_meta("fixture_id")==ticket.FixtureId.Value,
        "Expected the private scan, ticket and fixture"):return null
    if replay.get_meta("playing",false):await press_inside(replay,KEY_SPACE)
    return replay

func play_first_date(data:Dictionary,role:int)->bool:
    if not check(role==0 and not data.Organizations.any(func(o):return o.Members.has(data.PersonalCareer.CharacterId.Value)),
        "Expected a new independent spectator"):return false
    if not await super.play_first_date(data,role):return false
    var played:=await read_pointer_save()
    var ticket:Dictionary=played.PersonalCareer.Trips[0]
    var fixture:String=ticket.FixtureId.Value
    if not check(current_record()==ticket.OutcomeId.Value,"Lost original outcome"):return false
    var replay:=await recorded_day(ticket)
    if not replay:return false
    var phases:=replay.find_child("review-moment",true,false) as OptionButton
    var seen:=PackedStringArray()
    for i in phases.item_count:
        if i>0 and not await reach(replay,"review-next"):return false
        var beat:=str(replay.get_meta("moment",""))
        if not check(beat!="" and phases.selected==i and not replay.get_meta("playing",true),"Skipped a moment"):return false
        seen.append(beat)
        if beat=="Interval" and not await capture("06-half-time.png"):return false
    if not check("Entrance" in seen and "Interval" in seen and seen.size()>=7,"Incomplete match"):return false
    if not await reach(replay,"review-close") or not check(current_record()==ticket.OutcomeId.Value and
        played==await read_pointer_save(),"Replay mutated the campaign"):return false
    replay=await recorded_day(ticket)
    if not replay or not await reach(replay,"review-memory"):return false
    for frame in 6:await process_frame
    var caption:=node("passport-scrapbook-caption") as LineEdit
    var pick:=node("passport-scrapbook-fixture") as OptionButton
    var kind:=node("passport-scrapbook-kind") as OptionButton
    var submit:=find_button("passport-scrapbook-file",true)
    if not check(caption and caption.has_focus() and submit and submit.disabled and kind and kind.selected==0 and
        pick.get_item_metadata(pick.selected)==fixture,"No private draft on the correct match"):return false
    var list:=caption.get_parent()
    while list!=null and not (list is ScrollContainer):list=list.get_parent()
    var bounds:Rect2=list.get_global_rect()
    if not await capture("07-notebook.png"):return false
    if not check(bounds.encloses(caption.get_global_rect()) and bounds.encloses(submit.get_global_rect()) and
        played==await read_pointer_save(),"Opening the note spent time or clipped filing"):return false
    var line:=choose("My first visit to the North Bank.","Впервые на Северной трибуне.")
    if not await fill_field("passport-scrapbook-caption",line):return false
    kind.grab_focus()
    await step(KEY_SPACE)
    await step(KEY_DOWN)
    await step(KEY_ENTER)
    for frame in 4:await process_frame
    if not check(kind.selected==0 and caption.text==line and caption.has_focus(),"Draft silently reassigned"):return false
    if not await click("passport-scrapbook-file",true):return false
    var filed:=await read_pointer_save()
    var notes:Array=filed.PersonalCareer.Keepsakes
    if not check(notes.size()==1 and notes[0].Caption==line and notes[0].Kind==0 and
        notes[0].FixtureId.Value==fixture and notes[0].get("Source")==null and
        filed.Transactions==played.Transactions and filed.Organizations==played.Organizations and
        filed.PassportStamps==played.PassportStamps and filed.MatchdayPlans==played.MatchdayPlans and
        filed.History.size()==played.History.size()+1 and not filed.History.any(func(h):return line in h.Description),
        "Lost, leaked or incorrectly attributed memory"):return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true):return false
    var entries:=node("career-path-events") as ItemList
    entries.grab_focus()
    await step(KEY_HOME)
    for row in entries.item_count:
        if current_record()==ticket.OutcomeId.Value:break
        await step(KEY_DOWN)
    if not check(current_record()==ticket.OutcomeId.Value,"Original receipt missing"):return false
    replay=await recorded_day(ticket)
    if not replay or not await reach(replay,"review-memory"):return false
    for frame in 6:await process_frame
    var page:=node("story-memory-caption") as Label
    if not check(current_record()==notes[0].HistoryId.Value and page and page.text==line,"Wrong saved page"):return false
    if not await capture_folio("08-diary.png",page) or not check(filed==await read_pointer_save(),"Reading cost another action"):return false
    print("GODOT SPECTATOR PASS ",seen," private notes=1 admission=1 reviews=3")
    return true
