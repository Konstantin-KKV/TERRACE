extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var vote:Dictionary=before.LeadershipDecisions.filter(func(d):return d.OrganizationId==owner)[0]
    var args:=OS.get_cmdline_user_args()
    var active:=not args.has("--past")
    var expected:=1 if args.has("--one") else 2
    var wins:=args.has("--wins")
    var saved:=before
    if not await click("nav-group",true) or not await click("read-leadership",true):return false
    if active:
        for i in [1,5]:
            if not await click("election-name-3000000000000000000000000000000"+str(i),true):return false
        var forecast:=node("election-preview") as Label
        if not check(forecast!=null and forecast.get_meta("letters")==expected and
            "Aida Karimova → Mikhail Orlov" in forecast.text and
            ("Sofia Volkov → Nikita Lebedev" in forecast.text)==(expected==2),"Lost a recommendation or used an undisclosed view"):return false
        if not await capture_folio("01-forecast.png",forecast):return false
        if not await click("election-hold",true):return false
        for frame in 6:await process_frame
        if not await click("read-leadership",true):return false
        if not await click("campaign-save-command",true):return false
        saved=read_slot()
    var book:=node("election-register") as OptionButton
    if not check(book!=null,"Missing review book"):return false
    for i in book.item_count:
        if str(book.get_item_metadata(i))==vote.Id:
            book.select(i)
            book.item_selected.emit(i)
            break
    for frame in 5:await process_frame
    var result:Dictionary=saved.LeadershipDecisions.filter(func(d):return d.Id==vote.Id)[0].Outcome
    var letters:Array=result.Election.Letters
    var leader:="30000000-0000-0000-0000-00000000000"+("5" if wins else "1")
    if not check(saved.FormatVersion==296 and result.LeaderId==leader and letters.size()==expected,
        "Expected two completed pairs, trust and a close vote to matter"):return false
    for item in letters:
        var ident:String=item.Speaker.Value.replace("-","")
        var label:=node("election-letter-"+ident) as Label
        if not check(label!=null and label.is_visible_in_tree() and "→" in label.text,"Unfiled recommendation"):return false
    if not await capture_folio("02-result.png",book):return false
    var row:Dictionary=letters.back()
    var record:String=row.Last.Value.replace("-","")
    if not await click("shift-"+row.Speaker.Value.replace("-","")+"-"+record,true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==record,"Wrong shared shift"):return false
    if not await capture_folio("03-shift.png",node("archive-desk")):return false
    print("GODOT LETTERS PASS ",result.LeaderId," ",letters.size()," ",record)
    return true
