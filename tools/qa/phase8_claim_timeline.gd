extends "phase8_debate_route.gd"

func run()->void:
    var dir := "terrace-timeline-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Unsafe new observer"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var direct:=OS.get_cmdline_user_args().has("--direct")
    var denied:=OS.get_cmdline_user_args().has("--denied")
    var old:=OS.get_cmdline_user_args().has("--first")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign","Новая кампания")) or not await dossier():return
    if not await click("relationship-inquiry",true):return
    if denied:
        if not await click("campaign-advance-week",true) or not await dossier() or not await click("relationship-inquiry",true):return
    var before:=await read_pointer_save()
    var learned:Dictionary=before.KnowledgeClaims.back()
    if not check(learned.Evidence.size()==1 and learned.Status==0,"First source must be unconfirmed"):return
    if not await click("campaign-advance-day",true) or not await dossier():return
    var list:=node("relationship-claims") as ItemList
    for i in list.item_count:
        if str(list.get_item_metadata(i)).replace("-","")==learned.Id.replace("-",""):
            list.select(i)
            list.item_selected.emit(i)
            break
    for frame in 6:await process_frame
    if not await click("claim-check-DirectQuestion" if direct else "claim-check-SecondSource",true):return
    var after:=await read_pointer_save()
    var claim:Dictionary=after.KnowledgeClaims.back()
    if not check(claim.Status==(3 if denied else 0 if direct else 1) and claim.Evidence.size()==2 and
        learned.Evidence[0]==claim.Evidence[0],"Checking overwrote the first report"):return
    if not await reload_career() or not await dossier():return
    var index:=node("dossier-chronology") as FoldableContainer
    index.folded=false
    for frame in 6:await process_frame
    if not check(int(node("contact-dates").get_meta("days"))==0,"A rumour became a meeting"):return
    var search:=node("relationship-history-search") as LineEdit
    var rows:=node("relationship-timeline") as ItemList
    var button:=node("relationship-history-source") as Button
    for n in [0,1]:
        var proof:Dictionary=claim.Evidence[n]
        search.text=proof.On
        search.text_changed.emit(search.text)
        for frame in 6:await process_frame
        var expected:String=proof.HistoryId.replace("-","")
        var found:=-1
        for i in rows.item_count:
            if not rows.is_item_selectable(i):continue
            rows.select(i)
            rows.item_selected.emit(i)
            if button.visible and button.get_meta("source","")==expected:
                found=i
                break
        if not check(found>=0,"Missing exact dated evidence "+str(n)):return
        var wording:=rows.get_item_tooltip(found)
        if not check((choose("First account","Первое сообщение") in wording)==(n==0) and
            (not russian or ("said" not in wording and "avoided" not in wording)),"Wrong time or language "+wording):return
        if not await capture_folio("01-report.png" if n==0 else "02-check.png",rows):return
        if old:break
    var link:String=button.get_meta("source","")
    if not await click("relationship-history-source",true):return
    for frame in 8:await process_frame
    var paper:=node("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==link,"Incorrect source paper"):return
    if not await capture_folio("03-paper.png",paper) or not check(after==await read_pointer_save(),"Inquiry charged again"):return
    print("GODOT TIMELINE PASS ",choose("EN","RU")," status=",claim.Status," first=",old)
    root.close_requested.emit()
