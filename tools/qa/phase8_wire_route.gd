extends "career_path_route.gd"

func wire_id(value: Variant) -> String:
    if value is Dictionary: value = value.get("Value", "")
    return str(value).replace("-", "").to_lower()

func open_paper() -> bool:
    return await click("nav-records", true) and await click("read-newspaper", true)

func wire_pick(id: String, index: int, count: int) -> bool:
    var picker := node(id) as OptionButton
    if not check(picker != null and picker.is_visible_in_tree() and picker.item_count == count
        and not picker.get_item_text(index).is_empty(), "Missing publication choice " + id + " " + str(index)): return false
    if picker.selected == index: return true
    picker.grab_focus()
    for i in 3: await process_frame
    await step(KEY_SPACE)
    var menu := picker.get_popup()
    if not check(menu.visible, "Cannot open " + id): return false
    for i in count + 1:
        if menu.get_focused_item() == index: break
        await step(KEY_DOWN if menu.get_focused_item() < index else KEY_UP)
    if not check(menu.get_focused_item() == index, "Wrong focused edition"): return false
    await step(KEY_ENTER)
    for i in 6: await process_frame
    var current := node(id) as OptionButton
    return check(current != null and current.selected == index, "Selection reset on " + id)

func advance_press(weeks: int) -> bool:
    if not await click("nav-overview", true): return false
    for i in weeks:
        if not await click("campaign-advance-week", true): return false
        for frame in 5: await process_frame
    return true

func wire_receipts(state: Dictionary, count: int) -> bool:
    var issues: Array = state.Wire.Issues
    if not check(issues.size() == count * 5, "Wrong number of monthly editions " + str(issues.size())): return false
    for scope in 5:
        for i in count:
            var match_issue: Array = issues.filter(func(e): return e.Scope == scope and e.Number == i+1)
            if not check(match_issue.size() == 1, "Missing or duplicate monthly paper for scope " + str(scope)): return false
            var issue: Dictionary = match_issue[0]
            var month := "2026-07-" if i == 0 else "2026-08-"
            var expected := "2026-08-01" if i == 0 else "2026-09-01"
            var sources: Array = state.History.filter(func(h): return wire_id(h.Id) == wire_id(issue.Source))
            if not check(issue.Published == expected and issue.Readers > 0 and issue.Budget >= 0
                and sources.size() == 1 and sources[0].Date.begins_with(month)
                and sources[0].get("RestrictedTo") == null, "Private, future or missing source on " + expected): return false
            if issue.get("Fixture") != null:
                var games: Array = state.Fixtures.filter(func(f): return wire_id(f.Id) == wire_id(issue.Fixture))
                if not check(sources[0].Type == "FixtureResult" and games.size() == 1 and games[0].Result != null
                    and games[0].Id in sources[0].RelatedEntityIds and games[0].Date == sources[0].Date,
                    "Edition did not identify an actual completed match"): return false
            elif not check(sources[0].Type == "CommunityEventResolved", "Unverified local source"): return false
    return true

func wire_headline() -> String:
    var report := node("wire-report") as Label
    if report == null or not report.is_visible_in_tree() or report.text.strip_edges().is_empty(): return ""
    return str(report.get_meta("source", ""))

