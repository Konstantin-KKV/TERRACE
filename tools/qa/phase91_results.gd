extends "phase8_match_sky_route.gd"

# Open the actual played day. Results are derived from the supplied simulation slot,
# never selected by the review player or reconstructed as invented goal minutes.
func capacity(before:Dictionary)->bool:
    var game:Dictionary=before.Fixtures[0]
    var id:String=game.Id.replace("-","")
    var flags:bool=not before.Choreographies.is_empty()
    var us:=int(game.Result.HomeGoals)
    var them:=int(game.Result.AwayGoals)
    var outcome:=8 if us>them else (3 if us==them else 6)
    var expected:=["Arrival","Entrance"]
    if flags:expected.append("Display")
    expected.append_array(["Play","Interval","Tension"])
    if us>0:expected.append("OurGoals")
    if them>0:expected.append("TheirGoals")
    expected.append_array(["Whistle","Response"])
    if not await click("nav-matchday",true):return false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==id:
            if not b.button_pressed and not await click_button(b):return false
            break
    if not await click("stand-open-review",true):return false
    for frame in 6:await process_frame
    var stage:=node("matchday-stand-stage")
    var menu:=node("review-moment") as OptionButton
    var window:=stage.get_window()
    if not check(stage.get_meta("fixture_id")==id and menu.item_count==expected.size(),
        "Wrong stand or sequence length "+str(menu.item_count)+" "+str(expected)):return false
    for index in expected.size():
        if not await sky_pick(menu,index):return false
        var now:String=window.get_meta("moment")
        if not check(now==expected[index] and not window.get_meta("playing"),"Unexpected beat "+now):return false
        var mood:=int(stage.get_meta("crowd_mood"))
        var layers:=int(stage.get_meta("atmosphere_cues"))
        if not flags and not check(layers==0,"Unpaid effect "+now):return false
        if now=="Display":
            if not check(stage.get_meta("positioned_holders")==2 and layers==32,"Unpaid display or missing pair"):return false
        var cheers:=int(stage.get_meta("public_cheers",-1))
        var positive:=now=="OurGoals" or (now=="Response" and us>them)
        if now in ["Interval","OurGoals","TheirGoals","Response"]:
            if not check(cheers>0 if positive else cheers==0,"Public "+now+" "+str(cheers)):return false
            print("PUBLIC ",now," raised=",cheers," background=",stage.get_meta("background_marks"))
        var returned:=int(stage.get_meta("returned_flags_drawn",-1))
        if not check(int(stage.get_meta("hand_flag_painted",0))==0,"Fabricated personal flag"):return false
        if now in ["Display","Interval"] and not check(returned==0,"Repeated flag "+now):return false
        if now=="Response":
            if not check(returned==(2 if flags and us>=them else 0),"Pole holders drawn "+str(returned)):return false
            if not check(mood==outcome and layers==(32 if flags and us>=them else 0),
                "Result not reflected "+str([us,them,mood,layers])):return false
        if now in ["Display","Interval","OurGoals","TheirGoals","Response"]:
            if not await capture(now+".png"):return false
    if not await gate_button(window,"review-close"):return false
    if not await click("campaign-save-command",true):return false
    if not check(read_slot()==before,"Watching the response changed campaign state"):return false
    if not await reload_career() or not await click("campaign-save-command",true):return false
    if not check(read_slot()==before,"Reload changed match or accounts"):return false
    print("P91 MATCH RESULT PASS ",us,"-",them," mood=",outcome," flags=",flags," beats=",expected.size())
    return true
