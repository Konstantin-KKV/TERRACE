extends "phase8_timeline.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-records",true) or not await click("cashbook-archive-index",true):return false
    var drawer:=node("archive-timeline") as FoldableContainer
    drawer.grab_focus()
    await process_frame
    await programme_key(KEY_SPACE)
    if not check(not drawer.folded,"Timeline did not open by keyboard"):return false
    for frame in 5:await process_frame
    var paper:=node("archive-open-document") as Control
    var records:=node("archive-records") as ItemList
    var context:=node("archive-context") as Label
    var terms:Dictionary=before.CoastAgreements.back()
    var home:=choose("Russia","Россия")
    var away:=choose("Norhaven","Норхейвен")
    if not await timeline_pick("domain",choose("Country","Страна")):return false
    if not await timeline_pick("kind",choose("World chronicle","Хроника мира")):return false
    await time_range("2026-10-01..2026-10-01")
    for item in [[home,terms.OriginMandate.Value],[away,terms.PartnerMandate.Value]]:
        if not await timeline_pick("subject",item[0]):return false
        if not check(records.item_count==1 and paper.get_meta("history_id","")==item[1].replace("-","")
            and item[0] in context.text,"Domestic report assigned to the wrong side"):return false
    if not await capture_folio("01-mandate.png",node("archive-desk")):return false
    if not await timeline_pick("kind",choose("Two Coasts agreement","Соглашение «Два берега»")):return false
    for country in [home,away]:
        if not await timeline_pick("subject",country):return false
        if not check(records.item_count==1 and paper.get_meta("history_id","")==terms.Record.Value.replace("-","")
            and home in context.text and away in context.text,"Bilateral paper omitted or duplicated"):return false
    if not await capture_folio("02-coasts.png",node("archive-desk")):return false
    await time_range("2026-10-08..2026-11-18")
    if not check(not paper.visible and not records.is_item_selectable(0),"Issue date ignored"):return false
    if not await timeline_pick("kind",choose("Back to Northport","Возвращение в Нортпорт")):return false
    if not check(not paper.visible,"Future date leaked"):return false
    await time_range("2026-10-08..2026-11-19")
    for country in [away,home]:
        if not await timeline_pick("subject",country):return false
        if not check(records.item_count==1 and country in context.text and
            paper.get_meta("history_id","")==before.PrintStay.Decision.Value.replace("-",""),"Lost return date"):return false
    if not await capture_folio("03-return.png",node("archive-desk")):return false
    if not await click("archive-clear-filters",true) or not check(before==await read_pointer_save(),"Filters changed state"):return false
    print("GODOT ARCHIVE COUNTRY PASS ",choose("EN","RU")," separate mandates, bilateral agreement, physical return")
    return true
