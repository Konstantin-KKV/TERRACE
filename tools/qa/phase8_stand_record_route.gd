extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var neutral:=OS.get_cmdline_user_args().has("--neutral")
    var compromise:=OS.get_cmdline_user_args().has("--compromise")
    if not await click("nav-group",true) or not await click("read-minutes",true):return false
    var names:=node("stand-public-views") as Label
    if not check(names!=null and node("stand-division")!=null and names.text.split("\n")[-1].ends_with("2") and
        node("stand-view-Boycotts")==null and (node("stand-view-Equality")!=null)==(not neutral),
        "Hidden position exposed or public minority missing"):return false
    var retention:=node("stand-retention") as Label
    if not check((retention!=null)==(not compromise) and (compromise or
        choose("three seasons","три сезона") in retention.text),"Wrong active rule for membership"):return false
    if neutral:
        if not check(node("stand-displays")==null and node("stand-display-source")==null,
            "Plain artwork became an appeal"):return false
        if not await capture_folio("01-register.png",names):return false
    else:
        var tally:=node("stand-displays") as Label
        var position:=node("stand-practice") as Label
        var last:=node("stand-display-source") as Button
        var expected:=choose("appeals 0","обращений 0") if compromise else choose("appeals 1","обращений 1")
        if not check(tally!=null and last!=null and position!=null and expected in tally.text and
            tally.text.ends_with("1" if compromise else "0"),"Appeal and cultural fallback mixed up"):return false
        if not await capture_folio("01-register.png",last) or not await click("stand-display-source",true):return false
        for frame in 6:await process_frame
        var detail:=node("archive-selected-detail") as Label
        if not check(detail!=null and detail.is_visible_in_tree() and detail.text.length()>0,"Display record not opened"):return false
        if not await capture_folio("02-source.png",detail):return false
    if not check(before==await read_pointer_save(),"Reading the stand record changed the campaign"):return false
    if not await reload_career() or not check(before==await read_pointer_save(),"Order or minutes changed at reload"):return false
    print("GODOT STAND RECORD PASS ",root.size," neutral=",neutral," compromise=",compromise)
    return true
