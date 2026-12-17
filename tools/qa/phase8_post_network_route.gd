extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var items:Array=before.TwinEditions
    var public_items:=items.filter(func(i):return i.Credit==1 and i.Result==1 and i.get("Origins")!=null)
    print("GODOT POST INPUT ",before.FormatVersion," ",before.CurrentDate," ",items.size()," ",public_items.size())
    if not check((before.FormatVersion==136 or before.FormatVersion==138) and before.CurrentDate=="2031-07-31" and items.size()>=3 and
        public_items.size()>=1 and items.all(func(i):return owner!=i.Home.Group.Value and owner!=i.Guest.Group.Value),
        "Need independent reports from two foreign leagues"):return false
    var last:Dictionary=public_items.back()
    var home:Dictionary=before.Organizations.filter(func(o):return o.Id==last.Home.Group.Value)[0]
    var guest:Dictionary=before.Organizations.filter(func(o):return o.Id==last.Guest.Group.Value)[0]
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    var news:=node("readings-news") as Button
    var credit:=node("readings-byline") as Label
    if not check(news!=null and credit!=null and home.Name in credit.text and guest.Name in credit.text and
        not "SeparateOnly" in credit.text and not node("port-offers").is_visible_in_tree() and
        not node("exchange-national").is_visible_in_tree(),"Incorrect public bulletin or phantom pilot trip"):return false
    var count:=node("readings-total") as Label
    for frame in 4:await process_frame
    if not await capture_folio("01-news.png",node("readings-open")):return false
    if count!=null:print("PRESS COLUMN ",count.get_line_count()," ",count.get_global_rect()," ",news.get_global_rect())
    if not check(count!=null and count.get_line_count()==1 and news.size.y<76 and
        count.get_global_rect().end.x<=news.get_global_rect().position.x+1,
        "Collapsed issue count or oversized reply button"):return false
    if not await click("readings-news",true):return false
    var picker:=node("readings-peer") as OptionButton
    if not check(picker!=null and picker.item_count>10 and guest.Name in picker.get_item_text(picker.selected) and
        node("readings-receipt")==null,"Expected only the name of the published partner"):return false
    if not await capture_folio("02-reply.png",node("readings-open")):return false
    var offer:=node("readings-Separate") as Button
    if not check(offer!=null and not offer.disabled,"Expected an available public correspondent"):return false
    if not await click("readings-Separate",true) or not await click("campaign-save-command",true):return false
    if not await reload_career():return false
    var after:=read_slot()
    if not check(after.TwinEditions.size()==items.size()+1 and after.TwinEditions.slice(0,items.size())==items and
        after.TwinEditions[-1].Home.Group.Value==owner and after.TwinEditions[-1].Guest.Group.Value==guest.Id and
        after.TwinEditions[-1].get("Origins")==null,"Private reply rewrote background letters"):return false
    print("GODOT POST NETWORK PASS ",choose("EN","RU")," ",root.size," years=5 direct=1 private=0 reload=1")
    return true
