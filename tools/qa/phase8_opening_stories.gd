extends "phase8_study_council_route.gd"

func run()->void:
    var isolated:="terrace-story-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==isolated and not FileAccess.file_exists(save_path),"Unsafe story slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var which:=-1
    for i in 6:
        if OS.get_cmdline_user_args().has("--story-"+str(i)):which=i
    if not check(which>=0 and change_scene_to_file("res://StartScene.tscn")==OK,"Missing story option"):return
    await scene_changed
    (node("start-setup") as FoldableContainer).folded=false
    var format:=node("start-format") as OptionButton
    var stories:=node("start-story") as OptionButton
    if not check(stories!=null and not stories.visible and stories.item_count==6,"Unexpected ordinary menu"):return
    for i in format.item_count:
        if format.get_item_text(i)==choose("Stand stories","Истории трибун"):
            format.select(i)
            format.item_selected.emit(i)
            break
    if not check(stories.is_visible_in_tree(),"No story selector"):return
    stories.select(which)
    stories.item_selected.emit(which)
    (node("start-seed") as LineEdit).text="99"
    stories.grab_focus()
    for i in 7:await process_frame
    if not await capture("01-start.png"):return
    if not await click("start-new",true):return
    if not await wait_for("nav-group"):return
    for i in 9:await process_frame
    var state:=await read_pointer_save()
    if not check(state.has("Opening") and state.Opening.Kind==which and state.CurrentDate==state.Opening.Day and
        state.SelectedOrganizationId==state.Opening.Group.Value and
        state.History.filter(func(h):return h.Type=="OpeningAssembly").size()==1,"Wrong start register"):return
    print("STORY ",which," ",state.Opening)
    if not await capture("02-hq.png") or not await reload_career():return
    if not await click("nav-culture",true) or not await click("read-programme",true):return
    var reserve:=node("community-reserve") as Button
    if reserve.disabled and node("community-other-date").is_visible_in_tree():
        if not await click("community-other-date",true):return
    if not check(not reserve.disabled,"Programme cannot be booked"):return
    if not await click("community-reserve",true):return
    var booked:=await read_pointer_save()
    if not check(booked.CommunityEvents.size()==state.CommunityEvents.size()+1 and
        booked.CommunityEvents.back().OrganizationId==state.SelectedOrganizationId,"Booking not made by this group"):return
    if not await click("campaign-advance-week",true):return
    var saved:=await read_pointer_save()
    var resolved:Dictionary=saved.CommunityEvents.filter(func(m):return m.Id==booked.CommunityEvents.back().Id)[0]
    if not check(saved.Opening==state.Opening and resolved.Outcome!=null and
        resolved.Outcome.Impact>0 and saved.CurrentDate!=state.CurrentDate,"No actual result"):return
    if not await reload_career():return
    var reopened:=await read_pointer_save()
    if not check(reopened==saved,"Story changed after loading"):return
    if not await click("nav-culture",true) or not await click("read-programme",true):return
    if not await capture_folio("03-programme.png",node("community-event-archive")):return
    print("GODOT STORIES PASS ",which," ",root.size," ",saved.CurrentDate," impact=",resolved.Outcome.Impact)
    root.close_requested.emit()
