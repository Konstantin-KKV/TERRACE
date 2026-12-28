extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var vote:Dictionary=before.LeadershipDecisions.filter(func(d):return d.OrganizationId==owner)[0]
    var active:bool=vote.get("Outcome")==null
    if not await click("nav-group",true) or not await click("read-leadership",true):return false
    if active:
        var names:=[1,2]
        if OS.get_cmdline_user_args().has("--vacant"):names=[2,5]
        if OS.get_cmdline_user_args().has("--third"):names=[1,2,5]
        var button:=node("election-hold") as Button
        if not check(button!=null and button.disabled,"Empty vote permitted"):return false
        for num in names:
            if not await click("election-name-3000000000000000000000000000000"+str(num),true):return false
        if not check(not button.disabled,"A real ballot could not be held"):return false
        if not await capture_folio("01-before.png",button.get_parent()):return false
        if not await click("election-hold",true):return false
        for frame in 6:await process_frame
        if not await click("read-leadership",true):return false
    var picker:=node("election-register") as OptionButton
    if not check(picker!=null and picker.is_visible_in_tree(),"No election register"):return false
    var index:=-1
    for i in picker.item_count:
        if str(picker.get_item_metadata(i))==vote.Id:index=i
    if not check(index>=0,"Historical vote missing"):return false
    picker.select(index)
    picker.item_selected.emit(index)
    for frame in 6:await process_frame
    var rule:=node("election-rule") as Label
    if not check(rule!=null and rule.is_visible_in_tree() and node("election-roll")!=null,"Missing tally and electorate"):return false
    if OS.get_cmdline_user_args().has("--tied") and not check(rule.get_meta("criterion","")=="Authority","Lost authority tie-break"):return false
    if not await capture_folio("02-count.png",picker):return false
    var saved:=before
    if active:
        if not await click("campaign-save-command",true):return false
        saved=read_slot()
    var record:Dictionary=saved.LeadershipDecisions.filter(func(d):return d.Id==vote.Id)[0].Outcome
    for id in record.Election.Candidates:
        var total:=0
        for mark in record.Ballots:
            if mark.ChoiceId==id:total+=int(mark.Weight)
        var row:=node("election-count-"+id.replace("-","")) as Label
        if not check(row!=null and (choose("Votes ","Голосов ")+str(total)+"   /") in row.text,"Wrong tally for "+id):return false
    var has_transfer:bool=record.get("SuccessionHistoryId")!=null
    if not check(has_transfer==(node("election-handover")!=null),"Appointment confused with retention"):return false
    var target:String=record.SuccessionHistoryId if has_transfer else record.HistoryId
    if not await click("election-handover" if has_transfer else "election-minutes",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==target.replace("-",""),"Lost exact governing record"):return false
    if not await capture_folio("03-file.png",node("archive-desk")):return false
    print("GODOT LEADERSHIP COUNT PASS ",vote.Id," ",record.LeaderId," ",record.Ballots.size())
    return true
