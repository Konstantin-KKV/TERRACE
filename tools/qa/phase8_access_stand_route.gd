extends "phase73_matchday_route.gd"

# Navigate the paid fixture and its archive without assigning focus inside
# either dialog. The parent owns a fresh user:// profile and the actual order.
const MIX := {"Stadium":95, "Chants":90, "Percussion":0, "Atmosphere":85}
const REDUCED := ["reduced-motion","reduced-lighting","reduced-smoke"]

func send_key(window: Window, code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        if is_instance_valid(window) and window.visible:
            window.push_input(event)
        await process_frame

func reach(window: Window, key: String) -> bool:
    var target := named(key)
    if not need(target!=null and target.is_visible_in_tree() and target.get_viewport()==window,
        "Missing active control "+key):return false
    var path: Array[String] = []
    for i in 48:
        var focus := window.gui_get_focus_owner()
        if focus==target:return true
        var here := str(focus.name) if focus else "<none>"
        if here in path:break
        path.append(here)
        await send_key(window,KEY_TAB)
    return need(false,"Tab cannot reach "+key+" via "+str(path))

func press_focused(window: Window,key: String) -> bool:
    if not await reach(window,key):return false
    var action := named(key) as Button
    if not need(action!=null and not action.disabled,"Disabled action "+key):return false
    var used := [false]
    action.pressed.connect(func():used[0]=true,CONNECT_ONE_SHOT)
    await send_key(window,KEY_SPACE)
    return need(used[0],"Space did not activate "+key)

func levels() -> bool:
    var cfg := ConfigFile.new()
    if not need(cfg.load("user://presentation.cfg")==OK,"No saved presentation settings"):return false
    for channel in MIX:
        var bus := AudioServer.get_bus_index(channel)
        if not need(bus>0,"Missing sound bus "+channel):return false
        var gain := 0 if AudioServer.is_bus_mute(bus) else roundi(100*db_to_linear(AudioServer.get_bus_volume_db(bus)))
        if not need(gain==MIX[channel] and cfg.get_value("presentation",channel.to_lower()+"_volume",-1)==gain,
            "Gain not retained "+channel+" = "+str(gain)):return false
    for key in REDUCED:
        if not need(cfg.get_value("presentation",key.replace("-","_"),false),"Preference lost "+key):return false
    return true

func configure_review() -> bool:
    if not named("presentation-open").is_visible_in_tree() and not await activate(named("campaign-tools") as Button):return false
    if not await activate(named("presentation-open") as Button):return false
    for i in 5:await process_frame
    var panel := current_scene.find_child("presentation-settings",true,false) as ConfirmationDialog
    if not need(panel!=null and panel.visible and panel.gui_get_focus_owner()==named("presentation-volume"),
        "Settings did not start at the master slider"):return false
    for channel in MIX:
        var key: String = "presentation-volume-"+channel.to_lower()
        if not await reach(panel,key):return false
        var slider := named(key) as HSlider
        if not need(slider!=null and not slider.accessibility_name.is_empty(),"Unlabelled slider "+key):return false
        await send_key(panel,KEY_HOME if MIX[channel]==0 else KEY_END)
        if MIX[channel]!=0:
            while slider.value > MIX[channel]:
                var before := slider.value
                await send_key(panel,KEY_LEFT)
                if not need(slider.value<before,"Stuck fader "+key):return false
        if not need(slider.value==MIX[channel],"Unexpected value for "+key):return false
    for key in REDUCED:
        if not await press_focused(panel,"presentation-"+key):return false
    for key in ["disable-flashes","reduced-crowd-motion","disable-camera-shake"]:
        var imposed := named("presentation-"+key) as CheckButton
        if not need(imposed!=null and imposed.disabled and imposed.button_pressed,"Motion override missing "+key):return false
    if not await shot("04-access-settings") or not await press_focused(panel,"presentation-apply"):return false
    for i in 4:await process_frame
    return need(not is_instance_valid(panel) or not panel.visible,"Settings remained open") and levels()

func after_fixture(state: Dictionary, loaded: bool) -> bool:
    var result := named("stand-score-source") as Button
    if not need(result!=null and result.is_visible_in_tree() and not result.disabled,
        "Missing public result link"):return false
    var width := result.get_theme_font("font").get_string_size(result.text,HORIZONTAL_ALIGNMENT_LEFT,
        -1,result.get_theme_font_size("font_size")).x
    var row := result.get_parent() as HBoxContainer
    if not need(row!=null and result.size.x>=width and row.size.y<=95,
        "Clipped result or inflated report, link="+str(result.size)+" text="+str(width)+" row="+str(row.size)):return false
    if not loaded and not await configure_review():return false
    if not levels():return false
    var opener := named("stand-open-review") as Button
    var stage := named("matchday-stand-stage")
    if not await activate(opener):return false
    for i in 6:await process_frame
    var window := current_scene.find_child("stand-review",true,false) as Window
    if not need(window!=null and window.visible and window.gui_get_focus_owner()==named("review-play")
        and not window.get_meta("playing") and window.get_meta("moment")=="Arrival",
        "Reduced motion autoplay or misplaced initial focus"):return false
    var picker := named("review-moment") as OptionButton
    if not need(picker!=null and not picker.accessibility_name.is_empty(),"An accessible scene name is required"):return false
    var prefix := "11-access" if loaded else "05-access"
    if not await reach(window,"review-light") or not await reach(window,"review-moment"):return false
    for cue in ["Entrance","Display"]:
        if not await press_focused(window,"review-next"):return false
        if not need(window.get_meta("moment")==cue and not window.get_meta("playing"),"Unexpected review moment "+cue):return false
    for i in 5:await process_frame
    if not need(stage.get_meta("atmosphere_quality")==0 and stage.get_meta("atmosphere_cues")==(16 if shortfall else 60)
        and stage.get_meta("visible_extent")==stage.get_meta("coverage")
        and local("Opening display","Раскрытие") in picker.text,"Missing reduced display or text equivalent"):return false
    if not await shot(prefix+"-display"):return false
    if not await press_focused(window,"review-previous") or window.get_meta("moment")!="Entrance":
        return need(false,"Previous scene did not step back")
    for step in picker.item_count:
        if picker.selected==picker.item_count-1:break
        var previous := picker.selected
        if not await press_focused(window,"review-next"):return false
        if not need(picker.selected==previous+1,"Skipped a scene"):return false
        if window.get_meta("moment")=="Whistle":
            if not need(local("Final whistle","Финальный свисток") in picker.text,"Missing whistle caption"):return false
            if not await shot(prefix+"-whistle"):return false
    if not need(window.get_meta("moment")=="Response" and (named("review-next") as Button).disabled,
        "No final reaction or enabled next scene beyond the result"):return false
    if not await press_focused(window,"review-close"):return false
    for i in 5:await process_frame
    if not need(root.gui_get_focus_owner()==opener and stage.is_visible_in_tree(),"Closing the review lost the source"):return false
    if not need(await snapshot()==state,"The accessible review mutated the paid fixture"):return false
    print("GODOT REVIEW ACCESS PASS ",local("EN","RU")," ",root.size," loaded=",loaded," mix=95/90/0/85")
    return true
