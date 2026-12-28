extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var year:=int(str(before.CurrentDate).left(4))
    var cohorts:=year-2027
    if not await click("nav-world",true):return false
    var selector:=node("world-atlas-layer") as OptionButton
    if not check(selector!=null and selector.is_visible_in_tree(),"Could not open the saved atlas"):return false
    selector.select(2)
    selector.item_selected.emit(2)
    for frame in 5:await process_frame
    if not await click("world-atlas-city-Moscow",true):return false
    for frame in 4:await process_frame
    var place:=node("atlas-residence-town") as OptionButton
    var period:=node("atlas-residence-year") as OptionButton
    var new_adults:=node("atlas-new-adults") as Label
    if not check(new_adults!=null and new_adults.is_visible_in_tree() and period!=null and place!=null
        and place.item_count==2 and period.item_count==2,"Years or towns missing"):return false
    if not check(new_adults.get_meta("total_count")==cohorts and
        new_adults.get_meta("period_count")==mini(cohorts,4) and node("atlas-moves").get_meta("arrived")==1
        and node("atlas-moves").get_meta("left")==1,"Migrations or new adult count changed"):return false
    if not await capture_folio("01-cohorts.png",node("world-atlas-city-title")):return false
    period.select(1)
    period.item_selected.emit(1)
    for frame in 4:await process_frame
    if not check(period.get_selected_id()==2026 and new_adults.get_meta("period_count")==0 and
        new_adults.get_meta("total_count")==cohorts,"A future intake leaked into the disruption year"):return false
    if not await capture_folio("02-disruption.png",node("atlas-residence")):return false
    place.select(1)
    place.item_selected.emit(1)
    for frame in 4:await process_frame
    if not check(not new_adults.visible and node("atlas-moves").get_meta("left")==1,
        "An intake was invented in the worker's home town"):return false
    if not await capture_folio("03-worker.png",node("atlas-residence")):return false
    print("COHORT ATLAS ",year," public=",cohorts," move=1 return=1")
    if not await click(choose("Save","Сохранить")):return false
    return check(before==read_slot(),"Reading the atlas changed the campaign")
