extends "phase8_platform_route.gd"

func cup_page()->bool:
    if platform_control("cup-status")!=null:return true
    if not await click("nav-world",true):return false
    return await click("world-open-exchange",true)

func capacity(before:Dictionary)->bool:
    var later:=OS.get_cmdline_user_args().has("--saturday")
    if not await cup_page():return false
    if not await capture_folio("01-proof.png",platform_control("cup-print")):return false
    if not await click("cup-print",true):return false
    var issued:=await read_pointer_save()
    var issue:Dictionary=issued.FanzineIssues.back()
    var line:=platform_control("cup-handout") as Label
    if not check(issue.Cost==30 and issue.Copies==20 and "16.09.2026" in issue.Text and
        issued.Transactions.size()==before.Transactions.size()+1 and platform_control("cup-print")==null
        and line!=null and line.get_meta("day")=="2026-09-16","Missing date, issue or original price"):return false
    var game:String=line.get_meta("game")
    var imprint:int=line.get_meta("hour")
    if not check(("%02d:00"%imprint) in issue.Text,"Wrong original kickoff"):return false
    if later and not await click("cup-weekend",true):return false
    var day:="2026-09-19" if later else "2026-09-16"
    line=platform_control("cup-handout") as Label
    if not check(line!=null and line.get_meta("game")==game and line.get_meta("day")==day,"Handout did not follow game"):return false
    var hour:int=line.get_meta("hour")
    if not check(("%02d:00"%hour) in line.text,"Missing time"):return false
    var signed:=await read_pointer_save()
    if not check(signed.Transactions==issued.Transactions and signed.FanzineIssues==issued.FanzineIssues and
        signed.MatchdayPlans==issued.MatchdayPlans,"A second payment, altered text or altered train"):return false
    if not await capture_folio("02-date.png",line) or not await click("cup-imprint",true):return false
    var page:=platform_control("fanzine-readership") as Label
    if not check(page!=null and ("%02d:00"%hour) in page.text and
        choose("excluding the editor","кроме редактора") not in page.text and
        ("19" if later else "16") in page.text,"Wrong appointment or fictitious editor in workshop"):return false
    if not await capture_folio("03-imprint.png",page) or not await reload_career():return false
    if not check(signed==await read_pointer_save(),"Reload changed the issue or transfer"):return false
    for i in 2:
        if not await click("campaign-advance-week",true):return false
    var original:=await read_pointer_save()
    var deliveries:=func(s):return s.History.filter(func(h):return h.Type=="FanzineDistributed" and h.RelatedEntityIds[0]==issue.Id.Value)
    if not check(original.CurrentDate=="2026-09-16" and deliveries.call(original).size()==(0 if later else 1),
        "Phantom or missing distribution on Wednesday"):return false
    if later:
        for i in 3:
            if not await click("campaign-advance-day",true):return false
    var final:=await read_pointer_save()
    var receipts:Array=deliveries.call(final)
    if not check(receipts.size()==1 and receipts[0].Date==day and final.FanzineIssues.has(issue),
        "Missing or duplicate distribution on matchday"):return false
    if not await reload_career() or not await cup_page():return false
    line=platform_control("cup-handout") as Label
    if not check(line!=null and choose("distributed 2 of 20","раздали 2 из 20") in line.text,"Reader count mismatch"):return false
    print("CUP PRESS ",game," active=",day," kickoff=",hour," printed=",imprint)
    if not await capture_folio("04-readers.png",line) or not await click("cup-handout-match",true):return false
    var rail:=platform_control("fixture-binding")
    if not check(rail!=null,"Missing matchday"):return false
    var selected:=rail.find_children("*","Button",true,false).filter(func(b):return b.button_pressed)
    if not check(selected.size()==1 and selected[0].get_meta("fixture_id","")==game,"A different match was opened"):return false
    return await capture_folio("05-match.png",selected[0])
