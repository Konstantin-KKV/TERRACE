extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var keep:=args.has("--keep")
    var ready:=args.has("--restore")
    var past:=args.has("--past")
    var lapse:=args.has("--lapse")
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    if node("readings-bond")==null and not await click("readings-open",true):return false
    var dispute:=args.has("--appeal")
    if dispute:
        var picker:=node("readings-peer") as OptionButton
        var issue:Dictionary=before.TwinEditions.back()
        var name:String=before.Organizations.filter(func(o):return o.Id==issue.Home.Group.Value)[0].Name
        if not check(picker!=null,"Missing other desk"):return false
        for i in picker.item_count:
            if name in picker.get_item_text(i):
                picker.select(i)
                picker.item_selected.emit(i)
                for frame in 6:await process_frame
                break
    var vote:=node("letters-vote")
    if lapse:
        if not check(vote==null and node("letters-filed")==null,"An expired vote still changes consent"):return false
        if not await capture_folio("01-lapse.png",node("readings-bond")):return false
        if not await click("campaign-save-command",true):return false
        return check(read_slot()==before,"A missed hearing terminated the exchange")
    var saved:=before
    if not past:
        var motion:=node("letters-motion") as Label
        if not check(vote!=null and motion!=null and motion.is_visible_in_tree(),"No review date"):return false
        if dispute and not check(choose("Public objections","Возражают открыто") in motion.text,"Missing public reasons"):return false
        if not await capture_folio("01-question.png",motion):return false
        if not await click("letters-vote",true):return false
        for frame in 6:await process_frame
        if not await click("campaign-save-command",true):return false
        saved=read_slot()
        if not check(saved.FormatVersion==297 and saved.Transactions==before.Transactions and
            saved.TwinEditions==before.TwinEditions and saved.LetterVotes.size()==(2 if ready else 1),
            "Vote changed an earlier reading or took money"):return false
    var filed:=node("letters-filed") as Label
    if not check(filed!=null and filed.get_meta("passed")==(not keep),"The majority did not decide the question"):return false
    if not keep and not ready and not past and not check(node("readings-Separate")==null and node("readings-Shared")==null,
        "An ended partnership still sells meetings"):return false
    if not await capture_folio("02-vote.png",filed):return false
    var source:String
    if ready or dispute:
        source=saved.LetterVotes.back().Agenda.Source.Value
        if not await click("letters-proof",true):return false
    elif past:
        source=saved.TwinEditions[0].Agreement.Value
        if not await click("letters-first",true):return false
    else:
        source=saved.History.filter(func(h):return h.Type=="CorrespondenceDecision").back().Id
        if not await click("letters-minutes",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==source.replace("-",""),"Incorrect private minutes"):return false
    if not await capture_folio("03-file.png",node("archive-desk")):return false
    print("GODOT POSTAL DECISION PASS ",source," ",saved.LetterVotes.back().For)
    return true
