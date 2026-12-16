extends "phase8_two_coasts_route.gd"

func closed()->bool:
    return node("cup-held-visit")!=null and node("cup-held-host")!=null and node("coast-visit")==null and node("coast-host")==null

func run()->void:
    var isolated:="terrace-cup-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==isolated and not FileAccess.file_exists(save_path),"Unsafe season slot"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var funded:=OS.get_cmdline_user_args().has("--fund")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    (node("start-setup") as FoldableContainer).folded=false
    var selector:=node("start-format") as OptionButton
    for i in selector.item_count:
        if selector.get_item_text(i)==choose("Pilot · civic life","Пилот · жизнь страны"):
            selector.select(i)
            selector.item_selected.emit(i)
            break
    var coast:=node("start-coasts") as OptionButton
    if not check(coast.visible and coast.selected==0 and coast.item_count==5,"Interrupted season is not opt-in"):return
    coast.select(4)
    coast.item_selected.emit(4)
    (node("start-seed") as LineEdit).text="1" if OS.get_cmdline_user_args().has("--deferred") else "15"
    for frame in 4:await process_frame
    if not await capture("01-start.png") or not await click("start-new",true) or not await exchanges():return
    if not check(node("cup-share")!=null and closed(),"No hold on ordinary travel"):return
    if not await capture_folio("02-suspension.png",node("cup-status")):return
    var before:=await read_pointer_save()
    var moved:Array=before.Characters.filter(func(c):return c.Name=="Erik Vale")
    if not check(before.FormatVersion==115 and moved.size()==1 and moved[0].Locality=="Millhaven" and
        before.Transactions.any(func(t):return t.Id==before.Interruption.Removal and t.Amount==-360) and
        before.Interruption.Reissued==null and not before.Seasons.any(func(s):return s.CompetitionName.contains("Harbour Cup")),
        "Suspension, residence or relocation expense missing"):return
    if funded and not await click("cup-share",true):return
    var signed:=await read_pointer_save()
    var payments:Array=signed.Transactions.filter(func(t):return t.Category=="Mill Yard reservation" and t.Amount==-80)
    if not check(payments.size()==int(funded) and (signed.Interruption.Share!=null)==funded and
        (not funded or payments[0].Id==signed.Interruption.Share.Payment),"Incorrect reservation payment"):return
    if not await reload_career() or not await exchanges():return
    if not await capture_folio("03-terms.png",node("cup-dates")):return
    for i in (3 if funded else 8):
        if not await click("campaign-advance-week",true):return
    if not await exchanges():return
    var issued:=await read_pointer_save()
    var season:Array=issued.Seasons.filter(func(s):return s.CompetitionName.contains("Harbour Cup"))
    if not check(season.size()==1 and issued.Interruption.Reissued!=null and issued.Interruption.Share==signed.Interruption.Share,
        "No published season or changed terms"):return
    var games:Array=issued.Fixtures.filter(func(f):return season[0].FixtureIds.has(f.Id))
    if not check(games.size()==2 and games[0].Result==null and games[1].Result==null and
        games[0].Date==("2026-07-29" if funded else "2026-09-02") and games[1].Date==("2026-08-12" if funded else "2026-09-16")
        and issued.Venues.any(func(v):return v.Id==games[0].VenueId and v.Name=="Mill Yard"),"Unexpected fixture dates or ground"):return
    if not await capture_folio("04-programme.png",node("cup-status")) or not await click("cup-programme",true):return
    var archive:=node("archive-open-document")
    if not check(archive!=null and archive.is_visible_in_tree() and
        str(archive.get_meta("history_id",""))==str(issued.Interruption.Reissued.Value).replace("-",""),"Wrong notice"):return
    if not await capture_folio("05-archive.png",archive):return
    for i in 3:
        if not await click("campaign-advance-week",true):return
    var completed:=await read_pointer_save()
    if not await reload_career() or not await exchanges():return
    var after:=await read_pointer_save()
    var played:Array=after.Fixtures.filter(func(f):return season[0].FixtureIds.has(f.Id) and f.Result!=null)
    if not check(played.size()==2 and completed.Fixtures==after.Fixtures and after.Interruption==issued.Interruption and after.Seasons.any(
        func(s):return s.Id==season[0].Id and s.CompletedOn==games[1].Date) and closed(),
        "Results, original notice or restriction did not survive"):return
    if not await capture_folio("06-settled.png",node("cup-status")):return
    for i in 2:
        var line:=node("cup-first" if i==0 else "cup-second") as Button
        var game:Dictionary=played[i]
        var result:Array=after.History.filter(func(h):return h.Type=="FixtureResult" and h.RelatedEntityIds.has(game.Id))
        var score:="%d–%d" % [game.Result.HomeGoals,game.Result.AwayGoals]
        if not check(line!=null and line.text.contains(score) and result.size()==1 and
            str(line.get_meta("source"))==str(result[0].Id).replace("-",""),"Incorrect public score link"):return
    if not await click("cup-second",true):return
    var report:=node("archive-open-document")
    if not check(report!=null and str(report.get_meta("history_id",""))==str(after.History.filter(
        func(h):return h.Type=="FixtureResult" and h.RelatedEntityIds.has(played[1].Id))[0].Id).replace("-",""),"Wrong final record"):return
    if not await capture_folio("07-result.png",report):return
    print("GODOT INTERRUPTED CUP PASS ",root.size," ",choose("EN","RU")," paid=",funded," delay=",(21 if funded else 56)," places=",(2 if funded else 1)," results=2 reload=2 source=1")
    if OS.get_cmdline_user_args().has("--homecoming"):
        await homecoming(played)
        return
    root.close_requested.emit()

