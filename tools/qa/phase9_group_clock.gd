extends "phase8_supporter_start.gd"

func inspect_opening(_data:Dictionary)->bool:
    if not await click("campaign-career-mode",true):return false
    var before:=await read_pointer_save()
    var original:=root.size
    var faults:=PackedStringArray()
    var pass_no:=0
    for dims in [Vector2i(1280,720),Vector2i(1366,768),Vector2i(1920,1080),Vector2i(2560,1440),original]:
        root.size=dims
        for frame in 10:await process_frame
        var strip:=node("campaign-fixture-strip") as Control
        if not check(root.size==dims and strip and strip.is_visible_in_tree(),"Failed native resize"):return false
        var label_id:=str(root.size.x)
        pass_no+=1
        if not await capture("03-group-"+str(pass_no)+"-"+label_id+".png"):return false
        print("GROUP CLOCK ",dims," available=",strip.size.x)
        for label in strip.find_children("*","Label",true,false):
            if not label.is_visible_in_tree():continue
            var required:float=label.get_theme_font("font").get_string_size(label.text.to_upper() if label.uppercase else label.text,HORIZONTAL_ALIGNMENT_LEFT,-1,label.get_theme_font_size("font_size")).x
            var key:String=label.get_parent().name
            print("GROUP TEXT ",key," ",label.text," ",required,"/",label.size.x)
            if required>label.size.x+1 or not strip.get_global_rect().grow(2).encloses(label.get_global_rect()):
                faults.append(label_id+" "+key+" "+label.text)
        if not check(find_button("clock-open-week",true)!=null and find_button("clock-open-match",true)!=null,
            "No route to the fixture or calendar"):return false
    if not check(faults.is_empty(),"Clock labels clipped "+" | ".join(faults)):return false
    if not check(before==await read_pointer_save(),"Resize changed the campaign"):return false
    if not await click("clock-group-summary",true):return false
    var detail:=node("clock-group-detail") as Label
    var stub:=find_button("clock-group-summary",true)
    if not check(detail and detail.is_visible_in_tree() and stub.button_pressed and detail.text==stub.accessibility_description
        and choose("Book by","Бронь до") in detail.text and choose("Pending","Решения") in detail.text
        and "White Borough" in detail.text and "Red Stars" in detail.text
        and root.get_visible_rect().encloses(detail.get_global_rect()),"Missing date, deadline, fixture or agenda"):return false
    if not await capture("04-summary.png"):return false
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_ESCAPE
        event.pressed=down
        root.push_input(event)
        await process_frame
    if not check(not detail.visible and stub.has_focus() and not stub.button_pressed,"Lost the summary trigger"):return false
    if not await click("clock-open-week",true):return false
    var week:=node("dated-calendar") as FoldableContainer
    if not check(week and week.is_visible_in_tree() and not week.folded,"Lost calendar route"):return false
    if not await click("clock-open-match",true):return false
    if not check(find_button("nav-matchday",true).button_pressed and before==await read_pointer_save(),
        "Lost match link or browsing changed the campaign"):return false
    if not await click("matchday-book-on-ticket-home-banner",true):return false
    if not await click("clock-group-summary",true):return false
    if not check(detail.visible and choose("On record","Оформлено") in detail.text and
        not choose("Book by","Бронь до") in detail.text,"Stale deadline after a paid order"):return false
    if not await capture("05-receipt.png"):return false
    var paid:=await read_pointer_save()
    if not check(paid.MatchdayPlans.size()==1 and paid.MatchdayPlans[0].Cost==80 and
        paid.PersonalCareer.Trips.is_empty(),"Clock mixed personal and group decisions"):return false
    if not await click("campaign-career-mode",true):return false
    if not check(not detail.visible and find_button("clock-group-summary",true)==null and
        find_button("clock-personal-summary",true)!=null,"Group details leaked to personal mode"):return false
    print("GROUP CLOCK PASS ",root.size)
    return true
