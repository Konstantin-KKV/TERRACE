extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if not await click("nav-world",true) or not await click("world-open-rules",true):return false
    var series:Array=before.ClubTransitions[0].AccessReviews
    if "--file" in flags:
        var estimate:=node("access-estimate") as Label
        if not check(estimate!=null and estimate.text.count("%")==2,"Report comparison missing"):return false
        var forecast:=estimate.text
        if not await capture_folio("01-before.png",estimate) or not await click("access-submit",true):return false
        if not check(node("access-estimate")==null and node("access-evidence-receipt")!=null,"Still offers the same report"):return false
        var submitted:=await read_pointer_save()
        if not check(submitted.Transactions==before.Transactions and
            submitted.ClubTransitions[0].AccessReviews[0].Submissions.size()==1,"Bad submission or unexpected charge"):return false
        if not await reload_career() or not check(submitted==await read_pointer_save(),"Changed report after load"):return false
        print("GODOT REVIEW FORECAST PASS ",forecast)
        return true
    var fold:=node("access-register") as FoldableContainer
    if not check(fold!=null,"Missing access history"):return false
    fold.folded=false
    for frame in 6:await process_frame
    var selector:=node("gate-hearing") as OptionButton
    if not check(selector!=null and selector.item_count==series.size(),"Missing earlier reviews"):return false
    if "--regional" in flags:
        var country:=node("gate-country") as Label
        if not check(country!=null and country.text.begins_with(choose("Serbia","Сербия")) and
            not node("gate-live-source").is_visible_in_tree() and node("gate-rule-source").is_visible_in_tree(),
            "Jurisdiction or adoption date changed"):return false
        if not await capture_folio("01-region.png",country):return false
        if not await click("gate-rule-source",true):return false
        for frame in 10:await process_frame
        var doc:=node("archive-open-document")
        if not check(doc!=null and doc.get_meta("history_id","")==series.back().Decision.Record.Value.replace("-",""),
            "Missing regional decision"):return false
        print("GODOT REVIEW REGION PASS ",choose("EN","RU")," 2031")
        return true
    var choices:Array=series.filter(func(h):return h.get("Decision")!=null and h.Decision.Before==5 and h.Decision.Ruling==6)
    if not check(not choices.is_empty(),"No renewal in this saved timeline"):return false
    var decision:Dictionary=choices[0].Decision
    var row:=series.size()-1-series.find(choices[0])
    selector.select(row)
    selector.item_selected.emit(row)
    for frame in 5:await process_frame
    var terms:=node("gate-terms") as Label
    if not check(terms!=null and terms.get_meta("record")==decision.Record.Value.replace("-","") and
        terms.get_meta("effective") and node("gate-earlier-source").is_visible_in_tree(),"Restoration link is missing"):return false
    if not await capture_folio("02-chain.png",terms):return false
    var previous:=flags.has("--earlier")
    var expected:String=decision.Predecessor.Value if previous else decision.Implemented.Value
    if not await click("gate-earlier-source" if previous else "gate-live-source",true):return false
    for frame in 10:await process_frame
    var report:=node("archive-open-document")
    if not check(report!=null and report.get_meta("history_id","")==expected.replace("-",""),"Opened the wrong archived record"):return false
    if not await capture_folio("03-record.png",report) or not check(before==await read_pointer_save(),"Reading the policy changed the world"):return false
    print("GODOT REVIEW HISTORY PASS ",choose("EN","RU")," predecessor=",previous," effective=",decision.EffectiveOn," decisions=",series.size())
    return true
