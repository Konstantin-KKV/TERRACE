extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-overview",true):return false
    if OS.get_cmdline_user_args().has("--group-end"):return await finish_story(before,false)
    var title:=platform_control("season-title") as Label
    if not check(title!=null,"Missing group project"):return false
    if not await capture_folio("01-project.png",title):return false
    if OS.get_cmdline_user_args().has("--hearing"):
        if not check(platform_control("season-begin")==null and platform_control("season-pause")!=null,
            "Hearing changed the project"):return false
        if not await click("season-pause",true) or not await click("season-leave",true):return false
        var left:=await read_pointer_save()
        if not check(left.SeasonNotes.back().Action==3 and left.Transactions==before.Transactions,"No exit"):return false
        return await roundtrip(left)
    for act in ["begin","pause","resume"]:
        if not await click("season-"+act,true):return false
    var started:=await read_pointer_save()
    if not check(started.FormatVersion==242 and started.SeasonNotes.size()==3 and
        started.Transactions==before.Transactions,"Tracking changed group money"):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return false
    if not await click("nav-overview",true):return false
    var saved:=await read_pointer_save()
    title=platform_control("season-title") as Label
    if not check(title!=null and choose("First date recorded","Первая дата есть") in title.text and
        saved.CommunityEvents.size()>before.CommunityEvents.size(),"No first receipt"):return false
    if not await capture_folio("02-return.png",title):return false
    return await roundtrip(saved)

func contribution(before:Dictionary)->bool:
    if not await click("read-career-path",true):return false
    return await finish_story(before,true)

func finish_story(before:Dictionary,personal:bool)->bool:
    if not await capture_folio("01-ready.png",platform_control("season-file")):return false
    if not await click("season-file",true):return false
    var saved:=await read_pointer_save()
    var note:Dictionary=saved.SeasonNotes.back()
    var entry:Dictionary=saved.History.filter(func(h):return h.Type=="TwoSeasonLog").back()
    if not check(note.Personal==personal and note.Action==4 and note.Receipts.size()==2 and
        note.Receipts[0]!=note.Receipts[1] and saved.Transactions==before.Transactions and
        entry.RestrictedTo.is_empty()==personal and saved.SeasonNotes.size()==before.SeasonNotes.size()+1,
        "Wrong audience or proof"):return false
    if not await roundtrip(saved):return false
    if not await click("read-career-path" if personal else "nav-overview",true):return false
    if not check(platform_control("season-file")==null and platform_control("season-title")!=null,"Duplicate filing"):return false
    return await capture_folio("02-filed.png",platform_control("season-title"))

func roundtrip(saved:Dictionary)->bool:
    if not await reload_career():return false
    var restored:=await read_pointer_save()
    return check(restored==saved,"Season book changed after load")
