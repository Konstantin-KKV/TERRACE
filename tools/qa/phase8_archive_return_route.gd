extends "phase73_balance_route.gd"

# A real 50-year horizon writes this invitation slot. No forged appointment or attendance.
func contribution(before: Dictionary) -> bool:
    var letter: Dictionary = before.History.filter(func(h):return h.Type == "ArchiveReturnRequested").back()
    var sign := not OS.get_cmdline_user_args().has("--pass")
    var pupil: Dictionary = before.Characters.filter(func(c):return c.Id==letter.RelatedEntityIds[1])[0]
    var caption := choose("For my diary only","Только для моего дневника")
    if not await capture("01-letter.png") or not await click("jump-archive-return",true): return false
    var text := node("archive-return-note") as LineEdit
    var action := node("archive-return-sign") as Button
    var sender := node("archive-return-sender") as Label
    if not check(text!=null and action!=null and sender!=null and pupil.Name in sender.text, "Wrong witness request"): return false
    text.text = ""
    text.text_changed.emit(text.text)
    if not check(action.disabled,"Empty note permitted"): return false
    text.text = caption
    text.text_changed.emit(caption)
    if not await capture_folio("02-claim.png",node("archive-return-desk")): return false
    if not await click("archive-return-sign" if sign else "archive-return-pass",true): return false
    if not await click("campaign-save-command",true) or not await reload_career(): return false
    if not await click("campaign-save-command",true) or not await click("read-membership",true): return false
    var after := read_slot()
    var reply: Array = after.History.filter(func(h):return h.Type in ["ArchiveReturnSigned","ArchiveReturnDeclined"])
    if not check(reply.size()==1 and reply[0].RelatedEntityIds==letter.RelatedEntityIds and
        reply[0].Type==("ArchiveReturnSigned" if sign else "ArchiveReturnDeclined") and
        reply[0].RestrictedTo==([letter.RelatedEntityIds[2]] if sign else []) and
        after.Transactions==before.Transactions and after.Organizations==before.Organizations and
        after.PassportStamps==before.PassportStamps and after.Relationships==before.Relationships and
        after.PersonalCareer.Keepsakes.size()==before.PersonalCareer.Keepsakes.size()+int(sign) and
        after.History.all(func(h):return caption not in h.Description) and node("archive-return-sign")==null and
        node("jump-archive-return")==null,"Wrong time, audience, private note or duplicate invitation"): return false
    if sign:
        var signed_note := node("archive-return-receipt") as Label
        if not check(signed_note!=null and pupil.Name in signed_note.text and caption not in signed_note.text and
            after.PersonalCareer.Keepsakes.back().Caption==caption,"Private note or co-author was lost"): return false
        if not await capture_folio("03-signed.png",signed_note): return false
    elif not check(node("archive-return-receipt")==null and after.PersonalCareer==before.PersonalCareer,
        "An unanswered or declined request gave credit"): return false
    elif not await capture("03-declined.png"): return false
    print("GODOT ARCHIVE RETURN PASS ",choose("EN","RU"), " ",before.CurrentDate, " sign=",sign)
    return true
