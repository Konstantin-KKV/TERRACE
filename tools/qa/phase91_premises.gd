extends "room_environment_route.gd"

func wait_layout()->void:
    for frame in 6:await process_frame

func capture(state:String)->void:
    var stages:={"informal":1,"rented":2,"fit-out":2,"fitted":3,"cultural-centre":4,"lost":1}
    if not stages.has(state):
        await super.capture(state)
        return
    await wait_layout()
    var scroll:=named("campaign-scroll") as ScrollContainer
    var bookmark:=scroll.scroll_vertical
    scroll.scroll_vertical=0
    await wait_layout()
    var page:=named("hq-front")
    var view:=scroll.get_global_rect().grow(1)
    if not expect(page and view.encloses(page.get_global_rect()) and page.get_meta("premises_tier",-1)==stages[state]
        and page.get_meta("premises_mesh",0)==1,"Wrong level or missing room "+state):return
    var used:Array[Rect2]=[]
    for item in page.find_children("front-*","Button",false,false):
        var bounds:Rect2=item.get_global_rect()
        expect(view.encloses(bounds) and not item.disabled and item.focus_mode==Control.FOCUS_ALL
            and not item.accessibility_name.is_empty(),"Unreachable activity "+item.name)
        for previous in used:
            expect(not previous.intersects(bounds.grow(-1)),"Overlapping actions "+item.name)
        used.append(bounds)
    for entry in ["board","archive","council","workshop","cash","room","away","contacts","atlas","keepsake","album","week"]:
        if not expect(named("front-"+entry) and named("front-"+entry).is_visible_in_tree(),"Missing "+entry):return
    var desk:=named("front-room") as Button
    var amount:=(named("hq-cash") as Label).text
    if not expect(str(stages[state]) in desk.tooltip_text and amount in (named("front-cash") as Button).tooltip_text,
        "Cover and ledger disagree "+state):return
    var folder:=OS.get_environment("TERRACE_CAPTURE_DIR")
    RenderingServer.force_draw(false)
    expect(root.get_texture().get_image().save_png(folder.path_join("room-"+state+".png"))==OK,"Room image not saved")
    print("P91 PREMISES ",state," ",page.get_meta("premises_key")," cash=",amount," controls=",used.size())
    if "--walk" in OS.get_cmdline_user_args() and state!="fit-out":
        var routes:={"board":"matchday","cash":"records","archive":"records","council":"group","workshop":"culture"}
        for action in routes:
            var button:=named("front-"+action) as Button
            if not expect(button and view.encloses(button.get_global_rect()),"Off-screen "+action):return
            var point:=button.get_global_rect().get_center()
            var move:=InputEventMouseMotion.new()
            move.position=point
            root.push_input(move,true)
            for down in [true,false]:
                var event:=InputEventMouseButton.new()
                event.button_index=MOUSE_BUTTON_LEFT
                event.position=point
                event.pressed=down
                root.push_input(event,true)
            await wait_layout()
            if not expect((named("nav-"+routes[action]) as Button).button_pressed,"Missed "+action+" at "+state):return
            if action=="archive" and not expect(named("archive-desk").is_visible_in_tree(),"Wrong archive"):return
            if action=="workshop" and not expect(named("design-canvas").is_visible_in_tree(),"Wrong tool"):return
            if not await press(named("nav-overview")):return
            scroll.scroll_vertical=0
            await wait_layout()
            if not expect(named("hq-front").get_meta("premises_tier",-1)==stages[state] and
                (named("hq-cash") as Label).text==amount,"Visiting "+action+" changed premises or cash"):return
        print("P91 PREMISES WALK ",state," ",routes.size())
    scroll.scroll_vertical=bookmark
    await wait_layout()
    await super.capture(state)
