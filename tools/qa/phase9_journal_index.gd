extends "phase8_platform_route.gd"

func rest_layout()->void:
    for frame in 7:await process_frame

func capacity(_before:Dictionary)->bool:
    if not await click("campaign-career-mode",true):return false
    return await contribution(await read_pointer_save())

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var observe:=flags.has("--observe")
    var failures:=0
    var samples:=0
    if not await click("read-day",true):return false
    await rest_layout()
    var index:=platform_control("journal-index") as HFlowContainer
    if not check(index and platform_control("journal-back"),"No open chapter"):return false
    var tabs:=index.find_children("*","Button",true,false)
    var expected:=12+int(flags.has("--member"))+2*int(flags.has("--collection"))
    if not check(tabs.size()==expected,"Lost buttons in index: "+str(tabs.size())+" vs "+str(expected)):return false
    if not observe:
        var groups:=index.find_children("journal-section-*","VBoxContainer",false,false)
        if not check(groups.size()==5,"Expected five sections"):return false
        for group in groups:
            if not check(group.find_children("*","Button",true,false).size()>0,"Empty group "+str(group.name)):return false
    var scroll:=platform_control("campaign-scroll") as ScrollContainer
    if not check((platform_control("read-duties")!=null)==flags.has("--member") and
        (platform_control("read-ticket-box")!=null)==flags.has("--collection") and
        (platform_control("read-shirt-counter")!=null)==flags.has("--collection"),"Wrong chapters "+str(tabs.size())):return false
    var sizes:=[root.size]
    if flags.has("--resize"):sizes=[Vector2i(1280,720),Vector2i(1366,768),Vector2i(1920,1080),Vector2i(1280,720)]
    for size in sizes:
        root.size=size
        for zoom in [1.0,1.25]:
            root.content_scale_factor=zoom
            await rest_layout()
            var line:=index.get_global_rect()
            if not check(root.size==size and root.get_visible_rect().encloses(line),"Journal bounds"):return false
            for heading in index.find_children("*","Label",true,false):
                if not check(heading.is_visible_in_tree() and line.grow(1).encloses(heading.get_global_rect()) and
                    heading.size.x>=heading.get_combined_minimum_size().x-1,"Heading overlap or clipping"):return false
            var packed:float=0
            var ends:=[]
            var previous:Rect2
            var gap:=index.get_theme_constant("h_separation")
            var groups_count:=index.find_children("journal-section-*","VBoxContainer",false,false).size()
            var gaps:=gap*groups_count+2*(tabs.size()-groups_count-1) if groups_count>0 else gap*(tabs.size()-1)
            for tab:Button in tabs:
                var box:=tab.get_global_rect()
                if not check(tab.is_visible_in_tree() and line.grow(1).encloses(box) and
                    box.size.x>=tab.get_combined_minimum_size().x-1 and tab.get_theme_font_size("font_size")==20 and
                    gap>=2 and not box.intersects(previous) and box.end.y<=scroll.get_global_rect().position.y+1,
                    "Clipped or resized "+tab.text+" "+str(box)+" "+str(line)+" min="+str(tab.get_combined_minimum_size())+" font="+str(tab.get_theme_font_size("font_size"))):return false
                previous=box
                packed+=box.size.x
                if ends.is_empty() or ends[-1]!=box.position.y:ends.append(box.position.y)
            if ends.size()>1:failures+=1
            samples+=tabs.size()
            print("JOURNAL ",root.size," ",zoom," chapters=",tabs.size()," packed=",packed+gaps,
                " width=",line.size.x," rows=",ends.size()," below=",scroll.size.y)
            if zoom==1.25 and size==sizes[0] and samples==tabs.size()*2:
                if not await capture("01-index.png"):return false
    if flags.has("--tour"):
        var visited:=0
        for tab:Button in tabs:
            if tab.name=="journal-back":continue
            if not await click(str(tab.name),true):return false
            await rest_layout()
            if not check(tab.button_pressed and platform_control("journal-back")!=null and
                scroll.scroll_vertical==0,"Page did not open "+str(tab.name)):return false
            if not await capture("paper-"+str(tab.name)+".png"):return false
            visited+=1
        if not check(visited+1==expected,"Incomplete tour"):return false
        print("P91 JOURNAL TOUR pages=",visited)
    var profile:=find_button("read-personal-profile",true)
    profile.grab_focus()
    await step(KEY_ENTER)
    await rest_layout()
    if not check(profile.button_pressed and profile.has_focus(),"Keyboard to profile"):return false
    if not await capture("02-profile.png"):return false
    await step(KEY_ESCAPE)
    await rest_layout()
    if not check(not profile.button_pressed and not platform_control("journal-back"),"Escape to journal"):return false
    if not await click("read-day",true) or not await click("journal-back",true):return false
    if not check(before==await read_pointer_save(),"Navigation changed career"):return false
    print("GODOT INDEX ",choose("EN","RU")," samples=",samples," wraps=",failures)
    return check(observe or failures==0,"Chapter wraps")
