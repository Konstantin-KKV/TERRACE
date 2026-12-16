extends "phase73_balance_route.gd"

# Use a *.json letter scenario written through TERRACE_QA_REFERRALS=observe.
# Inherit the isolated profile, source checksum and load checks from phase 7.3.
func contribution(before: Dictionary) -> bool:
    var letter: Dictionary = before.History.filter(func(h): return h.Type == "TeachingReferral").back()
    var topic: String = letter.Description
    var learner: String = letter.RelatedEntityIds[3]
    var sender: Dictionary = before.Characters.filter(func(c): return c.Id == letter.RelatedEntityIds[2])[0]
    var teach := not OS.get_cmdline_user_args().has("--pass")
    var jump := node("jump-teaching-letter") as Button
    if not check(jump != null and sender.Name in jump.text,"Missing personal letter on the journal"): return false
    if not await capture("01-letter.png") or not await click("jump-teaching-letter",true): return false
    var desk := node("contribution-desk")
    var label := node("contribution-contact") as Label
    var button := node("contribution-" + topic) as Button
    if not check(desk != null and label != null and sender.Name in label.text and button != null and
        str(button.get_meta("guest")) == learner and not button.disabled and node("teaching-pass") != null,
        "The sender, topic, learner or reply controls were lost."): return false
    if not await capture_folio("02-project.png",desk): return false
    if not await click("contribution-" + topic if teach else "teaching-pass",true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("campaign-save-command",true) or not await click("read-membership",true): return false
    var after := read_slot()
    var replies: Array = after.History.filter(func(h): return h.Type in ["TeachingReferralDeclined","TeachingReferralAnswered"] and letter.Id in h.RelatedEntityIds)
    if not check(replies.size() == 1 and replies[0].RestrictedTo == [] and
        replies[0].Type == ("TeachingReferralAnswered" if teach else "TeachingReferralDeclined") and
        after.Transactions == before.Transactions and after.Organizations == before.Organizations and
        after.PersonalCareer.Commitments.size() == before.PersonalCareer.Commitments.size() + int(teach) and
        node("teaching-pass") == null and node("jump-teaching-letter") == null,"Unexpected teaching receipt."): return false
    if teach:
        var entry: Dictionary = after.PersonalCareer.Commitments.back()
        if not check(entry.Hours == 2 and entry.Counterpart.Value == learner and
            entry.RecordId.Value in replies[0].RelatedEntityIds,"Two-hour personal lesson not found."): return false
        if not await capture_folio("03-receipt.png",node("contribution-receipt")): return false
    else:
        if not check(after.Characters == before.Characters and after.Memories == before.Memories and
            node("contribution-" + topic) != null,"Passing should preserve voluntary work."): return false
        if not await capture_folio("03-volunteer.png",node("contribution-desk")): return false
    print("GODOT PHASE8 TEACHING PASS ",choose("EN","RU"), " ",before.CurrentDate, " ",topic, " teach=",teach)
    return true
