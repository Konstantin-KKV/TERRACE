extends "terrace_display_chain_route.gd"

# Borrow the existing fresh randomized user:// profile, start menu, keyboard
# controls and camera capture helpers. All writes stay in that disposable profile.
var source := ""
var expected: Dictionary
var steps := 0

func exercise() -> void:
    var start := button("New campaign", "Новая кампания")
    if not need(start != null,"Missing launcher action"):return
    start.pressed.emit()
    await scene_changed
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    if not need(not FileAccess.file_exists(path) and folder.is_absolute_path(),"Isolated profile and fresh capture directory required"):return
    DirAccess.make_dir_recursive_absolute(path.get_base_dir())
    source = OS.get_environment("TERRACE_GROUND_CASES")
    var single := OS.get_environment("TERRACE_GROUND_ONLY")
    var base := folder
    for key in ["04-sparse","02-important","03-away","05-high"]:
        if single != "" and single != key:continue
        folder = base.path_join(key)
        if not need(DirAccess.make_dir_recursive_absolute(folder)==OK, "Cannot create output"):return
        var original := source.path_join(key + ".json")
        expected = JSON.parse_string(FileAccess.get_file_as_string(source.path_join(key+".expected.json")))
        if not need(source.is_absolute_path() and expected.key == key and FileAccess.get_sha256(original).to_upper()==expected.sha256 and
                DirAccess.copy_absolute(original,path)==OK,"Save checksum or staging failed"): return
        steps = 0
        if not await journey(key):
            await shot("failure")
            return
        print("GROUND PASS ",key," ",local("EN","RU")," ",root.size," pressure=",expected.pressure,
            " attendance=",expected.attendees," public=",expected.density," actions=",steps)
    print("GODOT STAND JOURNEYS PASS ",root.size)

func press(target: Button) -> bool:
    steps += 1
    return await activate(target)

func journey(key: String) -> bool:
    if not await press(button("Load","Загрузить")):return false
    for elapsed in 1200:
        await process_frame
        if named("campaign-loading") == null: break
    if not need((named("campaign-status") as Label).text==local("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    if not await press(named("nav-matchday") as Button):return false
    var selected := false
    for post in current_scene.find_children("*","Button",true,false):
        if post.is_visible_in_tree() and post.get_meta("fixture_id","")==expected.fixture:
            if not post.button_pressed and not await press(post):return false
            selected = true
            break
    if not need(selected,"Target fixture not on the native rail "+key):return false
    if not await shot("01-booked",named("matchday-ticket-title"),.14):return false
    print("GROUND OPEN ",key," ",expected.date)
    if not expected.away and not await review(false):return false
    if not await press(button("To next fixture","К матчу")):return false
    var state := await snapshot()
    steps += 1
    if not need(state.CurrentDate == expected.date,"Clock advanced to a different match"):return false
    var fixture: Array = state.Fixtures.filter(func(f):return gid(f.Id)==expected.fixture)
    var plans: Array = state.MatchdayPlans.filter(func(p):return gid(p.FixtureId)==expected.fixture and gid(p.OrganizationId)==expected.group)
    if not need(fixture.size()==1 and fixture[0].Result.HomeGoals==expected.home and fixture[0].Result.AwayGoals==expected.awayGoals and
        plans.size()==1 and plans[0].Outcome.AttendeeIds.size()==expected.attendees,"Saved result or turnout differs from simulator"):return false
    if expected.away and not await press(named("travel-open-end") as Button):return false
    if not await shot("02-result",named("matchday-stand-stage"),.13):return false
    if not await review(true):return false
    var after := await snapshot()
    steps += 1
    for field in ["CurrentDate","Transactions","MatchdayPlans","Choreographies","Fixtures","History"]:
        if not need(after[field]==state[field],"Review altered "+field):return false
    return true

func in_review(window: Window,id: String) -> bool:
    var ctrl := window.find_child(id,true,false) as Button
    if not need(ctrl != null and ctrl.is_visible_in_tree() and not ctrl.disabled,"Unavailable button "+id):return false
    if not need(window.get_visible_rect().encloses(ctrl.get_global_rect()),"Clipped review button "+id):return false
    var fired := [false]
    ctrl.pressed.connect(func():fired[0]=true, CONNECT_ONE_SHOT)
    ctrl.grab_focus()
    await process_frame
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        window.push_input(event,true)
        await process_frame
    steps += 1
    return need(fired[0],"Review keyboard input failed "+id)

func review(played: bool) -> bool:
    var stage := named("matchday-stand-stage")
    if not need(stage != null and stage.is_visible_in_tree(),"Stand not visible"):return false
    var prefix := "played-" if played else "preview-"
    if not need(stage.get_meta("visiting_view")==expected.away and stage.get_meta("occasion")==expected.pressure and
            is_equal_approx(stage.get_meta("public_fraction"),expected.density),"Wrong match context "+prefix):return false
    if played and not need(stage.get_meta("known_group")==expected.attendees and stage.get_meta("edition_result")==expected.edition,
        "Wrong historical group or creative result"):return false
    if not await press(named("stand-open-review") as Button):return false
    var window := current_scene.find_child("stand-review",true,false) as Window
    if not need(window != null and window.visible and window==stage.get_window(),"Review was not opened"):return false
    if window.get_meta("playing") and not await in_review(window,"review-play"):return false
    var moments: Array = expected.played if played else expected.preview
    for i in moments.size():
        if i > 0 and not await in_review(window,"review-next"): return false
        await present_frame()
        if not need(window.get_meta("moment")==moments[i] and not window.get_meta("playing"),"Unexpected episode "+moments[i]):return false
        if moments[i] == "Entrance":
            print("GROUND CROWD ",expected.key," ",prefix,stage.get_meta("rendered_people")," background=",stage.get_meta("background_marks"))
            if played and not need(stage.get_meta("rendered_people")==expected.attendees,"Projected attendance diverged"):return false
        if moments[i] == "Display":
            print("GROUND DISPLAY ",expected.key," ",prefix," cues=",stage.get_meta("atmosphere_cues"),
                " sources=",stage.get_meta("atmosphere_sources")," flags=",stage.get_meta("atmosphere_flags"),
                " scarves=",stage.get_meta("atmosphere_scarves"))
            if not need((int(stage.get_meta("deployed_materials",0)) & 32) != 0 and
                stage.get_meta("handheld_flags",0) + stage.get_meta("fixed_flag_sockets",0) > 0,
                "The coordinated flag order must use the flag fabric and supports"):return false
            if not need(stage.get_meta("atmosphere_cues")>0 and stage.get_meta("atmosphere_sources")>0,"Missing approved programme"):return false
        if moments[i] in ["Entrance","Display","Whistle"]:
            var frame := window.get_texture().get_image()
            if not need(frame.save_png(folder.path_join(prefix+moments[i]+".png"))==OK,"Cannot save full-screen observation"):return false
    if not await in_review(window,"review-previous"):return false
    if not need(window.get_meta("moment")==moments[-2],"Step back did not seek"):return false
    if not await in_review(window,"review-close"):return false
    for i in 3: await process_frame
    return need(stage.get_window()==root and stage.is_visible_in_tree(),"Review failed to restore the stand")
