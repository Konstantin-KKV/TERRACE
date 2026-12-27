extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var vote:Dictionary=before.PolicyDisputes.filter(func(q):return q.OrganizationId==owner and q.PolicyId=="terrace-neutrality")[-1]
    var agreement:=OS.get_cmdline_user_args().has("--agreement")
    var art:=OS.get_cmdline_user_args().has("--edition")
    var compromise:=OS.get_cmdline_user_args().has("--compromise")
    if not await click("nav-group",true) or not await click("read-minutes",true):return false
    if not await click("minutes-record-"+vote.SettledHistoryId.replace("-",""),true):return false
    for frame in 7:await process_frame
    var support:=node("mandate-support") as Label
    var expected:=choose("Leadership agreement","Соглашение о руководстве") if agreement else choose("Members’ ballot","Голосование участников")
    if not check(support!=null and support.is_visible_in_tree() and expected in support.text and
        support.text.ends_with("2" if agreement else "4"),"Ballot method or aggregate missing"):return false
    if not await capture_folio("01-decision.png",node("archive-open-document")) or not await click("mandate-proposal",true):return false
    for frame in 7:await process_frame
    if not check(node("mandate-decision")!=null and node("mandate-proposal")==null,"Did not open the filed motion"):return false
    if not await capture_folio("02-proposal.png",node("archive-open-document")) or not await click("mandate-decision",true):return false
    for frame in 7:await process_frame
    var key:="mandate-partner" if agreement else "mandate-display"
    var actual:=node(key) as Button
    var label:=choose("latest terms","последние условия")
    if art:label=choose("Art reissued","Повторный показ")
    if compromise:label=choose("after a rejected appeal","после отказа")
    if not check(actual!=null and label in actual.text and (agreement or "2" in actual.text),"Wrong consequence"):return false
    if not await click(key,true):return false
    for frame in 8:await process_frame
    var detail:=node("archive-selected-detail") as Label
    if not check(detail!=null and detail.is_visible_in_tree() and detail.text!="" and node("mandate-proposal")==null,
        "Expected the source, not a second copy of the vote"):return false
    if not await capture_folio("03-effect.png",node("archive-open-document")):return false
    if not check(before==await read_pointer_save(),"Reading the archive changed the save"):return false
    if not await reload_career() or not check(before==await read_pointer_save(),"Reload lost the minutes"):return false
    print("GODOT MANDATE TRAIL PASS ",root.size," agreement=",agreement," reissue=",art)
    return true
