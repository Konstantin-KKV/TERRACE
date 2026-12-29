extends "phase8_circuit_route.gd"

func press_choice(panel:Window,button:Button,keyboard:bool)->bool:
    if not check(not button.disabled and button.is_visible_in_tree() and panel.get_visible_rect().encloses(button.get_global_rect()),
        "Unreachable directory action "+str(button.name)):return false
    var triggered:=[false]
    button.pressed.connect(func():triggered[0]=true,CONNECT_ONE_SHOT)
    if keyboard:
        button.grab_focus()
        await key_in(panel,KEY_SPACE)
    else:
        var point:=button.get_global_rect().get_center()+Vector2(panel.position)
        var motion:=InputEventMouseMotion.new()
        motion.position=point
        motion.global_position=point
        root.push_input(motion,true)
        for down in [true,false]:
            var event:=InputEventMouseButton.new()
            event.button_index=MOUSE_BUTTON_LEFT
            event.position=point
            event.pressed=down
            event.global_position=point
            event.button_mask=MOUSE_BUTTON_MASK_LEFT if down else 0
            root.push_input(event,true)
    for i in 4:await process_frame
    if not triggered[0]:
        print("SHORTLIST hit ",button.name," ",panel.position," ",panel.size," ",button.get_global_rect()," ",panel.gui_get_hovered_control())
        await capture("00-hit.png")
    return check(triggered[0],"Did not activate preview command")

func run()->void:
    var profile:="terrace-draw-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot"):return
    var flags:=OS.get_cmdline_user_args()
    russian=flags.has("--language=ru")
    var menu:=str(ProjectSettings.get_setting("application/run/main_scene"))
    change_scene_to_file(menu)
    await scene_changed
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    (named_control("start-setup") as FoldableContainer).folded=false
    var format:=named_control("start-format") as OptionButton
    format.select(format.get_item_index(22))
    format.item_selected.emit(format.selected)
    var seed_field:=named_control("start-seed") as LineEdit
    seed_field.text="99"
    for i in 6:await process_frame
    var original:=(named_control("start-home-end") as Button).text
    var chosen:=""
    for step in 2:
        if not await click("start-home-end",true):return
        for i in 6:await process_frame
        var panel:=named_control("start-directory") as Window
        var search:=named_control("directory-filter") as LineEdit
        var listing:=named_control("directory-list") as ItemList
        var choose_button:=named_control("directory-choose") as Button
        var suggest:=named_control("directory-suggest") as Button
        var undo:=named_control("directory-undo") as Button
        var group:=named_control("directory-group") as Label
        if not check(panel!=null and panel.visible and listing.item_count==40 and undo.disabled,"Stale suggestion"):return
        await type_query(panel,"zzzz")
        if not check(choose_button.disabled and suggest.disabled and undo.disabled,"Empty list suggested a group"):return
        search.select_all()
        await type_query(panel,"Sao Paulo")
        if not check(listing.item_count==2 and not suggest.disabled,"Accent-insensitive pair unavailable"):return
        var first:=group.text
        if not await press_choice(panel,suggest,step==0):return
        var second:=group.text
        if not check(first!=second and listing.get_selected_items()[0]==1 and not undo.disabled,"Suggestion outside pair"):return
        if not await press_choice(panel,undo,step!=0):return
        print("UNDO ",step," ",first," / ",group.text," ",listing.get_selected_items()," disabled=",undo.disabled)
        if not check(first==group.text and undo.disabled and listing.get_selected_items()[0]==0,"Undo changed selection"):return
        if not await press_choice(panel,suggest,step!=0):return
        if not check(group.text==second and seed_field.text=="99" and not FileAccess.file_exists(save_path),
            "Preview changed seed or created a save"):return
        if step==0:
            await key_in(root,KEY_ESCAPE)
            for i in 4:await process_frame
            print("ESC ",is_instance_valid(panel)," state ",(named_control("start-home-end") as Button).text==original)
            if not check(not is_instance_valid(panel) and (named_control("start-home-end") as Button).text==original,
                "Exit accepted a suggestion"):return
        else:
            chosen=second
            if not await capture("01-filtered.png"):return
            if not await press_choice(panel,choose_button,true):return
    if not check(not FileAccess.file_exists(save_path) and seed_field.text=="99","Choosing a group committed a campaign"):return
    if not await capture("02-choice.png") or not await click("start-new",true):return
    for i in 14:await process_frame
    if not await capture("03-hq.png") or not await click("campaign-advance-day",true):return
    var result:=await read_pointer_save()
    var start:Dictionary=result.CircuitOrigin
    var clubs:Array=result.Organizations.filter(func(o):return o.Id==start.Group)
    if not check(result.CurrentDate=="2026-07-02" and result.SelectedOrganizationId==start.Group and start.Seed==99
        and clubs.size()==1 and chosen.begins_with(clubs[0].Name),"A different campaign opened"):return
    var digest:=FileAccess.get_sha256(save_path)
    change_scene_to_file(menu)
    await scene_changed
    for i in 5:await process_frame
    if not await click(choose("Continue campaign","Продолжить кампанию")):return
    var limit:=Time.get_ticks_msec()+60000
    while find_button("nav-group",true)==null and Time.get_ticks_msec()<limit:await process_frame
    if not check(await read_pointer_save()==result,"Resume changed confirmed group"):return
    print("P9 SHORTLIST PASS ",root.size," ",choose("EN","RU")," ",digest)
    root.close_requested.emit()
