extends "phase8_anniversary_editions.gd"

func timeline_pick(key:String,term:String)->bool:
    var menu:=node("timeline-"+key) as OptionButton
    if not check(menu!=null and menu.is_visible_in_tree() and not menu.disabled,"Timeline input "+key):return false
    for i in menu.item_count:
        if menu.get_item_text(i)==term:
            menu.select(i)
            menu.item_selected.emit(i)
            for frame in 3:await process_frame
            return true
    return check(false,"No option "+term+" on "+key)

func time_range(value:String)->void:
    var search:=node("archive-search") as LineEdit
    search.text=value
    search.text_changed.emit(value)
    for frame in 4:await process_frame

func capacity(before:Dictionary)->bool:
    if not await click("nav-records",true) or not await click("cashbook-archive-index",true):return false
    var drawer:=node("archive-timeline") as FoldableContainer
    if not check(drawer!=null,"Missing timeline"):return false
    drawer.grab_focus()
    await process_frame
    await programme_key(KEY_SPACE)
    if not check(not drawer.folded,"Timeline did not open by keyboard"):return false
    for frame in 5:await process_frame
    var paper:=node("archive-open-document") as Control
    var records:=node("archive-records") as ItemList
    var context:=node("archive-context") as Label
    var source:Dictionary=before.History.filter(func(r):return r.Type=="AnniversaryEditionShown")[0]
    var expected:String=source.Id.replace("-","")
    var holder:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0]
    if not await timeline_pick("kind",choose("Anniversary presentation","Юбилейный показ")):return false
    for pair in [[choose("Person","Человек"),"Vera Antonova"],[choose("Group","Группа"),holder.Name],
        [choose("Club","Клуб"),"Red Stars"],[choose("City","Город"),choose("Kalinovka","Калиновка")]]:
        if not await timeline_pick("domain",pair[0]) or not await timeline_pick("subject",pair[1]):return false
        if not check(records.item_count==1 and paper.get_meta("history_id","")==expected and
            context.visible and context.text.contains(pair[1]),"Lost or duplicated the presentation under "+pair[1]):return false
    await time_range("2026-07-01..2027-06-30")
    if not check(records.item_count==1 and not records.is_item_selectable(0) and not paper.visible,"Date outside range was retained"):return false
    await time_range("2027-07-01..2027-07-01")
    if not check(records.item_count==1 and paper.get_meta("history_id","")==expected,"Date endpoints"):return false
    if not await capture_folio("01-dated.png",node("archive-desk")):return false
    if not await click("archive-clear-filters",true):return false
    if not await timeline_pick("domain",choose("Person","Человек")) or not await timeline_pick("subject","Vera Antonova"):return false
    var newest:String=paper.get_meta("history_id","")
    if not await click("timeline-order",true):return false
    var earliest:String=paper.get_meta("history_id","")
    if not check(records.item_count>=3 and newest!=earliest and records.get_item_text(0).contains(choose("Branch founded","Основание отделения")),"Missing early records"):return false
    if not await capture_folio("02-person.png",node("archive-desk")):return false
    if not await click("nav-group",true) or not await click("nav-records",true):return false
    for frame in 12:await process_frame
    if not check(paper.get_meta("history_id","")==earliest and context.text.contains("Vera Antonova"),"Forgot reading place"):return false
    if not await click("archive-clear-filters",true):return false
    if not check(node("timeline-kind").selected==0 and node("timeline-domain").selected==0,"Stale filters"):return false
    print("GODOT ARCHIVE TIMELINE PASS four scopes, date range, order, bookmark")
    return true
