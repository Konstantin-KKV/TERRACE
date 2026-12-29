extends "phase9_week.gd"

const MATCH_ID := "8d000000-0002-0001-07f0-000000000008"

func contribution(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for frame in 10:await process_frame
        if not check(is_equal_approx(root.content_scale_factor,1.25),"Scale was not applied"):return false
    print("REVIEW SCALE ",root.content_scale_factor," · ",root.size)
    if not await open_book() or not await click("week-date-4",true):return false
    for frame in 8:await process_frame
    var item:=find_button("week-admission-"+MATCH_ID,true)
    if not check(item and choose("Fan ID required","На входе нужен Fan ID") in item.text and
        choose("Review only","Только просмотр") in item.accessibility_description,"Wrong weekly entry"):return false
    if not await capture_folio("01-week.png",item) or not await click("week-admission-"+MATCH_ID,true):return false
    for frame in 24:await process_frame
    var heading:=platform_control("fan-id-match") as Label
    var pay:=platform_control("fan-id")
    var area:=platform_control("campaign-scroll").get_global_rect().grow(2)
    if not check(heading and heading.has_focus() and "03.10.2032" in heading.text and pay and
        area.encloses(heading.get_global_rect()) and area.encloses(pay.get_global_rect()),"Off page or risky focus"):return false
    if not await capture("02-review.png") or not await click("campaign-save-command",true):return false
    if not check(before==read_slot(),"Weekly link paid, advanced or changed decisions"):return false
    print("GODOT WEEK ENTRY PASS ",choose("EN","RU")," focus=",heading.name," scale=",root.content_scale_factor)
    return true
