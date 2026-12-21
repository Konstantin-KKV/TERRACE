extends "phase8_welcome_route.gd"

# A group arrival, a volunteer entering alone, and a late move to the gallery
# all use the same paid fixture. The two stamps may cite the same plan record.
func personal_review(_separate: bool, _volunteer: bool) -> bool:
    return true

func contribution(before: Dictionary) -> bool:
    var volunteer := OS.get_cmdline_user_args().has("--volunteer")
    var separate := OS.get_cmdline_user_args().has("--separate")
    var holder: String = before.PersonalCareer.CharacterId.Value
    var group: String = before.SelectedOrganizationId
    var ticket: Dictionary = before.PersonalCareer.Trips[0]
    var game: String = ticket.FixtureId.Value
    var plans: Array = before.MatchdayPlans.filter(func(p): return p.FixtureId == game and p.OrganizationId == group)
    if not check(before.FormatVersion == 16 and before.CurrentDate == "2026-07-05" and
        not (volunteer and separate) and plans.size() == 1 and plans[0].Outcome == null and
        ticket.Cost == 22 and ticket.Result == null and ticket.get("Interval") == null and
        before.Relationships.is_empty(), "Expected an unplayed home plan and a paid private ticket"): return false
    if not await click("post-" + game, true): return false
    if volunteer and not await click("welcome-join", true): return false
    var invite := platform_control("interval-invite") as Button
    if not check(invite != null and not invite.disabled and invite.size.x >= 120 and invite.size.y <= 80,
        "Missing or collapsed half-time invitation"): return false
    if not await capture_folio("01-terms.png", platform_control("interval-terms")): return false
    if not await click("interval-invite", true): return false
    if separate and not await click("end-mine-gallery", true): return false
    var held := await read_pointer_save()
    var pending: Dictionary = held.PersonalCareer.Trips[0]
    var meeting: Dictionary = pending.Interval
    var peer: String = meeting.Peer.Value
    var ids := [holder, peer, ticket.Id.Value, game]
    var invitations: Array = held.History.filter(func(h): return h.Type == "IntervalInvited")
    if not check(held.FormatVersion == 163 and held.Transactions == before.Transactions and
        held.MatchdayPlans == before.MatchdayPlans and held.PassportStamps == before.PassportStamps and
        held.Relationships == before.Relationships and pending.Result == null and
        (pending.get("Welcome") != null) == volunteer and (pending.get("Place") != null) == separate and
        meeting.Invited == before.CurrentDate and meeting.MatchDay == "2026-07-10" and meeting.get("End") == null and
        peer != holder and meeting.Group.Value == group and meeting.Plan.Value == plans[0].Id and
        invitations.size() == 1 and invitations[0].RestrictedTo == [] and
        invitations[0].RelatedEntityIds.slice(0, 4) == ids and
        not held.History.any(func(h): return h.Type == "IntervalClosed"),
        "Invitation changed the fare, crew, attendance or relationship before the match"): return false
    if not await reload_career() or not await click("post-" + game, true): return false
    if not check(platform_control("interval-invite") == null and platform_control("interval-booked") != null,
        "The invitation vanished or can be repeated after loading"): return false
    if not await capture_folio("02-booked.png", platform_control("interval-booked")): return false
    if not await click("campaign-advance-week", true): return false
    var end := await read_pointer_save()
    var actual: Dictionary = end.PersonalCareer.Trips[0]
    var result: Dictionary = actual.Interval.End
    var closed: Array = end.History.filter(func(h): return h.Type == "IntervalClosed")
    var own: Array = end.PassportStamps.filter(func(t): return t.FixtureId == game and t.CharacterId == holder)
    var other: Array = end.PassportStamps.filter(func(t): return t.FixtureId == game and t.CharacterId == peer)
    var party: Array = end.MatchdayPlans.filter(func(p): return p.Id == meeting.Plan.Value)
    var independent := volunteer or separate
    var count := 2 if independent else 3
    if not check(end.CurrentDate == "2026-07-12" and actual.Id == ticket.Id and
        actual.Result == (0 if independent else 1) and (not volunteer or actual.Welcome.End.Result == 6) and
        party.size() == 1 and party[0].Outcome.AttendeeIds.size() == count and
        party[0].Outcome.AttendeeIds.has(peer) and party[0].Outcome.AttendeeIds.has(holder) != independent and
        own.size() == 1 and other.size() == 1 and other[0].PlanId == meeting.Plan.Value and
        own[0].get("PersonalTripId") == (ticket.Id.Value if independent else null) and
        result.HolderStamp.Value == own[0].HistoryId and result.PeerStamp.Value == other[0].HistoryId,
        "Settlement was not tied to the two actual attendees"): return false
    if not check(result.Day == meeting.MatchDay and result.Result == int(separate) and
        end.History.filter(func(h): return h.Type == "IntervalInvited") == invitations and
        closed.size() == 1 and closed[0].Date == meeting.MatchDay and closed[0].RestrictedTo == [] and
        closed[0].RelatedEntityIds.slice(0, 4) == ids, "Wrong half-time outcome, privacy or date"): return false
    var forward: Array = end.Relationships.filter(func(r): return r.From == holder and r.To == peer)
    var reverse: Array = end.Relationships.filter(func(r): return r.From == peer and r.To == holder)
    if not check(reverse.is_empty() and (forward.is_empty() if separate else
        forward.size() == 1 and forward[0].Affinity == 2),
        "The connection was not directional or a missed meeting earned affinity"): return false
    var fares: Array = end.Transactions.filter(func(t): return t.Source == holder and t.Category == "Personal: Home ticket")
    if not check(fares.size() == 1 and fares[0].Id == ticket.TransactionId and fares[0].Amount == -ticket.Cost,
        "Invitation duplicated or replaced the admission payment"): return false
    if not await reload_career() or not await click("read-career-path", true): return false
    if not await click("career-path-Matches", true) or not await welcome_entry(closed[0].Id): return false
    var outcome := platform_control("interval-outcome") as Label
    if not check(outcome != null and not outcome.text.strip_edges().is_empty(), "Missing interval receipt"): return false
    if not await capture_folio("03-outcome.png", outcome): return false
    if not await personal_review(separate,volunteer): return false
    if platform_control("contact-timeline") != null:
        if not await click("contact-timeline", true): return false
        var heading := platform_control("contact-heading") as Label
        var names: Array = end.Characters.filter(func(c): return c.Id == peer)
        if not check(names.size() == 1 and heading != null and names[0].Name in heading.text and
            current_record() == closed[0].Id, "Timeline selected another supporter or match"): return false
        if not await capture_folio("04-history.png", heading): return false
        if not await click("contact-timeline", true) or not await click("career-path-Matches", true): return false
    else:
        if not await welcome_entry(invitations[0].Id): return false
        if not await capture_folio("04-history.png", platform_control("career-path-detail")): return false
    if not await welcome_entry(actual.OutcomeId.Value) or not await click("career-source-travel-book", true): return false
    if not await capture_folio("05-stamp.png", platform_control("career-passport-stamp-0")): return false
    var restored := await read_pointer_save()
    if not check(restored.PersonalCareer.Trips == end.PersonalCareer.Trips and restored.History == end.History and
        restored.Relationships == end.Relationships and restored.PassportStamps == end.PassportStamps and
        restored.Transactions == end.Transactions and restored.MatchdayPlans == end.MatchdayPlans,
        "Reload or journal navigation repeated the meeting, payment or affinity change"): return false
    print("GODOT INTERVAL PASS ", choose("EN", "RU"), " ", root.size, " volunteer=", int(volunteer),
        " met=", int(not separate), " group=", count, " reload=2")
    return true
