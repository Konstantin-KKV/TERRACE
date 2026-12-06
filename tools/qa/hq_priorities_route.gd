extends SceneTree

var game: Node
var ru: bool
var slot: String
var capture_dir: String

func _initialize() -> void:
    run.call_deferred()

func fail(reason: String) -> bool:
    push_error(reason)
    quit(1)
    return false

func named(id: String) -> Control:
    return game.find_child(id, true, false) as Control

func caption(en: String, local: String) -> String:
    return local if ru else en

func action(label: String) -> bool:
    for button in game.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and (str(button.name) == label or button.text == label):
            if button.disabled: return fail("Disabled action " + label)
            if button.toggle_mode: button.button_pressed = true
            button.pressed.emit()
            await process_frame
            await process_frame
            return true
    return fail("Cannot reach " + label)

func capture(name: String, anchor: Control) -> bool:
    if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return true
    if not anchor or not anchor.is_visible_in_tree(): return fail("Missing " + name)
    await process_frame
    var scroll := named("campaign-scroll") as ScrollContainer
    scroll.scroll_vertical += roundi(anchor.get_global_rect().get_center().y - scroll.get_global_rect().position.y - scroll.size.y * 0.60)
    await process_frame
    scroll.ensure_control_visible(anchor)
    await process_frame
    await process_frame
    await RenderingServer.frame_post_draw
    if not root.get_visible_rect().has_point(anchor.get_global_rect().get_center()): return fail("Offscreen capture " + name)
    return root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png")) == OK or fail("PNG " + name)

func read_slot() -> Dictionary:
    return JSON.parse_string(FileAccess.get_file_as_string(slot))

func identity(value: Variant) -> String:
    return str(value.get("Value", "")) if value is Dictionary else str(value)

func selected_group(save: Dictionary) -> Dictionary:
    for group in save.Organizations:
        if identity(group.Id) == identity(save.SelectedOrganizationId): return group
    return {}

func read_saved() -> Dictionary:
    if not await action(caption("Save", "Сохранить")): return {}
    return read_slot()

func verify_russian_document(kind: String, evidence: String) -> bool:
    if not ru: return true
    var requirements := {
        "home": ["Итог оформления трибуны", "Участвовали: 2", "требовалось: 4"],
        "travel": ["Посещаемость матча", "На выезд приехали: 2 из 2", "24 июля 2026"],
        "rent": ["Квитанция об аренде", "8 июля 2026", "Из кассы списано 15"],
        "loss": ["Потеря помещения за неуплату", "не внесла 15", "удержал залог 120"],
    }
    var expected: Array = requirements[kind]
    var title := named("archive-paper-title") as Label
    var body := named("archive-selected-detail") as Label
    if title == null or body == null or title.text.to_lower() != str(expected[0]).to_lower():
        return fail("Wrong translated heading for %s: %s | %s" % [kind, title.text if title else "<missing>", body.text if body else "<missing>"])
    if expected[1] not in body.text or expected[2] not in body.text: return fail("Wrong translated outcome: " + body.text)
    var fold := named("archive-original") as FoldableContainer
    if fold == null or not fold.is_visible_in_tree() or not fold.folded: return fail("Original wording is missing or unfolded over the translation.")
    var stored_text := ""
    for entry in read_slot().History:
        if identity(entry.Id) == evidence: stored_text = str(entry.Description)
    var matches := false
    for label in fold.find_children("*", "Label", true, false):
        matches = matches or (not stored_text.is_empty() and label.text == stored_text)
    if not matches: return fail("Original wording differs from the dated history.")
    print("HQ RUSSIAN SOURCE ", kind, " · ", evidence, " · ", title.text, " · ", body.text)
    return true