func run() -> void:
    var profile := "terrace-wire-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == profile and not FileAccess.file_exists(save_path),
        "Unsafe press slot"): return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn") == OK, "Missing start scene"): return
    await scene_changed
    await process_frame
    if not await click(choose("New campaign", "Новая кампания")): return
    var base := await read_pointer_save()
    if not check(base.CurrentDate == "2026-07-01" and base.get("Wire") == null, "Expected an opt-in service"): return
    if not await open_paper() or not await capture_folio("01-start.png", node("wire-start")): return
    if not await click("wire-start", true): return
    var opened := await read_pointer_save()
    if not check(opened.FormatVersion == 179 and opened.Wire.Started == base.CurrentDate and opened.Wire.Issues == []
        and opened.Transactions == base.Transactions and opened.CurrentDate == base.CurrentDate,
        "Enabling the press backfilled news, advanced time or charged the player"): return

    # No visits to the newspaper between publication dates.
    if not await advance_press(5): return
    var august := await read_pointer_save()
    if not check(august.CurrentDate == "2026-08-05", "Wrong August date") or not wire_receipts(august, 1): return
    if not await open_paper(): return
    var outlets := []
    var opinions := {}
    var matched := []
    var digest := node("wire-digest") as OptionButton
    var front := node("read-newspaper") as Button
    if not check(digest != null and digest.item_count == 5 and front.text.ends_with("5"),
        "Missing new issues in feed or front page"): return
    for scope in 5:
        if not await wire_pick("wire-scope", scope, 5): return
        var issue: Dictionary = august.Wire.Issues.filter(func(e): return e.Scope == scope)[0]
        var title := (node("wire-scope") as OptionButton).get_item_text(scope)
        if not check(not title in outlets and wire_headline() == wire_id(issue.Source),
            "Wrong headline or repeated outlet " + title): return
        outlets.append(title)
        var report := (node("wire-report") as Label).text.replace("–","-").replace("−","-").replace("—","-")
        var opinion := (node("wire-opinion") as Label).text
        if not check(opinion.begins_with(choose("OPINION","МНЕНИЕ")) and opinion.length() > 25,
            "Missing interpretation label"): return
        if issue.get("Fixture") != null:
            var result: Dictionary = august.Fixtures.filter(func(f): return wire_id(f.Id) == wire_id(issue.Fixture))[0].Result
            var score := "%d-%d" % [result.HomeGoals,result.AwayGoals]
            if not check(score in report,"Score missing from actual headline "+report): return
        var headline := wire_headline()
        if opinions.has(headline):
            matched = [scope,opinions[headline][2],headline]
            if not check(opinions[headline][0] == report and opinions[headline][1] != opinion,
                "Same event should have the same facts and a different interpretation"): return
        opinions[headline] = [report,opinion,scope]
        if not await capture_folio("02-scope-" + str(scope) + ".png", node("wire-scope")): return
    if not await wire_pick("wire-scope", 3, 5): return
    if not check(matched.size()==3, "No shared result for editorial comparison"): return
    var old_headline := wire_headline()
    var old_text := (node("wire-report") as Label).text
    var follow := node("wire-follow") as CheckButton
    if not check(follow != null and follow.is_visible_in_tree() and follow.button_pressed,
        "Expected an active subscription"): return
    if not await click("wire-follow", true): return
    digest = node("wire-digest") as OptionButton
    if not check(digest != null and digest.item_count == 4, "Feed did not refresh on unsubscribe"): return
    if not check(front.text.ends_with("4") and outlets[3] not in front.tooltip_text, "Wrong subscription notice"):return
    for i in digest.item_count:
        if not check(outlets[3].get_slice("/",0).strip_edges() not in digest.get_item_text(i), "Unfollowed club still in the feed"): return
    if not await click("wire-follow", true) or not check(front.text.ends_with("5") and outlets[3] in front.tooltip_text,
        "Resubscribe did not restore the title"):return
    if not await click("wire-follow", true):return
    var muted := await read_pointer_save()
    if not check(muted.Wire.Muted.size()==1 and muted.Wire.Muted[0]==3, "Wrong saved mute " + str(muted.Wire.Muted)):return
    if not check(muted.Wire.Issues == august.Wire.Issues, "Mute affected publication"):return
    if not check(muted.Transactions == august.Transactions,"Subscribing changed the books"): return
    if not await advance_press(4): return
    var september := await read_pointer_save()
    if not check(september.CurrentDate == "2026-09-02" and september.Wire.Muted == muted.Wire.Muted and
        september.Wire.Issues.filter(func(e): return e.Number == 1) == august.Wire.Issues,
        "August archives changed or the subscription reset") or not wire_receipts(september, 2): return

    if not await reload_career() or not await open_paper(): return
    if not await wire_pick("wire-scope", 3, 5): return
    follow = node("wire-follow") as CheckButton
    if not check(follow != null and not follow.button_pressed, "Club mute lost on reload"): return
    digest = node("wire-digest") as OptionButton
    if not check((node("read-newspaper") as Button).text.ends_with("4"), "Notice lost on reload"):return
    if not check(digest.item_count == 4 and await wire_pick("wire-digest",1,4) and await click("wire-read",true)
        and (node("wire-scope") as OptionButton).selected == 1, "Followed edition did not open"):return
    if not await wire_pick("wire-scope", 3, 5):return
    var second: Dictionary = september.Wire.Issues.filter(func(e): return e.Scope == 3 and e.Number == 2)[0]
    var latest := wire_id(second.Source)
    if not check(latest != old_headline, "Repeated last month's source"): return
    var older := -1
    for index in 2:
        if not await wire_pick("wire-issue", index, 2): return
        if wire_headline() == old_headline: older = index
        elif not check(wire_headline() == latest, "Missing September edition"): return
    if not check(older >= 0, "Historical edition not accessible"): return
    if not await wire_pick("wire-issue", 1-older, 2) or not check(wire_headline() == latest,
        "Muted publication stopped publishing"): return
    if not await capture_folio("03-september.png", node("wire-scope")): return
    if not await wire_pick("wire-issue", older, 2): return
    if not check(wire_headline() == old_headline and (node("wire-report") as Label).text == old_text,
        "Opening a dated issue rewrote its report"): return
    if not await capture_folio("04-august.png", node("wire-scope")):return
    if not await wire_pick("wire-scope",matched[0],5) or not await wire_pick("wire-issue",older,2):return
    var first_opinion := (node("wire-opinion") as Label).text
    var first_report := (node("wire-report") as Label).text
    var other := "wire-compare-"+str(matched[1])
    var related := node(other) as Button
    var rail := node("news-cuttings")
    if not check(related != null and rail != null and rail.is_ancestor_of(related)
        and related.get_meta("source","")==matched[2], "No parallel dated edition"):return
    if not await capture_folio("04-parallel.png",node("wire-scope")):return
    if not await click(other,true):return
    if not check((node("wire-scope") as OptionButton).selected == matched[1] and
        (node("wire-issue") as OptionButton).selected==older and wire_headline()==matched[2] and
        (node("wire-report") as Label).text==first_report and (node("wire-opinion") as Label).text!=first_opinion
        and root.gui_get_focus_owner()==node("wire-scope"),"Comparison changed source, month or lost keyboard focus"):return
    if not await click("wire-compare-"+str(matched[0]),true) or not check(
        (node("wire-opinion") as Label).text==first_opinion and await read_pointer_save()==september,
        "Comparison round trip changed the issue or campaign"):return
    if not await wire_pick("wire-scope",3,5) or not await wire_pick("wire-issue",older,2):return
    if not await click("wire-source", true): return
    var record := node("archive-open-document")
    if not check(record != null and record.is_visible_in_tree() and record.get_meta("history_id", "") == old_headline,
        "Archive opened the latest event instead of the selected source"): return
    if not await capture_folio("05-source.png", record): return
    if not check(await read_pointer_save() == september, "Reading historical press mutated the campaign"): return
    # All five desks have stopped for the winter. The archive is still browsable.
    if not await advance_press(19) or not await open_paper():return
    if not check((node("read-newspaper") as Button).text == choose("Terrace paper","Газета трибуны")
        and (node("wire-digest") as OptionButton).item_count == 4,
        "Stale front-page notice in the winter break or unavailable older issues"):return
    if not await capture_folio("06-break.png",node("wire-digest")):return
    print("GODOT WIRE PASS ", choose("EN", "RU"), " ", root.size, " outlets=5 issues=10 muted=3 old=",old_headline," latest=",latest)
    root.close_requested.emit()
