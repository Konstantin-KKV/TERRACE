extends "phase8_interval_route.gd"

func contribution(before: Dictionary) -> bool:
    if not await super.contribution(before): return false
    var volunteer := OS.get_cmdline_user_args().has("--volunteer")
    var separate := OS.get_cmdline_user_args().has("--separate")
    var kind := "Welcome" if volunteer else ("Display" if separate else "Interval")
    var receipt := "WelcomeDeskClosed" if volunteer else ("ChoreographyOutcome" if separate else "IntervalClosed")
    var settled := await read_pointer_save()
    var who: String = settled.PersonalCareer.CharacterId.Value
    var game: String = settled.PersonalCareer.Trips[0].FixtureId.Value
    var stamps: Array = settled.PassportStamps.filter(func(t): return t.FixtureId == game and t.CharacterId == who)
    var events: Array = settled.History.filter(func(h): return game in h.RelatedEntityIds and h.Type == receipt)
    var scores: Array = settled.History.filter(func(h): return game in h.RelatedEntityIds and h.Type == "FixtureResult")
    if not check(events.size() == 1 and scores.size() == 1 and stamps.size() == 1, "Missing match memory evidence"): return false
    if not await click("read-travel-book", true): return false
    var pages := platform_control("passport-keepsakes") as FoldableContainer
    if not check(pages != null, "Missing scrapbook"): return false
    pages.folded = false
    for i in 4: await process_frame
    var menu := platform_control("passport-moment") as OptionButton
    if not check(menu != null and menu.selected == 0, "A moment was imposed or choices were missing"): return false
    var chosen := -1
    for i in range(1,menu.item_count):
        if separate and not check(menu.get_item_metadata(i) != "Interval", "Missed conversation offered as a memory"): return false
        if menu.get_item_metadata(i) == kind: chosen = i
    if not check(chosen > 0, "Missing " + kind + " moment"): return false
    menu.select(chosen)
    menu.item_selected.emit(chosen)
    var caption := platform_control("passport-scrapbook-caption") as LineEdit
    var line := choose("Our first evening under this roof.", "Первый вечер под этой крышей.")
    caption.text = line
    caption.text_changed.emit(line)
    if not check(menu.selected == chosen, "Typing dropped the selected source"): return false
    if not await capture_folio("06-moment.png",menu): return false
    if not await click("passport-scrapbook-file",true): return false
    var saved := await read_pointer_save()
    var sheets: Array = saved.PersonalCareer.Keepsakes
    var marks: Array = saved.History.filter(func(h): return h.Type == "MatchMemoryAttached")
    if not check(saved.FormatVersion == 164 and sheets.size() == 1 and sheets[0].Caption == line and
        marks.size() == 1 and marks[0].RestrictedTo == [] and saved.History.size() == settled.History.size()+2 and
        not saved.History.any(func(h): return line in h.Description) and saved.Transactions == settled.Transactions and
        saved.PassportStamps == settled.PassportStamps, "Private filing leaked, charged or altered the match"): return false
    var page: Dictionary = sheets[0]
    var anchor: Dictionary = page.Source
    if not check(anchor.Fixture.Value == game and anchor.Stamp.Value == stamps[0].HistoryId and
        anchor.Score.Value == scores[0].Id and anchor.Record.Value == events[0].Id and
        marks[0].RelatedEntityIds == [who,page.HistoryId.Value,game,anchor.Stamp.Value,anchor.Score.Value,anchor.Record.Value],
        "Wrong stamp, score or original record"): return false
    if not await reload_career() or not await click("read-career-path",true) or not await click("career-path-Matches",true): return false
    if not await welcome_entry(page.HistoryId.Value): return false
    var fact := platform_control("story-memory-fact") as Label
    var note := platform_control("story-memory-caption") as Label
    if not check(fact != null and note != null and note.text == line and not line in fact.text and
        fact.get_meta("source") == anchor.Record.Value and fact.get_meta("stamp") == anchor.Stamp.Value and
        fact.get_meta("score") == anchor.Score.Value, "Diary mixed the memory with its source"): return false
    if not await capture_folio("07-page.png",fact): return false
    if separate:
        if not check(platform_control("career-stand-review") != null, "Display has no path back to the stand"): return false
        if not await click("career-source-travel-book",true): return false
        if not await capture_folio("08-source.png",platform_control("career-passport-stamp-0")): return false
    else:
        if not await click("story-memory-source",true): return false
        if not check(current_record() == anchor.Record.Value, "Wrong original volunteer or interval entry"): return false
        if not await capture_folio("08-source.png",platform_control("career-path-detail")): return false
    var restored := await read_pointer_save()
    if not check(restored.PersonalCareer.Keepsakes == sheets and restored.History == saved.History and
        restored.Relationships == saved.Relationships and restored.Transactions == saved.Transactions and
        restored.PassportStamps == saved.PassportStamps, "Reading duplicated a memory or replayed settlement"): return false
    print("GODOT MEMORY SOURCE PASS ",choose("EN","RU")," ",root.size," kind=",kind," stamp=1 reload=3")
    return true
