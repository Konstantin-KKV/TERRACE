extends "phase8_charter_vote.gd"

func capacity(before:Dictionary)->bool:
    if not await super.capacity(before):return false
    var unchanged:=read_slot()
    var records:=node("archive-records") as ItemList
    var original:=node("archive-original") as FoldableContainer
    var detail:=node("archive-selected-detail") as Label
    if not check(records!=null and original!=null and detail!=null,"Missing archive"):return false
    var seen:=0
    var first:=-1
    for i in records.item_count:
        var row:=records.get_item_text(i)
        if russian and not check(" was admitted to " not in row and " recommended " not in row,"Leaked receipt "+row):return false
        if choose("Admission","Решение о приёме") in row or choose("Recommendation recorded","Поручительство") in row:
            seen+=1
            if first<0:first=i
    if not check(seen==4 and first>=0,"Missing candidacy or admission trail"):return false
    var query:=node("archive-search") as LineEdit
    query.grab_focus()
    for letter in choose("was admitted to","по рекомендации"):
        var key:=InputEventKey.new()
        key.keycode=letter.to_upper().unicode_at(0)
        key.unicode=letter.unicode_at(0)
        key.pressed=true
        root.push_input(key)
        await process_frame
    for tick in 12:await process_frame
    if not check(records.item_count==2,"Localized search found "+str(records.item_count)+" for "+query.text):return false
    if not await capture_folio("05-search.png",query):return false
    var receipt:=str(node("archive-open-document").get_meta("history_id",""))
    var selected:Array=unchanged.History.filter(func(h):return h.Id.replace("-","")==receipt)
    if not check(selected.size()==1 and selected[0].Type=="CandidateAdmitted" and
        "Sofia Volkov" in detail.text and "Mikhail Orlov" in detail.text and "North Stand Collective" in detail.text,
        "Lost applicant, sponsor or historical group "+detail.text):return false
    if russian:
        var printed:=original.get_child(0) as Label
        if not check(original.visible and original.folded and printed.text==selected[0].Description and
            "по рекомендации" in detail.text and " was admitted to " not in detail.text,"Historical body lost or untranslated"):return false
    elif not check(selected[0].Description in detail.text,"English source changed"):return false
    if not await capture_folio("06-receipt.png",detail):return false
    if not await click("campaign-save-command",true) or not check(read_slot()==unchanged,"Reading changed the campaign"):return false
    print("GODOT ADMISSION BODIES PASS ",choose("EN","RU")," sources=4 search=2 unchanged")
    return true
