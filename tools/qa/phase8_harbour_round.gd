extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-matchday",true):return false
    var first:=OS.get_cmdline_user_args().has("--first")
    var final:=OS.get_cmdline_user_args().has("--final")
    if first:
        if not check(platform_control("harbour-next")!=null and platform_control("harbour-first")==null,"Score leaked before kickoff"):return false
        if not await click("harbour-next",true):return false
        var waiting:=platform_control("harbour-pending")
        if not check(waiting!=null and platform_control("harbour-target")==null and platform_control("harbour-table")==null,
            "Target guessed before the opening score"):return false
        if not await capture_folio("01-pending.png",waiting):return false
        if not await click("harbour-pending",true):return false
        return check(platform_control("harbour-next")!=null and before==await read_pointer_save(),"Changed the first game")
    var leg:=platform_control("harbour-first") as Button
    var target:=platform_control("harbour-target") as Label
    if not check(leg!=null and "2–4" in leg.text and leg.size.x>150,"Missing first-leg record"):return false
    if final:
        var last:=platform_control("harbour-table") as Button
        if not check(last!=null and target==null and platform_control("harbour-print")==null,"Missing certified decision"):return false
        var source:String=last.get_meta("source")
        if not await capture_folio("01-final.png",last) or not await click("harbour-table",true):return false
        var paper:=platform_control("archive-open-document")
        if not check(paper!=null and paper.get_meta("history_id")==source and
            before.History.any(func(e):return e.Id.replace("-","")==source and e.Date==before.CurrentDate and e.Type=="SeasonCompleted"),
            "The ruling must come from the current season"):return false
        if not await capture_folio("02-ruling.png",paper):return false
        return check(before==await read_pointer_save(),"Reading the ruling changed the game")
    if not check(target!=null and target.size.x>200 and target.size.y<45 and
        target.get_parent().size.y<88 and target.get_global_rect().end.x<=root.size.x and target.get_meta("difference")==-2 and "3" in target.text and "2" in target.text and
        platform_control("harbour-table")==null and platform_control("harbour-print")!=null,"Missing target or early title"):return false
    if not await capture_folio("01-margin.png",target) or not await click("harbour-print",true):return false
    var issue:=platform_control("harbour-edition")
    if not check(issue!=null and platform_control("harbour-print")==null,"Duplicate order still offered"):return false
    var paid:=await read_pointer_save()
    if not check(paid.FanzineIssues.size()==(0 if before.get("FanzineIssues")==null else before.FanzineIssues.size())+1 and paid.FanzineIssues.back().Cost==30 and
        paid.Transactions.size()==before.Transactions.size()+1 and paid.MatchdayPlans==before.MatchdayPlans,"Wrong charge or train"):return false
    if not await capture_folio("02-paid.png",issue) or not await reload_career():return false
    return check(paid==await read_pointer_save(),"Lost paid report")
