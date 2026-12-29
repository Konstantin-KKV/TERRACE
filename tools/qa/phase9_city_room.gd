extends "phase9_week.gd"

func room_save()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func measure(tag:String,choice:String)->bool:
    for frame in 7:await process_frame
    var venue:=platform_control("local-activity")
    var area:=platform_control("city-room")
    var view:=platform_control("campaign-scroll")
    var place:=platform_control("city-visit-place") as Label
    var board:=platform_control("city-place-open")
    var button:=platform_control(choice)
    if not check(venue and area and view and place and not place.text.is_empty() and button,"Missing venue, address or choice"):return false
    var visible:=view.get_global_rect()
    var bounds:=venue.get_global_rect()
    print("ROOM ",tag," panel ",area.size," scene ",bounds," crop ",venue.get_meta("workbench_detail",false),
        " viewport ",visible," action ",button.get_global_rect()," ",place.text)
    if not await capture(tag+".png"):return false
    if not check(bounds.encloses(place.get_global_rect()) and
        (not board or bounds.encloses(board.get_global_rect())),"Venue overlay outside room"):return false
    if not check(visible.encloses(button.get_global_rect()) and visible.encloses(place.get_global_rect()),
        "Address or decision fell outside the view"):return false
    if tag!="02-court":
        var line:=platform_control("city-search") as LineEdit
        var width:=line.get_theme_font("font").get_string_size(line.placeholder_text,HORIZONTAL_ALIGNMENT_LEFT,-1,line.get_theme_font_size("font_size")).x
        if not check(width+line.get_theme_stylebox("normal").get_minimum_size().x<=line.size.x+1,
            "Clipped search hint "+str(width)+" / "+str(line.size.x)):return false
        if not check(venue.get_meta("workbench_detail",false),"Missing print detail"):return false
    return true

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    if not await click("read-city-life",true):return false
    if not await measure("01-print","city-attend"):return false
    if flags.has("--resize"):
        var original:=root.size
        for size in [Vector2i(1280,720),Vector2i(1366,768),Vector2i(1920,1080),Vector2i(2560,1440),original]:
            root.size=size
            for i in 12:await process_frame
            if not check(root.size==size,"Window could not resize"):return false
            if not await measure("size-"+str(size.x),"city-attend"):return false
    var host:=(platform_control("city-host-name") as Label).text
    var list:=platform_control("city-calendar") as ItemList
    var group:=(platform_control("city-group") as OptionButton).text
    if not check(list.item_count==6 and not host.is_empty(),"Missing host or two-week programme"):return false
    list.grab_focus()
    await step(KEY_DOWN)
    if not await measure("02-court","city-attend"):return false
    if not check(not platform_control("local-activity").get_meta("workbench_detail",false) and
        find_button("city-attend",true).disabled,"Print detail or live attendance followed us to a later training"):return false
    if flags.has("--vacant"):
        var why:=platform_control("city-reason") as Label
        var offer:=platform_control("city-alternative-0")
        if not check(why and why.text==choose("No local host is available.","В этот день некому провести встречу.") and
            offer and offer.get_meta("day")=="2026-07-11" and offer.get_meta("host")=="Damir Todorov" and
            platform_control("campaign-scroll").get_global_rect().encloses(offer.get_global_rect()),
            "Missing reason for a vacant future date or the alternative coach"):return false
    var search:=platform_control("city-search") as LineEdit
    search.grab_focus()
    for _i in 4:
        var key:=InputEventKey.new()
        key.unicode="q".unicode_at(0)
        key.pressed=true
        root.push_input(key)
        key=key.duplicate()
        key.pressed=false
        root.push_input(key)
    for frame in 8:await process_frame
    if not check(search.text=="qqqq" and search.has_focus() and platform_control("city-no-results") and not platform_control("city-attend")
        and not platform_control("local-activity"),"Previous session still visible in empty search"):return false
    if not await capture("03-empty.png"):return false
    var skip:=flags.has("--outside")
    if not check(platform_control("city-outside") and platform_control("city-reset"),"Search has no usable exit"):return false
    if not await click("city-outside" if skip else "city-reset",true):return false
    if not check((platform_control("city-calendar") as ItemList).item_count==(2 if skip else 6),
        "Wrong dates after choosing an activity or clearing all filters"):return false
    if not await measure("04-return","city-attend"):return false
    if not check((platform_control("city-group") as OptionButton).text==group and
        (platform_control("city-host-name") as Label).text==host and platform_control("city-calendar").has_focus(),
        "Reset lost owner, host or keyboard focus"):return false
    if not await click("city-place-open",true):return false
    if not check(platform_control("city-place-condition")!=null,"Missing details from board"):return false
    if not await click("city-place-open",true) or not check(before==await room_save(),"Review spent money or time"):return false
    if not await click("city-attend",true) or not await measure("05-meeting","city-stay"):return false
    if not check((platform_control("city-speaker") as Label).text==host,"Different host at binding table"):return false
    if not await click("city-stay",true):return false
    var after:=await room_save()
    var action:Dictionary=after.PersonalCareer.Activities.back()
    if not check(action.Kind==3 and action.Hours==3 and after.PersonalCareer.Commitments.back().Hours==2 and
        before.Transactions.size()+1==after.Transactions.size() and
        after.PersonalCareer.CityVisits.back().Payment==after.Transactions.back().Id,"Wrong time or cost at the table"):return false
    if not await reload_career() or not check(after==await room_save(),"Visit changed on load"):return false
    print("GODOT ROOM FLOW PASS ",group," / ",host)
    return true
