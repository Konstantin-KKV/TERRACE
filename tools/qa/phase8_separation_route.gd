extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var stay:=OS.get_cmdline_user_args().has("--same")
    var grant:=OS.get_cmdline_user_args().has("--grant")
    var debt:=OS.get_cmdline_user_args().has("--debt")
    var terms:=2 if grant else (1 if debt else 0)
    if not await click("nav-group",true) or not await click("read-branches",true):return false
    var picker:=node("split-terms-selector") as OptionButton
    if not check(picker!=null and picker.visible,"Missing split selector"):return false
    if terms>0:
        picker.grab_focus()
        await step(KEY_SPACE)
        for i in picker.item_count:
            if picker.get_popup().get_focused_item()==terms:break
            await step(KEY_DOWN)
        await step(KEY_ENTER)
    var preview:=node("split-preview") as Label
    if not check(picker.selected==terms and preview!=null and "200" in preview.text and
        (choose("different rules","разные правила") in preview.text)==(not stay and terms==0) and
        "Yuri" not in preview.text,"Terms, privacy or procedural disagreement changed"):return false
    if not await capture_folio("01-terms.png",node("split-vote")) or not await click("split-vote",true):return false
    if not await click("campaign-save-command",true):return false
    var after:=read_slot()
    var link:Dictionary=after.RegionalBranches[0]
    var former:Dictionary=before.Organizations.filter(func(o):return o.Id==owner)[0]
    var current:Dictionary=after.Organizations.filter(func(o):return o.Id==owner)[0]
    if not check(before.Banners==after.Banners and before.Relationships==after.Relationships and
        former.Members==current.Members and current.Cash==former.Cash+(200 if terms else 0),
        "Lost a contact, member, artifact or payment"):return false
    if stay:
        if not check(link.Split==null and link.FailedIndependence.size()==1 and after.Transactions==before.Transactions and
            (node("split-vote") as Button).disabled,"Refused proposal was accepted or repeatable"):return false
        if not await capture_folio("02-refused.png",node("split-vote")):return false
    elif not check(link.Split.Settlement==terms and link.Split.LocalSupport==2 and link.Split.SettledAmount==200 and
        (link.Split.ObligationId!=null)==debt and link.Split.FormerName==former.Name and current.Name!=former.Name,
        "Wrong obligation, decision or identity"):return false
    if not await reload_career() or not await click("campaign-save-command",true):return false
    if not check(after==read_slot(),"Changed on resume"):return false
    if stay:return true
    if not await click("nav-group",true) or not await click("read-branches",true):return false
    if not await click("split-book-",true,true):return false
    for frame in 7:await process_frame
    var summary:=node("split-terms") as Label
    if not check(summary!=null and "200" in summary.text and (node("split-refusal")!=null)==(terms>0),
        "Missing settlement, spending request or amount"):return false
    var local:String=after.Banners.filter(func(b):return b.OwnerId==owner)[0].Id
    var peer:String=after.Banners.filter(func(b):return b.OwnerId!=owner)[0].Id
    var item:="split-object-"+local.replace("-","")
    if not check(node(item)!=null and node("split-object-"+peer.replace("-",""))==null,"Wrong owner or leaked inventory"):return false
    if not await capture_folio("02-book.png",node("archive-selected-detail")) or not await click("split-origin",true):return false
    for frame in 7:await process_frame
    if not await click(item,true):return false
    for frame in 7:await process_frame
    return check(node("split-origin")==null and node("archive-selected-detail")!=null,"Missing original purchase")