func homecoming(played:Array)->void:
    var npc:=OS.get_cmdline_user_args().has("--council")
    var held:=OS.get_cmdline_user_args().has("--deferred")
    for i in 8:
        if not await click("campaign-advance-week",true):return
    if not npc:
        if not select_group("Northport Stand Assembly"):return
        for frame in 6:await process_frame
    if not await exchanges():return
    if not check(node("cup-review")!=null and (node("cup-sign")!=null)==(not held and not npc),
        "Wrong return authority or civic decision"):return
    if not await capture_folio("08-hearing.png",node("cup-review")):return
    if npc:
        for i in 2:
            if not await click("campaign-advance-week",true):return
    elif not held:
        if not await click("cup-sign",true):return
    var vote:=await read_pointer_save()
    var charges:Array=vote.Transactions.filter(func(t):return t.Category=="Harbour Field reopening")
    if not check(charges.size()==int(not held) and vote.has("Homecoming")==(not held) and (held or
        (vote.Homecoming.ByCouncil==npc and charges[0].Amount==-45 and charges[0].Id==vote.Homecoming.Transfer)),
        "Unexpected or free ground"):return
    if not await reload_career() or not await exchanges():return
    if not await capture_folio("09-decision.png",node("cup-status")):return
    for i in 4:
        if not await click("campaign-advance-week",true):return
    var settled:=await read_pointer_save()
    if not await reload_career() or not await exchanges():return
    var final:=await read_pointer_save()
    var cups:Array=final.Seasons.filter(func(s):return s.CompetitionName.contains("Harbour Cup") and s.CompletedOn!=null)
    if not check(settled.Fixtures==final.Fixtures and cups.size()==(1 if held else 2) and
        final.Fixtures.has(played[0]) and final.Fixtures.has(played[1]) and final.Characters.any(
            func(c):return c.Name=="Erik Vale" and c.Locality=="Millhaven"),"Lost home results, original matches or resident"):return
    if not await capture_folio("10-return.png",node("cup-status")):return
    if held:
        if not check(node("cup-review")!=null and node("cup-source")==null and not final.has("Homecoming"),"Premature opening"):return
    else:
        var signed:Dictionary=final.Homecoming
        if not check(signed==vote.Homecoming and node("cup-home")!=null and node("cup-away")!=null and
            final.Fixtures.any(func(f):return f.Id==cups[1].FixtureIds[0] and f.Result!=null and final.Venues.any(
                func(v):return v.Id==f.VenueId and v.Name=="Harbour Field")),"Ground or score missing"):return
        if not await click("cup-source",true):return
        var doc:=node("archive-open-document")
        if not check(doc!=null and str(doc.get_meta("history_id",""))==str(signed.Record.Value).replace("-",""),"Wrong home source"):return
        if not await capture_folio("11-release.png",doc):return
    print("GODOT RETURN CUP PASS ",root.size," ",choose("EN","RU")," npc=",npc," held=",held," cost=",(0 if held else 45)," seasons=",cups.size()," resident=1 reload=2")
    root.close_requested.emit()
