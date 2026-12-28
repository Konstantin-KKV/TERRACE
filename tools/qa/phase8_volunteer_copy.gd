extends "phase8_platform_route.gd"

func capacity(before:Dictionary)->bool:
    var job:Dictionary=before.GoodsRuns[0]
    var drive:Dictionary=before.CommunityEvents[0]
    var serial:String=job.Lots[0].Items[0]
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var names:=platform_control("drive-recipient") as OptionButton
    var stock:=platform_control("drive-copy") as OptionButton
    if not check(names!=null and names.item_count==drive.Outcome.Participants.size() and
        names.item_count==4 and stock!=null and stock.item_count==1 and
        stock.text.contains(serial.left(8).to_upper()),"Incorrect stock or volunteer list"):return false
    names.select(1)
    names.item_selected.emit(1)
    for frame in 5:await process_frame
    var give:=platform_control("drive-give") as Button
    var who:=names.text
    if not check(who.contains("Marina") and give!=null and give.text.contains(who) and give.size.x>150,
        "Invalid handover target "+who):return false
    if not await capture_folio("01-offer.png",give) or not await click("drive-give",true):return false
    var given:=await read_pointer_save()
    var run:Dictionary=given.GoodsRuns[0]
    if not check(given.FormatVersion==260 and given.Transactions==before.Transactions and
        given.RestrictedFunds==before.RestrictedFunds and given.CommunityEvents==before.CommunityEvents and
        run.Returned==job.Returned and run.Returned.Sold==1 and run.Thanks.Item==serial and
        run.Thanks.Drive.Value==drive.Id and run.Thanks.Recipient.Value==drive.Outcome.Participants[1],
        "Transfer changed prior sale, ownership or funds"):return false
    if not await reload_career() or not await click("nav-culture",true) or not await click("read-programme",true):return false
    var paper:=platform_control("drive-given") as Label
    if not check(paper!=null and paper.text.contains(who) and platform_control("drive-give")==null and
        platform_control("drive-shop")!=null,"Missing credit or repeated offer"):return false
    if not await capture_folio("02-receipt.png",paper) or not await click("drive-transfer",true):return false
    for frame in 12:await process_frame
    var found:=false
    for c in current_scene.find_children("*","Label",true,false):
        if c.is_visible_in_tree() and c.text.contains(who) and c.text.contains(serial.left(8).to_upper()):found=true
    if not check(found,"Archive lost the signed receipt"):return false
    if not await capture("03-archive.png"):return false
    print("GODOT VOLUNTEER HANDOVER ",who," ",serial," retail ",run.Returned.Net)
    return true

func contribution(before:Dictionary)->bool:
    var gift:Dictionary=before.GoodsRuns[0].Thanks
    if not check(gift.Recipient.Value==before.PersonalCareer.CharacterId.Value,"Wrong owner"):return false
    if not await click("goods-counter",true):return false
    var desk:=current_scene.find_child("goods-desk",true,false) as Window
    if not check(desk!=null and desk.visible,"Missing counter"):return false
    var label:=desk.find_child("goods-items",true,false) as Label
    var offer:=desk.find_child("goods-review",true,false) as Button
    if not check(label!=null and label.is_visible_in_tree() and label.text.contains("Marina") and
        label.text.contains(str(gift.Item).left(8).to_upper()) and label.text.contains(choose("volunteer gift","за помощь"))
        and offer!=null and not offer.visible,"Incorrect custody or repeated sale"):return false
    if not await capture("01-owner.png"):return false
    desk.close_requested.emit()
    for frame in 6:await process_frame
    var after:=await read_pointer_save()
    if not check(after.GoodsRuns==before.GoodsRuns and after.PersonalCareer==before.PersonalCareer and
        after.Transactions==before.Transactions,"Counter charged or changed ownership"):return false
    print("GODOT VOLUNTEER OWNER ",gift.Item)
    return true
