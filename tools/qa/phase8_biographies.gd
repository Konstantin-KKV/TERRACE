extends "phase8_timeline.gd"

func capacity(before:Dictionary)->bool:
    var taught:=not OS.get_cmdline_user_args().has("--declined")
    if not await click("nav-records",true) or not await click("read-honours",true):return false
    if not check(node("archive-people")==null,"Members appeared on public page"):return false
    if not await click("honours-Members",true):return false
    var people:=node("archive-people") as OptionButton
    if not check(people!=null,"Missing people in the group record"):return false
    var selected:=-1
    for i in people.item_count:
        if people.get_item_text(i)=="Aida Karimova":selected=i
    if not check(selected>=0,"Missing Aida"):return false
    people.select(selected)
    people.item_selected.emit(selected)
    for frame in 6:await process_frame
    var years:=node("archive-life-years") as Label
    if not check(years!=null and years.text=="2026–2067","Wrong span"):return false
    var sources:=node("archive-life-sources") as OptionButton
    var found:=-1
    for i in sources.item_count:
        if "Veronika Nazarova" in sources.get_item_text(i):found=i
    if not check((found!=-1)==taught,"Unverified teaching"):return false
    var position:=found if taught else sources.item_count-1
    sources.select(position)
    sources.item_selected.emit(position)
    for frame in 4:await process_frame
    var proof:String=node("archive-life-open").get_meta("source")
    if taught:
        var record:Dictionary=before.History.filter(func(r):return r.Type=="HandoverTaught")[0]
        if not check(proof==record.Id.replace("-",""),"Wrong teaching source"):return false
    if not await capture_folio("01-career.png",people):return false
    if not await click("archive-life-open",true):return false
    for frame in 18:await process_frame
    var paper:=node("archive-open-document") as Control
    if not check(paper!=null and paper.is_visible_in_tree() and paper.get_meta("history_id","")==proof,
        "Original record did not open"):return false
    if not await capture_folio("02-evidence.png",node("archive-desk")):return false
    print("GODOT GROUP BIOGRAPHY PASS taught=",taught," ",before.CurrentDate)
    return true
