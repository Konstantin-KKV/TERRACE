extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var invite:=OS.get_cmdline_user_args().has("--invite")
    var owner:String=before.SelectedOrganizationId
    var items:Array=before.CommunityEvents.filter(func(e):return e.OrganizationId==owner and e.Kind==0)
    if not check(before.CurrentDate=="2031-07-10" and items.size()==2 and items[1].Outcome.TraditionHistoryId!=null,
        "Expected two original programmes and a five-year break"):return false
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var note:=node("community-artifact-note") as Label
    if not check(note!=null and choose("Stand story evening","Вечер историй трибуны") in note.text and
        (not russian or "Stand story" not in note.text),"Untranslated programme"):return false
    var quote:=node("community-forecast") as Label
    var phrase:=choose("Two generations","Два поколения") if invite else choose("First gathering after a long break","Первая встреча после долгого перерыва")
    if not check(quote!=null and phrase in quote.text and ("+3" if invite else "+0") in quote.text and
        ("Narin Bulut" in quote.text)==invite,"Expected actual returning readers in the forecast"):return false
    if not await capture_folio("01-forecast.png",quote):return false
    if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    var entries:Array=after.CommunityEvents.filter(func(e):return e.OrganizationId==owner and e.Kind==0)
    if not check(entries.size()==3 and entries.slice(0,2)==items and entries[2].Outcome!=null,"Missing or rewritten programme"):return false
    var meeting:Dictionary=entries[2]
    var held:Dictionary=meeting.Outcome
    var proof:Dictionary=held.Lineage
    if not check(meeting.Cost==35 and held.Participants.size()==(3 if invite else 2) and held.Impact==(8 if invite else 4) and
        proof.Previous.Value==items[1].Outcome.CollectibleId and proof.Stage==(4 if invite else 2) and
        (proof.Successor!=null)==invite and held.TraditionHistoryId==null and
        after.Transactions.filter(func(t):return t.Id==meeting.TransactionId and t.Amount==-35).size()==1,
        "Broken handover, duplicated founding or missing payment"):return false
    if not await click("nav-museum",true) or not await click("museum-tab-register",true):return false
    var line:=node("museum-story-lineage") as Label
    if not check(line!=null and phrase in line.text,"Missing handover in the museum"):return false
    if not await capture_folio("02-result.png",line):return false
    if not await click("museum-previous-programme",true):return false
    for i in 6:await process_frame
    var card:=node("museum-provenance") as Label
    if not check(card!=null and card.get_meta("source_event","")==str(items[1].Id).replace("-","") and
        node("museum-story-lineage")==null,"Previous programme link did not reach the founding event"):return false
    if not await capture_folio("03-founding.png",node("museum-souvenir-accession")):return false
    print("GODOT STORY LINEAGE PASS ",choose("EN","RU")," ",root.size," after=5 readers=",held.Participants.size()," stories=",int(held.Impact)," origin=1 reload=1")
    return true
