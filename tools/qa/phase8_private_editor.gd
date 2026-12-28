extends "phase8_platform_route.gd"

func ballot()->bool:
    if node("career-duty-kind")==null or not node("career-duty-kind").is_visible_in_tree():
        if not await click("read-duties",true):return false
    var which:=node("career-duty-kind") as OptionButton
    if not check(which!=null,"Missing list of duties"):return false
    if which.selected!=4:
        which.select(4)
        which.item_selected.emit(4)
        for frame in 6:await process_frame
    return true

func contribution(before:Dictionary)->bool:
    if not await ballot():return false
    var progress:=node("council-print-practice") as Label
    if not check(progress!=null and "2/3" in progress.text and node("council-print-issue")==null,
        "Editing without the third week"):return false
    if not await capture_folio("01-council.png",progress):return false
    if not await click("council-print-shift",true):return false
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    if not check(c.Health==before.PersonalCareer.Health-6 and c.Activities.size()==3 and
        c.Duties==before.PersonalCareer.Duties and c.Duties.back().Ballot.Vote==2 and
        after.Transactions==before.Transactions and after.PolicyDisputes==before.PolicyDisputes and
        node("council-print-shift")==null,"Work affected money or the ballot"):return false
    if not await click("campaign-advance-day",true) or not await ballot():return false
    if not await capture_folio("02-qualified.png",node("council-print-issue")):return false
    if not await click("council-print-issue",true):return false
    var title:=node("career-duty-title") as LineEdit
    var article:=node("career-duty-copy") as TextEdit
    if not check(title!=null and article!=null,"No editing desk"):return false
    title.text=choose("By the pier","У причала")
    title.text_changed.emit(title.text)
    article.text=choose("The last ferry leaves after the match.","Последний паром отходит после матча.")
    article.text_changed.emit()
    await process_frame
    if not await capture_folio("03-copy.png",title):return false
    if not await click("career-duty-print",true):return false
    var saved:=await read_pointer_save()
    var duty:Dictionary=saved.PersonalCareer.Duties.back()
    if not check(saved.FanzineIssues.size()==1 and saved.FanzineIssues[0].Id.Value==duty.Subject and
        saved.FanzineIssues[0].EditorId.Value==c.CharacterId.Value and duty.Kind==1 and
        saved.Transactions.size()==after.Transactions.size()+1 and
        saved.PersonalCareer.Descriptions==c.Descriptions and saved.PolicyDisputes==before.PolicyDisputes and
        saved.CharacterBeliefs==before.CharacterBeliefs,"An issue changed disclosure or bypassed payment"):return false
    print("GODOT PRIVATE EDITOR PASS ",saved.FanzineIssues[0].Copies," ",saved.FanzineIssues[0].Cost)
    return true
