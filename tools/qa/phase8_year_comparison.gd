extends "phase8_season_album.gd"

func older_review()->bool:
    if not await click("read-annual",true):return false
    var picker:=node("honours-year") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i)=="2026":
            picker.select(i)
            picker.item_selected.emit(i)
            for frame in 5:await process_frame
            var compare:=node("honours-reference") as OptionButton
            return check(compare!=null and compare.get_item_text(compare.selected)=="2027" and node("annual-days")!=null,
                "Missing partial-year comparison")
    return check(false,"Lost opening year")

func contribution(_before:Dictionary)->bool:
    for side in ["annual-spent","annual-paid"]:
        if not await older_review():return false
        if not check(node("annual-opening")!=null and node("annual-closing")!=null and node("annual-contacts")!=null,
            "Missing annual facts"):return false
        var token:String=node(side).get_meta("transaction")
        if side=="annual-spent" and not await capture_folio("01-compare.png",node("honours-story")):return false
        if not await click(side,true):return false
        for frame in 8:await process_frame
        var focus:=node("career-cash-highlight")
        if not check(focus!=null and focus.is_visible_in_tree() and focus.get_meta("transaction_id","")==token,
            "Cashbook missed payment "+token):return false
        if side=="annual-spent" and not await capture_folio("02-expense.png",focus):return false
    var links:=[]
    for medium in ["Work","People","Match","Press"]:
        if not await older_review():return false
        var key:String="honours-story" if node("honours-story").get_meta("lane","")==medium else "annual-story-"+medium
        var link:=node(key) as Button
        if not check(link!=null and link.get_meta("lane","")==medium and link.size.x>300,
            "Missing annual link "+medium):return false
        var source:String=link.get_meta("source")
        if not await click(key,true):return false
        var detail:=node("career-path-detail")
        if not check(detail!=null and detail.get_meta("history_id","")==source and not links.has(source),
            "Wrong diary entry for "+medium):return false
        links.append(source)
        if medium in ["People","Work"] and not await capture_folio("03-"+medium+".png",detail):return false
    if not await click("campaign-career-mode",true) or not await show_year("2026"):return false
    if not check(node("annual-paid")==null and node("annual-opening")==null and node("annual-causes")==null and node("honours-story")==null,
        "Private details leaked to group"):return false
    print("GODOT YEAR COMPARISON PASS ",links)
    return true
