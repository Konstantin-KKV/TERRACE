extends "phase8_study_career_route.gd"

func locate(at_step:int,button:String,tag:String)->bool:
    if not await at(at_step):return false
    for i in 12:await process_frame
    if not await click("study-locate",true):return false
    for i in 12:await process_frame
    var focus:=root.gui_get_focus_owner()
    if not check(focus!=null and focus.name==button and focus.is_visible_in_tree() and
        root.get_visible_rect().encloses(focus.get_global_rect()),
        "Guide missed "+button+" got "+str(focus)):return false
    if not check(hint().get_meta("step")==at_step and not hint().get_meta("complete"),
        "Guide performed the action "+button):return false
    if tag!="" and not await capture(tag+".png"):return false
    return true

func exercise_career()->bool:
    if not await click("study-guidance",true):return false
    for i in 16:await process_frame
    if not check(find_button("study-locate",true)==null,"Hidden guide still active"):return false
    if not await click("study-guidance",true):return false
    if not await click("read-travel-book",true) or not await at(0):return false
    for item in [[0,"read-day","01-start"],[1,"read-personal-money",""],[2,"read-day",""],
        [3,"act-Study","02-class"],[4,"trip-HomeTicket","03-ticket"]]:
        if not await locate(item[0],item[1],item[2]):return false
        if not await click(item[1],true):return false
    if not await at(5) or not check(text_visible("66"),"Study or ticket double charged"):return false
    if not await resume(5):return false
    for item in [[5,"campaign-advance-fixture","04-resume"],[6,"read-career-path",""],
        [6,"career-path-Matches",""],[7,"career-source-travel-book","05-stamp-link"]]:
        if not await locate(item[0],item[1],item[2]):return false
        if not await click(item[1],true):return false
    if not await at(7,true) or not check(find_button("study-locate",true)==null,"Finished guide still active"):return false
    print("P9 GUIDED PASS ",root.size," ",choose("EN","RU"))
    return await capture("06-stamp.png")
