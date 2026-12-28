extends "phase8_rival_column.gd"

func capacity(before:Dictionary)->bool:
    var file:Dictionary=before.StandDebates[0]
    var owner:String=before.SelectedOrganizationId
    var peer:String=file.Other.Value
    var mode:String=Array(OS.get_cmdline_user_args()).filter(func(s):return s.begins_with("--mode="))[0].get_slice("=",1)
    var replacement:=mode in ["opposed","witnesses"]
    var disagreed:=mode in ["opposed","trusted"]
    var refused:=mode=="private"
    var cup:=mode=="cup"
    if not await open_letters(peer):return false
    var editor:=platform_control("programme-editors") as Label
    var line:=platform_control("programme-Accept") as Button
    var title:=platform_control("programme-result") as Button
    if not check(editor!=null and line!=null and platform_control("programme-Sport")!=null and title!=null,"Missing distinct desk decisions"):return false
    if not check((choose("Different public","Разные публичные") in editor.text)==disagreed and
        (choose("other two witnesses","другим очевидцам") in line.text)==(replacement or cup) and
        (choose("Record the refusal","Принять отказ") in line.text)==refused,"Wrong response or private view disclosed"):return false
    if not await capture_folio("01-editors.png",editor) or not await click("programme-Sport" if cup else "programme-Accept",true):return false
    var saved:=await read_pointer_save()
    var decision:Dictionary=saved.StandDebates[0].Entries[1]
    if not check(saved.Transactions.size()==before.Transactions.size()+int(cup) and
        saved.CharacterBeliefs==before.CharacterBeliefs and saved.Relationships==before.Relationships,"Unexpected charge or private changes"):return false
    if replacement and not check(decision.People.all(func(p):return not p in file.Entries[0].People),"Refusing editors signed"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    var end:=await read_pointer_save()
    var entry:Dictionary=end.StandDebates[0].Entries.back()
    var outcome:Dictionary=end.History.filter(func(r):return r.Id==entry.Record.Value)[0]
    if replacement and not check(saved.FormatVersion==285 and decision.NamedOnly and
        entry.People==decision.People,"Declined witnesses incorrectly received authorship"):return false
    var expected:="Played" if cup else "Refused" if refused else "JointReport"
    if not check(expected in outcome.Description and outcome.RestrictedTo==[owner,peer] and
        end.StandDebates[0].Entries[1]==decision,"Unexpected outcome, audience or signatories"):return false
    if not await reload_career() or not await open_letters(peer):return false
    if not await capture_folio("02-outcome.png",node("programme-title")) or not await click("programme-paper",true):return false
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and paper.get_meta("history_id","")==str(outcome.Id).replace("-",""),"Wrong report"):return false
    print("EDITORS ",mode," ",expected)
    return await capture_folio("03-paper.png",paper)
