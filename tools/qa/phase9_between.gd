extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):root.content_scale_factor=1.25
    var original:=root.size
    var count:=0
    var full:String=choose("No unplayed match","В календаре нет несыгранных матчей")
    for dims in [Vector2i(1280,720),Vector2i(1366,768),Vector2i(1920,1080),Vector2i(2560,1440),original]:
        root.size=dims
        for i in 12:await process_frame
        count+=1
        var strip:=platform_control("campaign-fixture-strip")
        var week:=find_button("clock-open-week",true)
        var agenda:=find_button("clock-open-agenda",true)
        if not check(root.size==dims and strip and week and agenda and not platform_control("clock-open-match")
            and full in week.accessibility_name and "Red Stars" in week.accessibility_name and "47" in agenda.accessibility_name,
            "Missing between-season agenda or week"):return false
        for label in strip.find_children("*","Label",true,false):
            if not label.is_visible_in_tree():continue
            var caption:String=label.text.to_upper() if label.uppercase else label.text
            var width:float=label.get_theme_font("font").get_string_size(caption,HORIZONTAL_ALIGNMENT_LEFT,-1,label.get_theme_font_size("font_size")).x
            if not check(width<=label.size.x+1 and strip.get_global_rect().grow(2).encloses(label.get_global_rect()),
                "Clipped "+caption+" "+str(width)+" / "+str(label.size.x)):return false
        var title:=week.get_parent() as Label
        print("EMPTY CLOCK ",dims," ",title.text," ",title.size.x)
        if count in [1,4] and not await capture("0"+str(count)+"-clock.png"):return false
    if not await click("clock-group-summary",true):return false
    var detail:=platform_control("clock-group-detail") as Label
    if not check(detail and "47" in detail.text and full in detail.text and "Red Stars" in detail.text and
        root.get_visible_rect().encloses(detail.get_global_rect()),"Summary lost the club or waiting decisions"):return false
    if not await capture("05-summary.png"):return false
    await step(KEY_ESCAPE)
    if not check(not detail.visible,"Escape failed"):return false
    if not await click("clock-open-week",true):return false
    var week:=platform_control("dated-calendar") as FoldableContainer
    if not check(week and not week.folded,"No calendar without a fixture"):return false
    if not await capture("06-week.png"):return false
    var link:=find_button("clock-open-agenda",true)
    link.grab_focus()
    await step(KEY_SPACE)
    for i in 8:await process_frame
    var list:=platform_control("assembly-agenda-list") as ItemList
    if not await capture("07-agenda.png"):return false
    if not check(list and list.has_focus() and list.item_count==47 and
        platform_control("campaign-scroll").get_global_rect().encloses(list.get_global_rect()),"Agenda lost keyboard focus"):return false
    if not await click("campaign-save-command",true):return false
    var after:=read_slot()
    if not check(after.History==before.History and after.Transactions==before.Transactions and after.CurrentDate==before.CurrentDate
        and after.TriggeredEvents==before.TriggeredEvents,"Navigation advanced, paid or decided"):return false
    if not await reload_career() or not await click("campaign-save-command",true):return false
    if not check(read_slot()==after and find_button("clock-open-agenda",true),"Empty calendar lost after reload"):return false
    print("GODOT BETWEEN PASS ",choose("EN","RU")," sizes=",count," scale=",root.content_scale_factor)
    return true
