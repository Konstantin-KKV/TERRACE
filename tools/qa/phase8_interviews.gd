extends "phase8_timeline.gd"

func find_fact(fact:Dictionary)->bool:
    if not await click("nav-records",true) or not await click("cashbook-archive-index",true):return false
    await time_range(fact.Date)
    var list:=node("archive-records") as ItemList
    for i in list.item_count:
        if not list.get_item_text(i).contains(choose("Match attendance","Посещаемость матча")):continue
        list.select(i)
        list.item_selected.emit(i)
        for frame in 4:await process_frame
        if node("archive-open-document").get_meta("history_id","")==fact.Id.replace("-",""):return true
    return check(false,"No original attendance report on "+fact.Date)

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var retired:=OS.get_cmdline_user_args().has("--retired")
    var compare:=OS.get_cmdline_user_args().has("--compare")
    var fact:Dictionary=before.History.filter(func(r):return r.Type=="MatchdayOutcome" and owner in r.RelatedEntityIds)[0]
    var speaker:=""
    if retired:
        var exit_note:Dictionary=before.History.filter(func(r):return r.Type=="RotaRetired" and r.RelatedEntityIds[0]==owner).back()
        fact=before.History.filter(func(e):return e.Id==exit_note.RelatedEntityIds[3])[0]
        speaker=exit_note.RelatedEntityIds[1]
    if not await find_fact(fact):return false
    var witness:=node("testimony-witness") as OptionButton
    if not check(witness!=null,"Missing firsthand witnesses"):return false
    if retired:
        var person:Dictionary=before.Characters.filter(func(c):return c.Id==speaker)[0]
        var picked:=false
        for i in witness.item_count:
            if person.Name in witness.get_item_text(i) and choose("retired","после ухода") in witness.get_item_text(i):
                witness.select(i)
                witness.item_selected.emit(i)
                picked=true
        if not check(picked,"Missing recorded retirement"):return false
    if compare:
        var angle:=node("testimony-angle") as OptionButton
        angle.select(1)
        angle.item_selected.emit(1)
    if not await capture_folio("01-terms.png",node("archive-open-document")):return false
    if not await click("testimony-file",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    var pages:Array=after.History.filter(func(e):return e.Type=="StandInterviewFiled" and e.RestrictedTo==[owner])
    if not check(pages.size()==(2 if compare else 1) and pages.back().RelatedEntityIds[1]==fact.Id and
        after.History.filter(func(e):return e.Id==fact.Id)[0]==fact and
        after.Transactions.size()==before.Transactions.size()+1 and after.Transactions.back().Amount==-6 and
        (not retired or pages.back().RelatedEntityIds[3]==speaker),"Lost source or debit"):return false
    if not await find_fact(fact):return false
    var note:=node("testimony-view") as Label
    if not check(note!=null and note.text.contains(choose("not independently verified","без независимой проверки")) and
        note.get_meta("source")==pages.back().Id.replace("-","") and node("testimony-file")==null and
        node("testimony-heading").text.contains(choose("Different interpretations","Трактовки расходятся"))==compare,
        "Unlabelled source or duplicate invitation"):return false
    if not await capture_folio("02-reload.png",node("archive-open-document")):return false
    if not await click("testimony-open",true):return false
    if compare and not await click("testimony-previous",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==pages[0].Id.replace("-",""),"Version link lost"):return false
    if not await click("testimony-fact",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==fact.Id.replace("-",""),"Original lost"):return false
    print("GODOT TESTIMONY PASS retired=",retired," accounts=",pages.size()," date=",after.CurrentDate)
    return true
