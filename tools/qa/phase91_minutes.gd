extends "phase9_month.gd"

# Exercise the real decision, then follow its own archive link and resume.
func exercise()->void:
    dry=true
    if not await use("start-new"):return
    for i in 180:
        if view("nav-group"):break
        await process_frame
    if not await use("nav-group") or not await use("assembly-raise-club-funded-materials"):return
    if not await use("assembly-review-action") or not await pick("assembly-policy-commitment",1):return
    var preview:=view("settlement-preview") as Label
    if not need(preview!=null and local("Expected consent","Прогноз поддержки") in preview.text and
        local("Accept club funding","Принять помощь клуба") in preview.text and
        (not ru or not "commits to" in preview.text),"Forecast must separate terms and prediction"):return
    if not await press(button("Put this settlement to those who decide","Вынести условия соглашения на решение")):return
    if not need(view("council-materials-terms")!=null,"Missing funding decision"):return
    var state:=await saved()
    if not need(state.LeadershipDecisions.size()==1 and state.PolicyDisputes.size()==1,"Wrong decision count"):return
    var result:Dictionary=state.LeadershipDecisions[0].Outcome
    if not need(result.Ballots.size()==2 and result.Ballots.all(func(b):return b.Weight==1 and b.ChoiceId==result.LeaderId) and
        state.PolicyDisputes[0].SettledHistoryId!=null and state.PolicyDisputes[0].SettledHistoryId!=result.HistoryId and
        result.Disagreements.any(func(d):return d.Voiced and d.CharacterId==result.LeaderId),"Expected separate votes and policy dissent"):return
    for step in 2:
        if step==1:
            if not await use("campaign-load-command"):return
            for i in 180:
                if view("nav-group"):break
                await process_frame
            if not await use("nav-group"):return
        if not await use("read-leadership"):return
        var receipt:=view("leadership-minutes") as Label
        var link:=view("election-minutes") as Button
        if not need(receipt!=null and link!=null and receipt.get_meta("record")==result.HistoryId and
            link.get_meta("record")==result.HistoryId,"Minutes point to the wrong event"):return
        var body:=receipt.text
        print("MINUTES ",body.replace("\n"," | "))
        if not need(local("Backed the settlement · 2 of 2   /   2 needed","За соглашение · 2 из 2   /   нужно 2") in body and
            local("Accept club funding","Принять помощь клуба") in body and
            local("Opposed this policy · ","Против этой меры · ") in body and
            not "Consent " in body and not "Openly opposed:" in body and not "settled its leadership" in body,
            "Missing consent, threshold, obligation or public disagreement"):return
        var scroll:=view("campaign-scroll") as ScrollContainer
        if scroll and scroll.is_ancestor_of(receipt):scroll.ensure_control_visible(receipt)
        for i in 60:
            if view("paper-curl")==null:break
            await process_frame
        if not need(view("paper-curl")==null,"Sheet turn did not end"):return
        await mark("minutes-"+str(step))
        if not await press(link):return
        var detail:=view("archive-selected-detail") as Label
        if not need(detail!=null and body in detail.text,"Archive did not reproduce the selected minutes"):return
        await mark("archive-"+str(step))
        if not need(state==await saved(),"Reading minutes or reloading changed the save"):return
    print("GODOT PHASE 9.1 MINUTES PASS ",local("EN","RU")," ",root.size)
