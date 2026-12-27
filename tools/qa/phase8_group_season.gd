extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var branch:=OS.get_cmdline_user_args().has("--branch")
    if not await show_year("2026"):return false
    var picker:=node("honours-changes") as OptionButton
    if not check(picker!=null and node("yearbook-movement")!=null and node("yearbook-creative")!=null,"Missing roster detail"):return false
    var kinds:={}
    var exit_row:=-1
    for i in picker.item_count:
        var kind:String=picker.get_item_metadata(i)
        kinds[kind]=kinds.get(kind,0)+1
        if kind=="Exit":exit_row=i
    if not check(kinds.get("Entry")==1 and kinds.get("Exit")==1 and not kinds.has("Unclassified"),
        "Departure not counted exactly once "+str(kinds)):return false
    if not check(kinds.has("Control") if branch else (kinds.get("Artwork")==2 and kinds.get("Role")==1),
        "Lost a decision or credited paid plans "+str(kinds)):return false
    picker.select(exit_row)
    picker.item_selected.emit(exit_row)
    for frame in 4:await process_frame
    var action:=node("honours-change") as Button
    if not check(action.size.x>=78 and action.size.y<=64 and picker.size.x>130,"Unusable roster link "+str(action.size)):return false
    var token:String=action.get_meta("source")
    var entry:Array=before.History.filter(func(r):return r.Id.replace("-","")==token and r.Type=="MembershipChanged")
    if not check(entry.size()==1,"An exit must point to a status change"):return false
    if not await capture_folio("01-roster.png",picker) or not await click("honours-change",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==token,"Archive opened the wrong transfer"):return false
    var detail:String=node("archive-selected-detail").text
    var outcome:=choose("Former member","Бывший участник") if branch else choose("Expelled","Исключён")
    if not check(detail.contains("→") and detail.contains(outcome),"Missing localized status "+detail):return false
    if not await capture_folio("02-exit.png",node("archive-desk")):return false
    print("GODOT GROUP REVIEW PASS ",token," ",kinds)
    return true
