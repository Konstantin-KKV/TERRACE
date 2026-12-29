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
    var tabs:=index.find_children("*","Button",false,false)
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
            var packed:float=0
            var ends:=[]
            var previous:Rect2
            var gap:=index.get_theme_constant("h_separation")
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
            print("JOURNAL ",root.size," ",zoom," chapters=",tabs.size()," packed=",packed+index.get_theme_constant("h_separation")*(tabs.size()-1),
                " width=",line.size.x," rows=",ends.size()," below=",scroll.size.y)
            if zoom==1.25 and size==sizes[0] and samples==tabs.size()*2:
                if not await capture("01-index.png"):return false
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
