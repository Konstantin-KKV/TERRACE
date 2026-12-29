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
    if not check((find_button("career-stand-review",true)!=null)==home,"Wrong paid ticket replay link"):return false
    return true
