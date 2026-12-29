extends "phase8_platform_route.gd"

func turn_story(code:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=code
        root.push_input(event)
        await process_frame
    for i in 3:await process_frame

func current_story()->String:
    return str(platform_control("career-path-detail").get_meta("history_id",""))

func contribution(before:Dictionary)->bool:
    if not await click("read-career-path",true):return false
    var rows:=platform_control("career-path-events") as ItemList
    var old:="--baseline" in OS.get_cmdline_user_args()
    var ids:=PackedStringArray()
    for page in 200:
        if not check(rows!=null and rows.item_count>0 and (old or rows.item_count<=80),"Missing diary page"):return false
        if not check(current_story()==str(rows.get_item_metadata(0)),"Details on wrong entry"):return false
        for row in rows.item_count:
            ids.append(str(rows.get_item_metadata(row)))
        if old:break
        var forward:=platform_control("career-path-next") as Button
        if not check(forward!=null,"Missing next page"):return false
        if forward.disabled:break
        if not await click("career-path-next",true):return false
    var digest:="\n".join(ids).sha256_text()
    print("P9 DIARY ",ids.size()," ",digest)
    if not check(ids.size()>500,"Not a long campaign"):return false
    if old:return true
    if not check(digest==OS.get_environment("TERRACE_QA_DIARY_DIGEST"),"Entries missing, reordered or duplicated"):return false
    if not await capture("01-tail.png"):return false
    if not await click("career-path-previous",true):return false
    rows.grab_focus()
    await turn_story(KEY_END)
    if not check(current_story()==ids[-1],"End missed the oldest entry"):return false
    if not await click("read-day",true) or not await click("read-career-path",true):return false
    rows=platform_control("career-path-events") as ItemList
    if not check(current_story()==ids[-1],"Lost selection when reopening"):return false
    rows.grab_focus()
    await turn_story(KEY_HOME)
    if not check(current_story()==ids[0],"Home missed the newest entry"):return false
    if not await click("career-path-next",true):return false
    rows.grab_focus()
    await turn_story(KEY_UP)
    if not check(current_story()==ids[79],"Could not step back across seam"):return false
    await turn_story(KEY_DOWN)
    if not check(current_story()==ids[80],"Could not step forward across seam"):return false
    if not await click("career-path-Matches",true) or not await capture("02-matches.png"):return false
    if not await click("career-path-All",true) or not await click("biography-toggle",true):return false
    rows.grab_focus()
    await turn_story(KEY_HOME)
    var first:=(platform_control("biography-date") as Label).text
    await turn_story(KEY_END)
    var last:=(platform_control("biography-date") as Label).text
    if not check("2026" in first and "2076" in last,"Wrong chronological range "+first+" / "+last):return false
    if not await capture("03-biography.png"):return false
    if not await click("campaign-save-command",true):return false
    if not check(before==read_slot(),"Reading altered history"):return false
    print("P9 DIARY PASS ",root.size," ",choose("EN","RU"))
    return true
