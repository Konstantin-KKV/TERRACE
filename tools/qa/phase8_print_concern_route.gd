extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var rule:=OS.get_cmdline_user_args().has("--rule")
    var trusted:=OS.get_cmdline_user_args().has("--trusted")
    var private_view:=OS.get_cmdline_user_args().has("--private")
    var separate:=not (trusted or private_view)
    var peer:="The Lockkeepers"
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    if node("readings-bond")==null and not await click("readings-open",true):return false
    var picker:=node("readings-peer") as OptionButton
    if not check(picker!=null and picker.is_visible_in_tree(),"No partner selector"):return false
    var directory:=node("readings-contacts-count") as Label
    if not check(directory!=null and choose("Editorial contacts","Редакций для переписки") in directory.text and
        str(picker.item_count) in directory.text,"Inconsistent desk directory"):return false
    var selected:=false
    for i in picker.item_count:
        if peer in picker.get_item_text(i):
            selected=true
            picker.select(i)
            picker.item_selected.emit(i)
            break
    if not check(selected,"No Lockkeepers desk"):return false
    for frame in 6:await process_frame
    var note:=node("readings-appeal") as Label
    if not check((note!=null)==separate and node("readings-Separate")!=null and
        (node("readings-Shared")!=null)==(not separate),"Wrong masthead choices for "+peer):return false
    if separate and not check(peer in note.text and (choose("neutrality","нейтралитета") in note.text)==rule and
        choose("After the appeal","После обращения") in note.text,"Missing source of concern"):return false
    if not await capture_folio("01-offer.png",node("readings-open")):return false
    if not await click("readings-Separate" if separate else "readings-Shared",true):return false
    var booked:=await read_pointer_save()
    var issue:Dictionary=booked.TwinEditions[-1]
    if not check(issue.Credit==int(not separate) and (issue.Guest.get("Concern")!=null)==separate and
        booked.Transactions.size()==before.Transactions.size()+2 and (booked.FormatVersion==221)==separate,
        "Expected two separate payments and the original byline"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    var done:=await read_pointer_save()
    if not check(done.TwinEditions[-1].Result==1 and done.TwinEditions[-1].Guest==issue.Guest,"Exchange incomplete"):return false
    if not await reload_career() or not check(done==await read_pointer_save(),"Changed after reload"):return false
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    if node("readings-bond")==null and not await click("readings-open",true):return false
    var receipt:=node("readings-receipt") as Label
    if not check(receipt!=null and (choose("After the appeal","После обращения") in receipt.text)==separate,
        "Lost response on the receipt"):return false
    if not await capture_folio("02-receipt.png",node("readings-open")):return false
    print("GODOT PRINT CONCERN PASS ",root.size," rule=",rule," separate=",separate)
    return true
