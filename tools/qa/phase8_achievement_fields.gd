extends "phase8_platform_route.gd"

func field_book()->bool:
    return await click("nav-culture",true) and await click("read-ranking",true)

func entry_field(field:int,needle:String,old:int)->bool:
    var select:=platform_control("tier-board-kind") as OptionButton
    if not check(select!=null and select.item_count==5,"Missing achievement fields"):return false
    select.select(field)
    select.item_selected.emit(field)
    await process_frame
    await process_frame
    var candidates:=platform_control("tier-board-entries") as ItemList
    var choice:=platform_control("tier-board-choice") as OptionButton
    if not check(candidates!=null and choice!=null and (field==1 or candidates.item_count==1) and
        choice.selected==old,"Other achievements leaked into field "+str(field)):return false
    var evidence:=platform_control("tier-board-evidence") as Label
    return check(evidence!=null and needle in evidence.text and
        (platform_control("tier-board-rows")!=null)==(old!=0),"Wrong evidence or mixed ratings in "+str(field))

func capacity(before:Dictionary)->bool:
    if not await field_book():return false
    if not await entry_field(0,choose("stories","Историй"),5):return false
    if not await entry_field(3,choose("Place","Место"),0):return false
    if not await entry_field(2,"20",0):return false
    var choice:=platform_control("tier-board-choice") as OptionButton
    choice.select(1)
    choice.item_selected.emit(1)
    if not await click("tier-board-save",true):return false
    if not await capture_folio("01-aid.png",platform_control("tier-board")):return false
    var saved:=await read_pointer_save()
    if not check(saved.PlayerTierEntries.size()==3 and saved.PlayerTierEntries[2].Tier==0 and
        saved.PlayerTierEntries[2].TargetId=="event:"+before.CommunityEvents[1].Id and
        saved.CommunityEvents==before.CommunityEvents and saved.Transactions==before.Transactions and
        saved.PlayerTierEntries.slice(0,2)==before.PlayerTierEntries,"Tier changed an outcome"):return false
    if not await reload_career() or not await field_book():return false
    if not await entry_field(2,"20",1):return false
    if not await click("tier-board-source",true):return false
    var link:=platform_control("archive-open-document")
    if not check(link!=null and str(link.get_meta("history_id","")).replace("-","")==str(before.CommunityEvents[1].Outcome.HistoryId).replace("-",""),"Wrong food drive"):return false
    if not await capture_folio("02-receipt.png",link) or not await field_book():return false
    if not await entry_field(4,choose("appearance","показов"),2):return false
    if not await capture_folio("03-art.png",platform_control("tier-board")):return false
    if not await click("tier-board-source",true):return false
    link=platform_control("archive-open-document")
    if not check(link!=null and str(link.get_meta("history_id","")).replace("-","")==str(before.Banners[0].Appearances[0].HistoryId).replace("-",""),"Wrong appearance"):return false
    if not await field_book() or not await entry_field(1,choose("position","место"),0):return false
    if not await click("tier-board-source",true):return false
    if not check(platform_control("season-generic-return-week")!=null,"Missing league table"):return false
    print("GODOT FIELDS PASS ",choose("EN","RU")," fields=5 restored=3 sources=3")
    return await capture("04-league.png")
