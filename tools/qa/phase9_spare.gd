extends "phase8_platform_route.gd"

func editor_desk()->bool:
    if not platform_control("career-duty-kind") and not await click("read-duties",true):return false
    var picker:=platform_control("career-duty-kind") as OptionButton
    if not check(picker!=null,"Missing duty register"):return false
    if picker.selected!=1:
        picker.grab_focus()
        for i in 4:await process_frame
        await step(KEY_SPACE)
        for i in 20:
            if picker.get_popup().visible and picker.get_popup().has_focus():break
            await process_frame
        if not check(picker.get_popup().visible,"Closed duty menu"):return false
        for i in picker.item_count+2:
            var at:=picker.get_popup().get_focused_item()
            if at==1:break
            await step(KEY_DOWN if at<1 else KEY_UP)
        await step(KEY_ENTER)
        for i in 6:await process_frame
    return check(picker.selected==1,"Missing editorial desk")

func contribution(before:Dictionary)->bool:
    if not await editor_desk():return false
    var follow:="--follow" in OS.get_cmdline_user_args()
    var issue:="Platform 9" if follow else "Platform 7"
    var offer:=platform_control("career-copy-preview") as Label
    var give:=platform_control("career-copy-give") as Button
    if not check(offer and give and not give.disabled and issue in offer.text and
        (choose("Back from","После матча") if follow else choose("collection","коллекции")) in offer.text and "20" in offer.text,"Missing named print or available stock"):return false
    var title:=platform_control("career-duty-title") as LineEdit
    if title:
        title.text="Unfinished"
        title.text_changed.emit(title.text)
        if not check(give.disabled,"Meeting could discard a draft"):return false
        title.clear()
        title.text_changed.emit("")
        if not check(not give.disabled,"Empty desk remained locked"):return false
    if not await capture_folio("01-offer.png",give):return false
    if not await click("career-copy-give",true):return false
    var receipt:=platform_control("career-copy-receipt") as Label
    if not check(receipt and issue in receipt.text and "Pavel" in receipt.text and
        not platform_control("career-copy-give"),"Missing receipt or duplicate offer"):return false
    if not await capture_folio("02-filed.png",receipt):return false
    var after:=await read_pointer_save()
    var visits:Array=after.PersonalCareer.Commitments.filter(func(v):return v.get("Copy")!=null)
    if not check(after.FormatVersion==306 and visits.size()==1+int(follow) and visits.back().Hours==2 and
        visits.back().Copy.Duty==before.PersonalCareer.Duties.back().Record and after.Transactions==before.Transactions and
        after.FanzineIssues==before.FanzineIssues and after.PassportStamps==before.PassportStamps and
        after.MatchdayPlans==before.MatchdayPlans and after.History.size()==before.History.size()+1 and
        after.History.back().RestrictedTo.is_empty(),"Bad visit, duplicate payment or changed attendance"):return false
    if follow:
        var anchor:String=visits.back().Copy.Visit.Value
        if not check(before.PassportStamps.any(func(s):return s.HistoryId==anchor and s.Date=="2026-09-04" and s.CharacterId==before.PersonalCareer.CharacterId.Value),"Return without a September attendance"):return false
    if not await reload_career() or not await editor_desk():return false
    if not check(platform_control("career-copy-receipt") and not platform_control("career-copy-give"),
        "Reload forgot the copy"):return false
    if not await click("read-career-path",true) or not await click("career-path-Groups",true):return false
    var list:=platform_control("career-path-events") as ItemList
    if not check(list and current_record()==visits.back().RecordId.Value and
        choose("Personal copy","Личный экземпляр") in list.get_item_text(0),"Wrong story after visiting the reader"):return false
    if not await capture_folio("03-diary.png",platform_control("career-path-detail")):return false
    if not await click("copy-source-issue",true):return false
    if not check(current_record()==visits.back().Copy.Duty.Value,"Wrong edition after another meeting"):return false
    if not await capture_folio("04-issue.png",platform_control("career-path-detail")):return false
    if follow:
        var entries:=platform_control("career-path-events") as ItemList
        entries.grab_focus()
        await step(KEY_HOME)
        for i in 6:await process_frame
        if not check(current_record()==visits.back().RecordId.Value,"Couldn't return to conversation"):return false
        if not await click("copy-source-stamp",true):return false
        var trip:Dictionary=before.PersonalCareer.Trips.filter(func(t):return t.Result!=null).back()
        if not check(current_record()==trip.OutcomeId.Value,"Wrong visit after another meeting"):return false
        if not await capture_folio("05-visit.png",platform_control("career-path-detail")):return false
    return check(after==await read_pointer_save(),"Desk and diary changed the save")
