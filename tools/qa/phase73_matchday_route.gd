extends "terrace_display_chain_route.gd"

# Extend the existing journey. Use the actual ticket, never inject a crowd or score.
func exercise() -> void:
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--window-size="):
            var dims := arg.trim_prefix("--window-size=").split("x")
            var target := Vector2i(int(dims[0]),int(dims[1]))
            if root.size != target:
                root.size = target
                for i in 4: await process_frame
            if not need(root.size == target, "Wrong viewport "+str(root.size)): return
    await super.exercise()

func set_choice(picker: OptionButton, value: int) -> bool:
    if not need(picker != null and picker.is_visible_in_tree() and not picker.disabled and value < picker.item_count,
        "Expected an available choice"): return false
    picker.select(value)
    picker.item_selected.emit(value)
    for i in 3: await process_frame
    return true

func before_fixture() -> bool:
    var stage := named("matchday-stand-stage")
    var menu := named("stand-edition-menu") as OptionButton
    var pay := named("stand-edition-order") as Button
    var first := await snapshot()
    if not need(first.Choreographies.size()==1 and stage.get_meta("occasion")=="League" and pay.disabled,"Wrong opening match"):return false
    if not await set_choice(menu,2) or not need(stage.get_meta("atmosphere_cues") == 60, "Paper rehearsal missing"):return false
    if not await set_choice(menu,0) or not need(pay.disabled and await snapshot()==first,"Rehearsal was charged"):return false
    if not await set_choice(menu,4):return false
    if not await shot("03a-quote",named("stand-camera-bar"),.02): return false
    if not need(stage.get_meta("rendered_people",0)==2 and stage.get_meta("atmosphere_sources",0)>0,
        "Expected two holders and active preview for the paid print"):return false
    if not await activate(pay):return false
    var actual := await snapshot()
    var order: Dictionary = actual.Choreographies[0]
    var choice: Dictionary = order.Edition
    var ticket := named("matchday-net-paid") as Label
    if not need(actual.Transactions.size()==first.Transactions.size()+1 and choice.Cost==48 and
        actual.Transactions.any(func(t):return t.Id==choice.Payment and t.Amount==-choice.Cost) and
        ticket.text.replace(char(160)," ")==str(int(order.Cost+choice.Cost))+local(" CU"," ед.") and named("stand-edition-order")==null, "Wrong edition payment"):return false
    if not need(DirAccess.copy_absolute(ProjectSettings.globalize_path("user://campaign-save.json"),folder.path_join("creative.json"))==OK,"Creative save failed"):return false
    print("EDITION ticket ",ticket.text," revision ",order.Design.Revision," available in ",root.size)
    return await shot("03b-composition",named("stand-camera-bar"),.02)

func press_review(window: Window, key: String) -> bool:
    var widget := named(key) as Button
    if not need(widget!=null and not widget.disabled and widget.is_visible_in_tree(), "Missing "+key):return false
    widget.grab_focus()
    await process_frame
    var called := [false]
    widget.pressed.connect(func(): called[0]=true,CONNECT_ONE_SHOT)
    for value in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = value
        window.push_input(event)
        await process_frame
    return need(called[0],"Did not activate "+key)

