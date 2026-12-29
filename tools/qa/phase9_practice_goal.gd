extends "phase9_guided.gd"

# A completed lesson remains complete. Following the optional lead still uses
# the practice save, including after a second interruption.
func exercise_career()->bool:
    if not await super.exercise_career():return false
    if not check(choose("Plan my next goal","следующую цель") in hint().text,"Missing optional next step"):return false
    if not await click("passport-next-goal",true):return false
    for i in 12:await process_frame
    var picker:=node("career-direction-picker") as OptionButton
    if not check(picker and picker.has_focus() and picker.get_selected_id()==0,"No unfixed plan to choose"):return false
    await step(KEY_SPACE)
    for i in picker.item_count:
        if picker.get_popup().get_focused_item()==10:break
        await step(KEY_DOWN)
    await step(KEY_ENTER)
    for i in 6:await process_frame
    if not check(picker.get_selected_id()==10 and find_button("interest-ticket",true)==null,
        "An unsaved choice started collecting"):return false
    if not await click("career-direction-save",true):return false
    for i in 18:await process_frame
    print("PRACTICE NOTE ",hint().text," ",hint().get_meta("complete")," ",node("interest-ticket")," ",node("career-direction-picker").get_selected_id())
    if not await capture("07-review.png"):return false
    var offer:=find_button("interest-ticket",true)
    if not check(offer and offer.get_meta("group_visit") and hint().get_meta("complete"),
        "Missing group visit or lost completion"):return false
    if not await capture_folio("07-goal.png",node("career-direction-picker")):return false
    if not await click("study-return",true) or not await menu():return false
    if not await click("study-open",true) or not await click("study-resume-career",true) or not await at(7,true):return false
    if not await click("read-career-path",true):return false
    picker=node("career-direction-picker") as OptionButton
    if not check(picker and picker.get_selected_id()==10 and find_button("interest-ticket",true)!=null and
        not FileAccess.file_exists(save_path),"Practice goal lost or campaign charged"):return false
    print("P9 PRACTICE GOAL PASS ",root.size," ",choose("EN","RU"))
    return true
