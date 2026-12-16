extends "phase73_balance_route.gd"

# Synthetic 2068 opening, saved by the simulation seven days before a second paid match.
func member(learner: String, expected: String, image: String, proof: String) -> bool:
    if not await click("nav-group",true):return false
    var folder := node("group-register") as FoldableContainer
    if not check(folder!=null,"Missing register"):return false
    folder.folded=false
    for frame in 4:await process_frame
    if not await click("group-register-page-1",true):return false
    var file := node("assembly-administration") as FoldableContainer
    if file: file.folded=false
    for frame in 4:await process_frame
    var roster := node("assembly-member-list") as ItemList
    if not check(roster!=null and roster.is_visible_in_tree(),"Missing admitted member list"):return false
    for i in roster.item_count:
        if roster.get_item_metadata(i)!=learner:continue
        roster.select(i)
        roster.item_selected.emit(i)
        for frame in 4:await process_frame
        var record := node("assembly-member-profile") as Label
        if not check(record!=null and expected in record.text and record.is_visible_in_tree(),"Wrong personal progress"):return false
        file.folded=true
        var members := node("group-register-members") as ItemList
        if not check(members!=null and members.is_visible_in_tree(),"Missing portrait register"):return false
        for j in members.item_count:
            if "Veronika Nazarova" not in members.get_item_text(j):continue
            members.select(j)
            members.item_selected.emit(j)
            for frame in 5:await process_frame
            var card := node("member-practice") as Label
            if not check(card!=null and expected in card.text,"Disagreement between the two rosters"):return false
            if not await capture_folio(image,node("group-register-profile")):return false
            if not await click("member-practice-source",true):return false
            for frame in 8:await process_frame
            var paper := node("archive-open-document")
            return check(paper!=null and paper.is_visible_in_tree() and paper.get_meta("history_id","")==proof.replace("-",""),
                "Member opened another apprentice's record")
        return check(false,"Missing native dossier")
    return check(false,"The young member was lost")

func receipt(term: String, progress: String, file: String) -> bool:
    if not await click("cashbook-archive-index",true):return false
    var search := node("archive-search") as LineEdit
    search.text=term
    search.text_changed.emit(term)
    for frame in 8:await process_frame
    var detail := node("archive-selected-detail") as Label
    if not check(detail!=null and detail.is_visible_in_tree() and term in detail.text and progress in detail.text and
        "Veronika Nazarova" in detail.text,"Missing named interest, pair of matches or progress"):return false
    return await capture_folio(file,node("archive-desk"))

func capacity(before: Dictionary) -> bool:
    var owner: String=before.SelectedOrganizationId
    var choices: Array=before.History.filter(func(h):return h.Type=="ApprenticeInterest" and h.RestrictedTo==[owner])
    if not check(choices.size()==1 and before.FormatVersion>=90,"Missing private choice"):return false
    var visitor: String=choices[0].RelatedEntityIds[1]
    var travel: bool=choices[0].Description=="Logistics"
    var interest:=1.0 if travel else 0.0
    var lesson:=0.0 if travel else 3.0
    var old: Array=before.Characters.filter(func(c):return c.Id==visitor)[0].Skills
    print("Stored skills ",old," · ",choices[0].Description)
    if not check(lesson in old and not interest in old,"A preference already awarded the skill"):return false
    if not await member(visitor,"1 / 2","01-student.png",choices[0].Id):return false
    if not await receipt(choose("Apprentice choice","Выбор ученика"),"1 / 2","02-request.png"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    var earned:=read_slot()
    if not await reload_career() or not await click("campaign-save-command",true):return false
    var restored:=read_slot()
    var progress: Array=restored.History.filter(func(h):return h.Type=="ApprenticePractice" and h.RestrictedTo==[owner])
    var skills: Array=restored.Characters.filter(func(c):return c.Id==visitor)[0].Skills
    var stamps: Array=restored.PassportStamps.filter(func(s):return s.CharacterId==visitor)
    if not check(earned==restored and progress.size()==1 and interest in skills and lesson in skills and
        progress[0].RelatedEntityIds.slice(0,5)==choices[0].RelatedEntityIds and stamps.size()==2 and
        stamps[0].HistoryId==progress[0].RelatedEntityIds[5] and stamps[1].HistoryId==progress[0].RelatedEntityIds[6],
        "Practice not tied to original admission and both attendances"):return false
    if not await member(visitor,"2 / 2","03-result.png",progress[0].Id):return false
    if not await receipt(choose("Independent practice","Своя практика"),"Red Stars","04-evidence.png"):return false
    print("GODOT ROLE PASS ",choose("EN","RU")," ",root.size," away=",travel," visits=2 original=",int(lesson)," new=",int(interest))
    return true