func after_fixture(state: Dictionary, loaded: bool) -> bool:
    var order: Dictionary = state.Choreographies[0]
    var complete := int(order.Outcome.Result)==2
    var grade:=named("matchday-display-grade") as Label
    if not need(grade and grade.is_visible_in_tree() and local("Result","Итог") in grade.text and
        (str(int(order.Outcome.Quality))+"/100") in grade.text and
        ("×" in grade.text) == (not complete),"Missing attendance effect in the display receipt"):return false
    var stage := named("matchday-stand-stage")
    if not need(complete == (not shortfall) and stage.get_meta("art_revision")==int(order.Design.Revision)
        and stage.get_meta("edition_result")==("AsOrdered" if complete else "ClothOnly"), "Unexpected deployment "+str(order.Edition)):return false
    if not await activate(named("stand-open-review") as Button):return false
    for i in 4: await process_frame
    var window := current_scene.find_child("stand-review",true,false) as Window
    if not need(window!=null and window.visible and window.size==Vector2i(root.get_visible_rect().size), "Review viewport mismatch"):return false
    var bounds := Rect2(Vector2.ZERO,window.size)
    for id in ["review-light","review-close","review-play","review-moment","review-previous","review-next"]:
        if not need(bounds.encloses(named(id).get_global_rect()),"Off-screen "+id):return false
    var prefix := "11-archive" if loaded else "05-review"
    if not loaded and not await shot(prefix+"-arrival"):return false
    if not await set_choice(named("review-light"),4):return false
    if not loaded and film:
        var seen := {}
        for i in 1500:
            var phase: String = window.get_meta("moment")
            if not seen.has(phase):
                seen[phase]=true
                if phase in ["Display","OurGoals","Whistle","Response"]:
                    for j in 17:await process_frame
                    if not await shot(prefix+"-"+phase):return false
            if not window.get_meta("playing"):break
            await process_frame
        if not need(seen.has("OurGoals") and seen.has("Whistle") and seen.has("Response"),"Missing reaction in film"):return false
    var picker := named("review-moment") as OptionButton
    if not await set_choice(picker,2):return false
    # The enlarged workshop profile explicitly seeds reduced motion. Its
    # full programme keeps smoke and paper, but suppresses glow and lamps.
    var reduced:=OS.get_cmdline_user_args().has("--workshop-zoom")
    var expected_cues:=(190 if reduced else 255) if complete else 16
    print("REVIEW MASK ",stage.get_meta("atmosphere_cues")," quality ",stage.get_meta("atmosphere_quality"))
    if not need(window.get_meta("moment")=="Display" and stage.get_meta("weather_study")==4 and
        stage.get_meta("atmosphere_cues")==expected_cues and
        (not reduced or stage.get_meta("atmosphere_quality")==0),"Inconsistent visual programme"):return false
    if complete and not need(stage.get_meta("atmosphere_sources",0)>0,"No active effects on actual display"):return false
    if not await shot(prefix+"-night"):return false
    if OS.get_cmdline_user_args().has("--lighting-series"):
        var receipt:Dictionary=state.Choreographies[0]
        var height:float=stage.get_meta("coverage")
        for idx in [5,2,1,3,0,4]:
            if not await set_choice(named("review-light"),idx):return false
            if not need(stage.get_meta("night")== (idx==5) and stage.get_meta("weather_study")==idx and
                stage.get_meta("atmosphere_cues")==expected_cues and
                is_equal_approx(stage.get_meta("coverage"),height) and
                int(stage.get_meta("art_revision"))==int(receipt.Design.Revision),"Sky changed actual print"):return false
            if not await shot(prefix+"-sky-"+str(idx)):return false
    if not loaded:
        if not await set_choice(named("review-light"),0) or not await shot(prefix+"-day"):return false
        if not await set_choice(picker,picker.item_count-3):return false
        if not need(window.get_meta("moment")=="OurGoals" and stage.get_meta("crowd_mood")==8,"Expected goal celebration"):return false
        if not await shot(prefix+"-goals") or not await press_review(window,"review-next"): return false
        if not need(window.get_meta("moment")=="Whistle" and stage.get_meta("crowd_mood")==9,"Expected final whistle"):return false
        if not await shot(prefix+"-whistle") or not await press_review(window,"review-next"):return false
        if not need(window.get_meta("moment")=="Response","Missing full-time response"):return false
    if not await press_review(window,"review-close"):return false
    for i in 3:await process_frame
    if not need(stage.is_visible_in_tree() and await snapshot()==state,"Review changed campaign data"):return false
    print("REVIEW PASS ",root.size," full=",complete," archive=",loaded," paid r",order.Design.Revision)
    return true
