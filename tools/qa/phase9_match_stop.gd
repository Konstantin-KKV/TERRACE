extends "phase7_decision_route.gd"

func until(topic:String,date:String,proof:="")->bool:
    if topic=="Match" and not manual:
        # Keep a group record selected and advance without first loading
        # the diary's Matches tab. Old builds reopened this stale record.
        if not await click("read-career-path",true) or not await click("career-path-Groups",true):return false
        if not check(current_record()!="","Need a previously selected group row"):return false
        if not await click("journal-back",true):return false
    if not await super.until(topic,date,proof):return false
    if topic!="Match" or manual:return true
    var state:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var home:=date=="2026-07-10"
    var receipt:String=state.PersonalCareer.Trips[0].OutcomeId.Value if home else state.PersonalCareer.AwayDays[0].Outcome.Value
    var shift:="--shift" in OS.get_cmdline_user_args() and not home
    var tab:=find_button("career-path-Life" if shift else "career-path-Matches",true)
    print("MATCH STOP ",date," target=",receipt," selected=",current_record())
    if not await capture("match-"+date+".png"):return false
    if not check(tab and tab.button_pressed and current_record()==receipt,"Wrong filtered match outcome on "+date):return false
    if not check((find_button("career-source-travel-book",true)!=null)!=shift,"False attendance or absent stamp"):return false
    if not check((find_button("career-stand-review",true)!=null)!=shift,"Wrong visit replay access"):return false
    if home or shift:return true
    if not await click("career-stand-review",true):return false
    for frame in 7:await process_frame
    var replay:=current_scene.find_child("stand-review",true,false) as Window
    var fixture:String=state.PersonalCareer.AwayDays[0].Fixture.Value
    var stamps:Array=state.PassportStamps.filter(func(s):return s.FixtureId==fixture and s.CharacterId==NIKITA and s.OrganizationId==NORTH)
    if not check(replay and replay.visible and not replay.has_meta("personal_ticket") and stamps.size()==1 and
        replay.get_meta("personal_away","")==receipt.replace("-","") and
        replay.get_meta("personal_stamp","")==stamps[0].HistoryId.replace("-","") and
        replay.find_child("review-memory",true,false).get_meta("fixture_id")==fixture,
        "Expected the actual away receipt and group stamp, no ticket"):return false
    if not await capture("04-party.png"):return false
    var escape:=InputEventKey.new()
    escape.pressed=true
    escape.keycode=KEY_ESCAPE
    replay.push_input(escape)
    for frame in 6:await process_frame
    if not check(not is_instance_valid(replay) or not replay.visible,"Escape left the group replay open"):return false
    if not check(current_record()==receipt and state==await read_pointer_save(),"Replay mutated the campaign or lost the match"):return false
    return true
