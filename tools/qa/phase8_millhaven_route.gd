extends "phase8_interruption_route.gd"

# Continue from the two genuine fixtures. Select the local association at the same
# date as the persistence comparison. Every financial action uses a live button.
func homecoming(played:Array)->void:
    var local:=OS.get_cmdline_user_args().has("--local")
    if not select_group("Northport Stand Assembly"):return
    for frame in 6:await process_frame
    if not await exchanges() or not await capture_folio("08-reading.png",node("mill-desk")):return
    for index in 2:
        if not await click("mill-hold",true):return
        var paid:=await read_pointer_save()
        if not check(paid.Transactions.back().Amount==-35 and node("mill-share")==null and node("mill-booked")!=null,
            "The meeting was not paid or it produced an early letter"):return
        if not await click("campaign-advance-week",true) or not await exchanges():return
        if not await click("mill-share",true):return
        var post:=await read_pointer_save()
        var letters:Array=post.MillhavenLetters
        var author:Dictionary=letters.back()
        var source:Array=post.CommunityEvents.filter(func(e):return e.Id==author.Evening.Value and e.Outcome!=null)
        if not check(post.FormatVersion==117 and letters.size()==index+1 and source.size()==1 and
            post.Characters.any(func(c):return c.Id==author.Reader.Value and c.Locality=="Millhaven") and
            node("mill-autonomy")==null and node("mill-share")==null,"Letter lacks a programme, reader or waiting period"):return
        if not await reload_career() or not await exchanges():return
        if not await capture_folio("09-library.png" if index==0 else "10-song.png",node("mill-desk")):return
    for i in 6:
        if not await click("campaign-advance-week",true):return
    if not await exchanges() or not await click("cup-sign",true):return
    if not await capture_folio("11-vote.png",node("mill-desk")):return
    if not await click("mill-autonomy" if local else "mill-supervised",true):return
    var vote:=await read_pointer_save()
    var branches:Array=vote.RegionalBranches.filter(func(b):return b.SiteId=="millhaven")
    if not check(branches.size()==1 and branches[0].Autonomy==int(local) and vote.Homecoming.Transfer!=null,
        "Expected a distinct branch and retained home programme"):return
    var branch:Dictionary=branches[0]
    var owners:Array=vote.Organizations.filter(func(o):return o.Id==branch.BranchOrganizationId)
    var leader:Array=vote.Characters.filter(func(c):return c.Name=="Erik Vale")
    if not check(owners.size()==1 and owners[0].Members.size()==3 and owners[0].Cash==0 and
        owners[0].LeaderId==leader[0].Id and owners[0].Locality=="Millhaven","Missing branch, founder or original residence"):return
    if not await reload_career() or not await exchanges():return
    if not await capture_folio("12-branch.png",node("mill-charter")) or not await click("mill-charter",true):return
    var opened:=node("archive-open-document")
    if not check(opened!=null and str(opened.get_meta("history_id",""))==str(branch.FoundingHistoryId).replace("-",""),"Wrong branch archive"):return
    if not await capture_folio("13-charter.png",opened):return
    if not select_group(owners[0].Name):return
    for frame in 6:await process_frame
    for i in 4:
        if not await click("campaign-advance-week",true):return
    var ledger:=await read_pointer_save()
    if not await reload_career():return
    var restored:=await read_pointer_save()
    var payment:Array=restored.Transactions.filter(func(t):return t.Category=="Branch remittance" and t.Source==branch.BranchOrganizationId and t.Amount<0)
    var fee:=6 if local else 15
    if not check(ledger.Transactions==restored.Transactions and payment.size()==1 and payment[0].Amount==-fee and
        restored.MillhavenLetters==vote.MillhavenLetters and restored.Fixtures.has(played[0]) and restored.Fixtures.has(played[1]),
        "Remittance, original fixture or local link missing"):return
    if not await click("nav-overview",true) or not await capture("14-group.png"):return
    print("GODOT MILLHAVEN PASS ",root.size," ",choose("EN","RU")," local=",local," nights=2 cost=70 readers=2 founders=3 remitted=",fee," reload=4")
    root.close_requested.emit()