func run() -> void:
    var args := OS.get_cmdline_user_args()
    var isolated := "terrace-qa-priorities-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    slot = ProjectSettings.globalize_path("user://campaign-save.json")
    DirAccess.make_dir_recursive_absolute(slot.get_base_dir())
    ru = args.has("--language=ru")
    capture_dir = OS.get_environment("TERRACE_CAPTURE_DIR")
    var baseline := OS.get_environment("TERRACE_QA_CHOICE_SLOT")
    if not baseline.is_absolute_path() or FileAccess.file_exists(slot): fail("Supply an isolated absolute baseline."); return
    game = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(game)
    await process_frame
    root.content_scale_factor = 1.25 if args.has("--large-ui") else 1.0
    if args.has("--prepare"):
        if FileAccess.file_exists(baseline): fail("Baseline output already exists"); return
        if not await action("hq-priority-rent"): return
        if not await action("hq-confirm-rent"): return
        var opened := await read_saved()
        var opening := float(selected_group(opened).Cash)
        if not await action(caption("Ledger & archive", "Касса и архив")): return
        var purpose: LineEdit
        for line in game.find_children("*", "LineEdit", true, false):
            if line.is_visible_in_tree() and line.placeholder_text == caption("Spending purpose", "Назначение расхода"):
                purpose = line
                break
        if purpose == null: fail("Cannot prepare the treasury"); return
        var amount := purpose.get_parent().find_children("*", "SpinBox", false, false)[0] as SpinBox
        amount.value = opening - 150
        purpose.text = "Paper and ink bought before the meeting"
        if not await action(caption("Spend", "Оплатить")): return
        var ready := await read_saved()
        # The cashbook spinner's normal step rounds the first order. File the remaining one-unit sheets.
        var remnant := int(selected_group(ready).Cash) - 150
        if remnant < 0 or remnant > 9: fail("Unexpected paper-order rounding"); return
        for i in remnant:
            amount.value = 1
            purpose.text = "Loose sheet " + str(i+1)
            if not await action(caption("Spend", "Оплатить")): return
        ready = await read_saved()
        if int(selected_group(ready).Cash) != 150 or ready.HeadquartersDecisions.size() != 1: fail("Invalid common starting ledger"); return
        if DirAccess.copy_absolute(slot, baseline) != OK: fail("Cannot persist baseline"); return
        print("HQ BASELINE PASS ", FileAccess.get_sha256(baseline), " · paid tenancy, free cash 150")
        quit()
        return
    if not FileAccess.file_exists(baseline) or DirAccess.copy_absolute(baseline, slot) != OK: fail("Missing baseline"); return
    var original := FileAccess.get_sha256(slot)
    if not await action(caption("Load", "Загрузить")): return
    var branch := "rent" if args.has("--rent") else ("travel" if args.has("--travel") else "home")
    if branch == "home" and not await capture("00-three-priorities", named("hq-priority-tabs")): return
    if not await action("hq-priority-" + branch): return
    var after: int
    var evidence: String
    var room_loss := ""
    if branch != "rent":
        var option := "card-stripes" if branch == "home" else "away-rail"
        if not await action("hq-choice-" + option): return
        var terms := named("hq-choice-tradeoff") as Label
        var cutoff := named("hq-choice-cutoff") as Label
        var needed := caption("short 5", "не хватит 5") if branch == "home" else caption("left 45", "останется 45")
        if terms == null or needed not in terms.text or cutoff == null or "2026" not in cutoff.text: fail("Missing live cutoff or competing expense"); return
        var quote_text := terms.text.replace("\n", " / ")
        print("HQ DEADLINE ", cutoff.text)
        if not await capture(branch + "-01-quote", terms): return
        if not await action("hq-confirm-choice"): return
        after = 10 if branch == "home" else 60
        var paid := await read_saved()
        if int(selected_group(paid).Cash) != after: fail("Price charged differs from the quote"); return
        print("HQ QUOTE ", branch, " · ", quote_text, " · after ", after)
        var record: Dictionary = paid.Choreographies.back() if branch == "home" else paid.MatchdayPlans.back()
        var fixture_id := identity(record.FixtureId)
        var match_date := ""
        for fixture in paid.Fixtures:
            if identity(fixture.Id) == fixture_id: match_date = str(fixture.Date)
        if match_date.is_empty(): fail("Lost the selected fixture"); return
        var done := false
        for i in 12:
            if not await action(caption("To next fixture", "К матчу")): return
            var latest := await read_saved()
            var entries: Array = latest.Choreographies if branch == "home" else latest.MatchdayPlans
            for entry in entries:
                if identity(entry.Id) == identity(record.Id) and entry.get("Outcome") != null:
                    evidence = identity(entry.Outcome.HistoryId)
                    var members: Array = entry.Outcome.OrganizerParticipantIds if branch == "home" else entry.Outcome.AttendeeIds
                    print("HQ OUTCOME ", branch, " · ", match_date, " · participants ", members.size(), " · group cash ", selected_group(latest).Cash)
                    if branch == "home":
                        var loss := false
                        for lease in latest.HeadquartersDecisions:
                            if identity(lease.OrganizationId) == identity(latest.SelectedOrganizationId) and int(lease.Kind) == 2:
                                loss = true
                                room_loss = identity(lease.HistoryId)
                        if not loss: fail("Rent shortfall did not lead to the recorded loss"); return
                    done = true
                    break
            if done: break
        if not done: fail("Confirmed fixture did not settle"); return
    else:
        var balance := named("hq-rent-after") as Label
        if balance == null or "135" not in balance.text: fail("Expected 135 after the weekly rent"); return
        if not await capture("rent-01-quote", named("hq-advance-rent")): return
        if not await action("hq-advance-rent"): return
        var paid := await read_saved()
        var last: Dictionary = {}
        for charge in paid.HeadquartersCharges:
            if identity(charge.OrganizationId) == identity(paid.SelectedOrganizationId) and int(charge.Kind) == 1: last = charge
        if last.is_empty() or int(last.Amount) != 15 or str(last.PaidOn) != "2026-07-08" or int(selected_group(paid).Cash) != 135:
            fail("Next week's lease charge does not match the quote: " + str(last)); return
        evidence = identity(last.HistoryId)
        print("HQ OUTCOME rent · ", last.PaidOn, " · cash ", selected_group(paid).Cash, " · charge ", last.Amount)
    if not await action(caption("Group Room", "Штаб")): return
    var record_link := "hq-evidence-" + evidence.replace("-", "").to_lower()
    if not await action(record_link): return
    var document := named("archive-open-document")
    if document == null or document.get_meta("history_id", "") != evidence.replace("-", "").to_lower(): fail("Wrong source document"); return
    if not verify_russian_document(branch, evidence): return
    if not await capture(branch + "-02-document", document): return
    if not room_loss.is_empty():
        if not await action(caption("Group Room", "Штаб")) or not await action("hq-evidence-" + room_loss.replace("-", "").to_lower()): return
        document = named("archive-open-document")
        if document.get_meta("history_id", "") != room_loss.replace("-", "").to_lower(): fail("Wrong lost tenancy entry"); return
        if not verify_russian_document("loss", room_loss): return
        if not await capture("home-03-tenancy-lost", document): return
    var end := await read_saved()
    for i in 4:
        if str(end.CurrentDate) >= "2026-07-24": break
        if not await action(caption("To next fixture", "К матчу")): return
        end = await read_saved()
    if str(end.CurrentDate) != "2026-07-24": fail("Branches did not reach the common comparison date"); return
    var lost := false
    for lease in end.HeadquartersDecisions:
        if identity(lease.OrganizationId) == identity(end.SelectedOrganizationId) and int(lease.Kind) == 2: lost = true
    if lost != (branch == "home"): fail("Unexpected tenancy at the common comparison date"); return
    var expected_cash := 10 if branch == "home" else (15 if branch == "travel" else 105)
    if int(selected_group(end).Cash) != expected_cash: fail("Unexpected common-horizon cash " + str(selected_group(end).Cash)); return
    print("HQ HORIZON ", branch, " · ", end.CurrentDate, " · free cash ", selected_group(end).Cash, " · tenancy lost ", lost)
    print("GODOT HQ PRIORITY PASS ", branch, " · ", original, " · history ", evidence, " · scale ", root.content_scale_factor)
    quit()
