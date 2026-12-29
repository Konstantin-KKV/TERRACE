extends "phase9_week.gd"

func settle()->void:
    for frame in 6:await process_frame

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var record:=flags.has("--observe")
    if not await open_book():return false
    var pager:=platform_control("career-day-spread") as HBoxContainer
    var scroll:=platform_control("campaign-scroll") as ScrollContainer
    if not check(pager and scroll and pager.get_child_count()==2,"Missing work or fixture page"):return false
    var leaves:Array[Control]=[]
    for panel in pager.get_children():
        leaves.append(panel.get_child(-1) as VBoxContainer)
    var checks:=0
    var gaps:=0
    var focus_errors:=0
    var tests:=0
    var original:=root.size
    var sizes:=[original]
    if flags.has("--resize"):sizes=[Vector2i(1280,720),Vector2i(1366,768),Vector2i(1920,1080),Vector2i(1280,720)]
    for size in sizes:
        root.size=size
        for zoom in [1.0,1.25]:
            root.content_scale_factor=zoom
            scroll.scroll_vertical=0
            await settle()
            var viewport:=scroll.get_global_rect()
            if not check(root.size==size,"Cannot resize"):return false
            var bar:=scroll.get_v_scroll_bar()
            var limit:=ceili(bar.max_value-bar.page)
            var heights:=[leaves[0].get_combined_minimum_size().y,leaves[1].get_combined_minimum_size().y]
            for part in [0,.25,.5,.75,1]:
                scroll.scroll_vertical=roundi(limit*part)
                await settle()
                for leaf in leaves:
                    checks+=1
                    var occupied:=leaf.get_global_rect()
                    occupied.size.y=leaf.get_combined_minimum_size().y
                    var shown:=viewport.intersection(occupied)
                    if shown.size.y+40<minf(viewport.size.y,occupied.size.y):
                        gaps+=1
                        if gaps<=2:print("DAY GAP ",root.size," ",zoom," ",part," ",leaf.name," ",shown.size.y,"/",occupied.size.y)
            print("DAY SPREAD ",root.size," ",zoom," range=",limit," pages=",heights," gaps=",gaps)
            if size==Vector2i(1280,720) and zoom==1.25 and checks==20:
                if not await capture("01-foot.png"):return false
            for index in [1,0]:
                var usable:Array=leaves[index].find_children("*","Button",true,false).filter(
                    func(item):return item.is_visible_in_tree() and not item.disabled and item.focus_mode==Control.FOCUS_ALL)
                if usable.is_empty():continue
                for target in [usable[0],usable[-1]]:
                    if root.gui_get_focus_owner()==target:target.release_focus()
                    scroll.scroll_vertical=limit if target==usable[0] else 0
                    await settle()
                    var button:=target as Button
                    button.grab_focus()
                    await settle()
                    tests+=1
                    var box:=button.get_global_rect()
                    if root.gui_get_focus_owner()!=button or not viewport.grow(2).encloses(box):
                        focus_errors+=1
                        if focus_errors<=4:print("DAY FOCUS ",size," ",zoom," ",button.name," ",box," vs ",viewport)
    if not check(checks>0 and (record or (gaps==0 and focus_errors==0)),"Invisible paper or lost focus"):return false
    if not check(before==await read_pointer_save(),"Page changed the career"):return false
    print("GODOT SPREAD PASS ",choose("EN","RU")," measured=",checks," gaps=",gaps," focus=",tests," focus_errors=",focus_errors," observer=",record)
    return true
