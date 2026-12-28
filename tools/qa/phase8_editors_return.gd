extends "phase8_coast_reply.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var same:bool="--matching" in flags
    var expected:=1 if same else (2 if "--different" in flags else 0)
    if not await coast() or not check(node("coast-letters").get_meta("friends"),"Two exchanges did not establish a bond"):return false
    if not await click("coast-letters",true):return false
    var source:=node("readings-return") as Label
    if not check(source!=null and source.get_meta("accord",-1)==expected and
        (node("readings-Shared")!=null)==same and node("readings-Separate")!=null and
        node("readings-early")==null,"Rule and delivery options disagree"):return false
    if not await capture_folio("01-invitation.png",source):return false
    if not await click("readings-pair-origin",true):return false
    var record:String=before.TwinEditions[0].Receipt.Value
    if not check(node("archive-open-document")!=null and node("archive-open-document").get_meta("history_id","")==record.replace("-",""),
        "Earlier issue link lost the original exchange"):return false
    if not await capture_folio("02-first.png",node("archive-open-document")):return false
    if not await coast() or not await click("coast-letters",true):return false
    if not check(before==await read_pointer_save(),"Inspecting past issues changed the campaign"):return false
    if "--wait" in flags:
        for i in 2:
            if not await click("campaign-advance-week",true):return false
        if not await coast() or not await click("coast-letters",true):return false
        var control:=await read_pointer_save()
        if not check(node("readings-return")==null and node("readings-Separate")!=null and
            control.TwinEditions==before.TwinEditions,"Waiting booked an issue or lost the regular date"):return false
        if not await capture_folio("03-waited.png",node("readings-price")):return false
        print("GODOT RETURN WAIT PASS ",choose("EN","RU")," issues=2 standard=true")
        return true
    if not await click("readings-Shared" if same else "readings-Separate",true):return false
    var paid:=await read_pointer_save()
    var issue:Dictionary=paid.TwinEditions.back()
    if not check(paid.FormatVersion==305 and paid.TwinEditions.size()==3 and issue.Return.Earlier.Value==record
        and issue.Return.Accord==expected and issue.Credit==int(same) and issue.Result==0 and
        paid.Transactions.size()==before.Transactions.size()+2 and paid.Transactions[-2].Amount==-35 and
        paid.Transactions[-1].Amount==-35 and paid.Transactions[-2].Source!=paid.Transactions[-1].Source and
        node("readings-return")==null and node("readings-Separate")==null,"Wrong proof, credit, price or repeat offer"):return false
    if not await capture_folio("03-payment.png",node("readings-receipt")):return false
    if not await reload_career() or not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await coast() or not await click("coast-letters",true):return false
    var after:=await read_pointer_save()
    var final:Dictionary=after.TwinEditions.back()
    if not check(final.Result==1 and final.Return==issue.Return and after.TwinEditions.size()==3 and
        after.InternationalPrograms==before.InternationalPrograms and after.CoastAgreements==before.CoastAgreements and
        choose("Returning editors","Знакомые редакторы") in node("readings-receipt").text,"Lost policy record or changed travel"):return false
    if not await capture_folio("04-delivered.png",node("readings-receipt")):return false
    if not await click("readings-contacts",true):return false
    if not await capture("05-exchanges.png"):return false
    if not await click("read-dossier",true):return false
    var folder:=node("dossier-chronology") as FoldableContainer
    if not check(folder!=null,"Missing history tab"):return false
    folder.folded=false
    for frame in 6:await process_frame
    var history:=node("relationship-timeline") as ItemList
    var proof:=node("relationship-history-source") as Button
    var label:=choose("Rules on appeals matched","Правила об обращениях совпали") if same else (
        choose("Different rules on appeals","Разные правила об обращениях") if expected==2 else
        choose("No common rule on appeals","Нет общего решения об обращениях"))
    var count:=0
    for i in history.item_count:
        if label in history.get_item_text(i):
            history.select(i)
            history.item_selected.emit(i)
            count+=1
    if not check(count==1 and proof.visible and proof.get_meta("source","")==str(final.Receipt.Value).replace("-",""),
        "Missing or duplicated delivery in relationship history"):return false
    if not await capture_folio("06-agreement.png",proof):return false
    if not check(after==await read_pointer_save(),"The dossier counted a fourth meeting"):return false
    print("GODOT RETURN EDITORS PASS ",choose("EN","RU")," accord=",expected," shared=",int(same)," paid=35+35 reload=2")
    return true
