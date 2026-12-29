extends "phase9_story.gd"

func hearing(before:Dictionary)->Dictionary:
    var letter:Dictionary=before.History.filter(func(r):return r.Type=="PersonalStandBallot").back()
    var record:Dictionary=before.History.filter(func(r):return r.Type=="StandCompactMinute" and letter.Id in r.RelatedEntityIds).back()
    var vote:Dictionary=before.StandMinutes.filter(func(m):return m.has("Reply") and m.Reply and m.Reply.Value==letter.Id).back()
    var expected:=choose("Tied","Поровну")
    if vote.Motion==1:expected=choose("Recorded without","Позиции записаны")
    elif vote.Result==3:expected=choose("Another meeting","ещё одна встреча")
    return {"record":record.Id,"reply":letter.Id,"meaning":expected}

func contribution(before:Dictionary)->bool:
    var refs:=hearing(before)
    if not await click("read-annual",true):return false
    for i in 12:await process_frame
    var link:=find_button("honours-story",true)
    if link and link.get_meta("source","")!=refs.reply:
        link=find_button("annual-story-Group",true)
    if not check(link and link.get_meta("source","")==refs.reply and not node("honours-changes"),
        "No personal yearbook link or wrong perspective"):return false
    if not await capture_folio("01-year.png",link) or not await click(str(link.name),true):return false
    for i in 10:await process_frame
    var verdict:=node("stand-personal-verdict") as Label
    if not check(verdict and verdict.get_meta("source","")==refs.record and refs.meaning in verdict.text
        and current_story()==refs.reply,"No subsequent council outcome in diary"):return false
    if not await capture_folio("02-position.png",verdict):return false
    if not check(before==await read_pointer_save(),"Reading the verdict changed the campaign"):return false
    if not await reload_career() or not check(before==await read_pointer_save(),"Records changed at restart"):return false
    print("GODOT MY YEAR PASS ",root.size," ",refs.meaning," ",refs.record)
    return true

func capacity(before:Dictionary)->bool:
    var refs:=hearing(before)
    if not await click("nav-records",true) or not await click("read-honours",true):return false
    for i in 10:await process_frame
    var picker:=node("honours-changes") as OptionButton
    var link:=find_button("honours-change",true)
    if not check(picker and link and not node("stand-personal-verdict"),"Missing group changes"):return false
    var target:String=refs.record.replace("-","")
    if link.get_meta("source","")!=target:
        picker.grab_focus()
        await step(KEY_SPACE)
        await step(KEY_HOME)
        for i in picker.item_count:
            if picker.get_item_metadata(i)=="Control" and "/" in picker.get_item_text(i) and "·" in picker.get_item_text(i):break
            await step(KEY_DOWN)
        await step(KEY_ENTER)
    var text:=node("annual-hearing") as Label
    if not check(text and text.is_visible_in_tree() and refs.meaning in text.text
        and link.get_meta("source","")==target,"Source mismatch in annual group review"):return false
    var summary:=text.text
    if not await capture_folio("01-verdict.png",picker) or not await click("honours-change",true):return false
    for i in 8:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail and summary in detail.text and node("archive-open-document").get_meta("history_id","")==target,
        "Wrong council minute in archive"):return false
    if not await capture_folio("02-authority.png",node("archive-desk")):return false
    if not check(before==await read_pointer_save(),"The group was charged again"):return false
    if not await reload_career() or not check(before==await read_pointer_save(),"Source lost on reload"):return false
    print("GODOT COUNCIL YEAR PASS ",root.size," ",refs.meaning," ",refs.record)
    return true
