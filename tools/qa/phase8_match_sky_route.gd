extends "phase8_gate_review.gd"

func sky_pick(menu:OptionButton,index:int)->bool:
    if not check(menu!=null and menu.is_visible_in_tree() and index<menu.item_count and
        not menu.disabled,"Missing lighting menu or moment"):return false
    menu.select(index)
    menu.item_selected.emit(index)
    for i in 4:await process_frame
    return true

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var sky:="Rain" if args.has("--rain") else ("Cloud" if args.has("--cloud") else "Clear")
    var label:String={"Rain":choose("rain","дождь"),"Cloud":choose("cloud","облачно"),"Clear":choose("clear","ясно")}[sky]
    var forecast:int={"Rain":2,"Cloud":3,"Clear":0}[sky]
    var game:Dictionary=before.Fixtures[0]
    var id:String=game.Id.replace("-","")
    var records:Array=before.History.filter(func(h):return h.Type=="FixtureResult" and game.Id in h.RelatedEntityIds)
    if not check(records.size()==1 and game.Result.HomeGoals==3 and game.Result.AwayGoals==1,"Unmatched score"):return false
    var source:String=records[0].Id.replace("-","")
    if not await click("nav-matchday",true):return false
    var found:=false
    for b in node("fixture-binding").find_children("*","Button",true,false):
        if b.get_meta("fixture_id","")==id:
            found=true
            if not b.button_pressed and not await click_button(b):return false
            break
    var stage:=node("matchday-stand-stage")
    var button:=node("stand-score-source") as Button
    var menu:=node("matchday-light") as OptionButton
    if not check(found and stage!=null and menu!=null and menu.selected==6 and "19:00" in menu.text and label in menu.text
        and stage.get_meta("fixture_id")==id and stage.get_meta("fixture_sky")==sky and stage.get_meta("fixture_light")
        and int(stage.get_meta("weather_study"))==forecast and button!=null and button.get_meta("source")==source
        and "3–1" in button.text,"Opening light, result or match identity wrong"):return false
    if not await capture_folio("01-record.png",node("stand-camera-bar")):return false
    if not await click("stand-open-review",true):return false
    for i in 4:await process_frame
    var window:=current_scene.find_child("stand-review",true,false) as Window
    var beat:=node("review-moment") as OptionButton
    var light:=node("review-light") as OptionButton
    if not check(window!=null and window.visible and beat!=null and light!=null and light.selected==6
        and label in light.text and beat.item_count==10,"Reconstruction has the wrong score sequence"):return false
    var bounds:=Rect2(Vector2.ZERO,window.size)
    for key in ["review-light","review-close","review-play","review-moment","review-previous","review-next"]:
        if not check(bounds.encloses(node(key).get_global_rect()),"Off-screen review control "+key):return false
    if not await sky_pick(beat,1):return false
    var feet:PackedVector2Array=stage.get_meta("holder_feet",PackedVector2Array())
    var heights:PackedFloat32Array=stage.get_meta("holder_heights",PackedFloat32Array())
    if not check(feet.size()==2 and heights.size()==2 and feet[0].distance_to(feet[1])>heights[0]
        and stage.get_meta("deployed_cells")==0 and stage.get_meta("visible_gripping_hands")==0,
        "People or clear hands missing before the lift"):return false
    if not await sky_pick(beat,2):return false
    if not check(stage.get_meta("holder_feet")==feet and stage.get_meta("holder_heights")==heights
        and stage.get_meta("visible_gripping_hands")==4 and stage.get_meta("handheld_flags")==2
        and stage.get_meta("fixed_flag_sockets")==22 and stage.get_meta("deployed_cells")==24,
        "The flag line jumped or an extra bearer appeared"):return false
    if not check(window.get_meta("moment")=="Display" and stage.get_meta("fixture_daylight")=="Day"
        and not stage.get_meta("night") and stage.get_meta("coverage")==1.0,"Opening display or first light lost"):return false
    if not check(absf(stage.get_meta("public_fraction")-(.635 if sky=="Rain" else .71))<.001
        and stage.get_meta("visible_extent",0.0)>.99,"Mismatch in the standing bank or flags"):return false
    print("OPENING BANK ",stage.get_meta("public_fraction")," marks=",stage.get_meta("background_marks"))
    if not await capture("02-display.png"):return false
    if not await sky_pick(beat,4):return false
    if not check(window.get_meta("moment")=="Interval" and stage.get_meta("fixture_daylight")=="Dusk",
        "No change of light at half time"):return false
    if not await capture("03-break.png"):return false
    if not await sky_pick(light,0) or not await sky_pick(beat,6):return false
    if not check(window.get_meta("moment")=="OurGoals" and "3" in beat.text and not stage.get_meta("fixture_light")
        and stage.get_meta("weather_study")==0 and not stage.get_meta("night"),"Manual study or home goals lost"):return false
    if not await gate_button(window,"review-next"):return false
    if not check(window.get_meta("moment")=="TheirGoals" and "1" in beat.text,"Wrong visiting goals"):return false
    if not await sky_pick(light,6) or not await sky_pick(beat,9):return false
    if not check(window.get_meta("moment")=="Response" and stage.get_meta("fixture_daylight")=="Lamps"
        and stage.get_meta("visible_extent",1.0)==0 and stage.get_meta("night") and stage.get_meta("fixture_light")
        and stage.get_meta("weather_study")== (5 if sky=="Clear" else forecast),"Failed to restore match conditions"):return false
    if not check(stage.get_meta("holder_feet")==feet and stage.get_meta("holder_heights")==heights
        and stage.get_meta("visible_gripping_hands")==0 and stage.get_meta("deployed_cells")==0
        and stage.get_meta("fixed_flag_sockets")==0 and stage.get_meta("rendered_people")==2,
        "People moved or flags stayed up after full time"):return false
    print("END LINE ",feet," heights=",heights)
    if not await capture("04-lamps.png") or not await gate_button(window,"review-close"):return false
    for i in 4:await process_frame
    if not check(stage.get_meta("fixture_daylight")=="Day" and not stage.get_meta("night"),"Review changed the ticket"):return false
    if not await click("stand-score-source",true):return false
    for i in 5:await process_frame
    if not check(node("archive-open-document").get_meta("history_id","")==source,"Opened a different match"):return false
    if not await capture_folio("05-source.png",node("archive-selected-detail")):return false
    var state:=await read_pointer_save()
    if not check(state.Fixtures==before.Fixtures and state.Choreographies==before.Choreographies
        and state.History==before.History and state.Transactions==before.Transactions,"Light study changed the season"):return false
    print("GODOT CONDITIONS PASS ",choose("EN","RU")," ",root.size," sky=",sky," score=3-1 source=1")
    return true
