extends "phase8_match_sky_route.gd"

func capacity(before:Dictionary)->bool:
    var game:Dictionary=before.Fixtures[0]
    var id:String=game.Id.replace("-","")
    var still:=OS.get_cmdline_user_args().has("--still")
    var songs:Array=before.ChantPlans.filter(func(song):return song.FixtureId==game.Id and song.OrganizationId==before.SelectedOrganizationId)
    var song:Dictionary=songs.front() if not songs.is_empty() else {}
    var echo:bool=not song.is_empty() and song.MotifId=="two-ends-echo"
    var raised:bool=not before.Choreographies.is_empty()
    var voices:int=0 if song.is_empty() else song.Outcome.Voices.size()
    if still:
        if not await click("presentation-open",true):return false
        var dialog:=current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
        var reduce:=dialog.find_child("presentation-reduced-motion",true,false) as CheckButton
        reduce.button_pressed=true
        dialog.get_ok_button().pressed.emit()
        for i in 4:await process_frame
    if not await click("nav-matchday",true):return false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==id:
            if not b.button_pressed and not await click_button(b):return false
            break
    if not await click("stand-open-review",true):return false
    for i in 5:await process_frame
    var stage:=node("matchday-stand-stage")
    var menu:=node("review-moment") as OptionButton
    var window:=stage.get_window()
    if not check(stage.get_meta("fixture_id")==id and stage.get_meta("recorded_voices",0)==voices and
        stage.get_meta("rendered_people")==2,"Lost paid party or recorded voices"):return false
    if not await sky_pick(menu,2 if raised else 1):return false
    if raised:
        if not check(window.get_meta("moment")=="Display" and stage.get_meta("positioned_holders")==2 and
            stage.get_meta("active_voice_parts",0)==0 and stage.get_meta("visible_gripping_hands")==4,
            "A grip was lost during deployment"):return false
        if not await capture("01-held.png"):return false
    if not await gate_button(window,"review-play"):return false
    var samples:=0
    var masks:=PackedInt32Array()
    var until:=Time.get_ticks_msec()+15000
    while Time.get_ticks_msec()<until:
        await RenderingServer.frame_post_draw
        var beat:String=window.get_meta("moment")
        if beat=="Interval":break
        if beat!="Play":continue
        samples+=1
        var part:int=stage.get_meta("active_voice_parts",0)
        if masks.is_empty() or masks[-1]!=part:masks.append(part)
        if part>0 and not check(stage.get_meta("visible_extent")==0.0 or not raised,"Raised work moved with a voice"):return false
    if not await gate_button(window,"review-play"):return false
    print("CHORUS ",samples," frames ",voices," voices echo=",echo," cloth=",raised," still=",still," parts=",masks)
    if not check(samples>10 and window.get_meta("moment")=="Interval" and stage.get_meta("active_voice_parts",0)==0,
        "Missed interval or lingering response"):return false
    if still or voices==0:
        if not check(masks==PackedInt32Array([0]),"Invented a response"):return false
    elif echo:
        if not check(1 in masks and 2 in masks and 3 not in masks and masks.find(1)<masks.find(2),
            "No distinct call and answer"):return false
    elif not check(3 in masks and 0 in masks,"No shared response or no rest"):return false
    if not await sky_pick(menu,3 if raised else 2):return false
    var caption:String=stage.get_meta("review_chant","")
    if voices>0 and not check(choose("Voices 2","Голосов 2") in caption,"Missing voice count "+caption):return false
    if not await capture("02-voices.png"):return false
    if not await gate_button(window,"review-close"):return false
    for i in 5:await process_frame
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    for key in ["ChantPlans","Transactions","Fixtures","History","Choreographies","PassportStamps","MatchdayPlans"]:
        if not check(after[key]==before[key],"Review changed "+key):return false
    print("GODOT CHORUS PASS ",choose("EN","RU")," ",samples," frames")
    return true
