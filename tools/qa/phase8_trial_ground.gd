extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var moved:=args.has("--new")
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var notice:=node("trial-ground") as Label
    var cards:=node("trust-credentials") as Button
    var oldName:="North Bank Ground"
    var newName:="Wharf Park"
    if not check(notice!=null and notice.get_meta("current")==moved and
        notice.get_meta("site")== (newName if moved else oldName) and newName in notice.text and
        cards!=null and cards.is_visible_in_tree()==moved,"The ground in the trial disagrees with the offer"):return false
    if not await capture_folio("01-ground.png",notice):return false
    if moved:
        if not await click("trust-credentials",true):return false
        if not await click("campaign-save-command",true):return false
        var saved:=read_slot()
        var who:String=before.SelectedOrganizationId
        var oldGroup:Dictionary=before.Organizations.filter(func(o):return o.Id==who)[0]
        var group:Dictionary=saved.Organizations.filter(func(o):return o.Id==who)[0]
        if not check(saved.FormatVersion==299 and saved.Transactions.size()==before.Transactions.size()+1 and
            saved.ClubTransitions[0].Credentials.size()==2 and group.Cash==oldGroup.Cash-16 and
            saved.OldEnd==before.OldEnd,"A new registration lost its location or charged the wrong amount"):return false
        if not await capture_folio("02-registered.png",node("trial-ground")):return false
    else:
        if not await click("campaign-save-command",true):return false
        if not check(read_slot()==before,"Reading about the old trial changed payments"):return false
    var source:String
    if args.has("--move"):
        source=before.OldEnd.Settlement.Record.Value
        if not await click("trial-ground-move",true):return false
    else:
        source=before.ClubTransitions[0].AnnouncementId.Value
        if not await click("trial-ground-terms",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==source.replace("-",""),"Opened the wrong ground receipt"):return false
    if not await capture_folio("03-receipt.png",node("archive-desk")):return false
    print("GODOT LOCAL TRIAL PASS ",source)
    return true
