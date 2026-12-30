extends SceneTree

const NORTHPORT := "20000000-0000-0000-0000-000000000003"
const BREAKWATER := "20000000-0000-0002-0000-000000000001"

var russian: bool
var snapshot_path: String

func _initialize() -> void:
    run.call_deferred()

func check(condition: bool, message: String) -> bool:
    if not condition:
        printerr(message)
        quit(1)
    return condition

func press(en: String, ru: String) -> bool:
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and not button.disabled and button.text == (ru if russian else en):
            button.pressed.emit()
            return true
    return check(false, "Campaign action unavailable: " + en)

func press_named(node_name: String) -> bool:
    var button := current_scene.find_child(node_name, true, false) as Button
    if not check(button != null and button.is_visible_in_tree() and not button.disabled, "Button unavailable: " + node_name):
        return false
    button.pressed.emit()
    return true

func label_contains(fragment: String) -> bool:
    for label in current_scene.find_children("*", "Label", true, false):
        if label.is_visible_in_tree() and label.text.contains(fragment):
            return true
    return false

func visit_button(partner: String) -> Button:
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.get_meta("partner_id", "") == partner and button.get_meta("program_kind", "") == "VisitAbroad":
            return button
    return null

func selected_relationship_is(partner: String) -> bool:
    var picker := current_scene.find_child("relationship-subject", true, false) as OptionButton
    var waterline := current_scene.find_child("relationship-waterline", true, false) as Control
    return check(picker != null and picker.is_visible_in_tree() and picker.selected >= 0
        and picker.get_item_metadata(picker.selected) == partner
        and waterline != null and waterline.is_visible_in_tree(), "The exact partner and its relationship iceberg were not opened.")

func save_state() -> Dictionary:
    if not press("Save", "Сохранить"):
        return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    return data if data is Dictionary else {}

func capture(filename: String) -> bool:
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if destination.is_empty() or DisplayServer.get_name() == "headless":
        return true
    for i in 6:await process_frame
    await RenderingServer.frame_post_draw
    return check(root.get_texture().get_image().save_png(destination.path_join(filename)) == OK, "Could not capture " + filename)

func run() -> void:
    var isolated := "terrace-codex-exchange-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(snapshot_path.get_base_dir().get_file() == isolated and not FileAccess.file_exists(snapshot_path),
        "The exchange route could not isolate its save."):
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var editions := OS.get_cmdline_user_args().has("--series")
    var series_slot := OS.get_environment("TERRACE_QA_SERIES_SLOT")
    var before := ""
    if editions:
        if not check(series_slot.is_absolute_path() and FileAccess.file_exists(series_slot),"Missing series slot"):return
        before=FileAccess.get_sha256(series_slot)
        if not check(DirAccess.make_dir_recursive_absolute(snapshot_path.get_base_dir())==OK and
            DirAccess.copy_absolute(series_slot,snapshot_path)==OK,"Could not isolate series slot"):return
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    if not check(change_scene_to_file(menu) == OK, "Startup scene is unavailable."):
        return
    await scene_changed
    if editions:
        await process_frame
        if not press("Continue campaign","Продолжить кампанию"):return
        await scene_changed
        await series(series_slot,before)
        return
    var format := current_scene.find_child("start-format", true, false) as OptionButton
    if not check(format != null and format.item_count > 1, "The expanded mode is unavailable."):
        return
    format.select(1)
    if not press("New campaign", "Новая кампания"):
        return
    await scene_changed
    if OS.get_cmdline_user_args().has("--printer-career"):
        if not press_named("campaign-career-mode"):return
        var candidates := current_scene.find_child("career-candidate",true,false) as OptionButton
        for i in candidates.item_count:
            if candidates.get_item_text(i).begins_with("Аида Каримова" if russian else "Aida Karimova"):
                candidates.select(i)
                candidates.item_selected.emit(i)
                break
        if not press("Begin as Aida Karimova","Начать за: Аида Каримова") or not press("Organization mode","Режим группы"):return
    if not press_named("nav-world") or not press_named("world-open-exchange"):
        return
    var first := visit_button(NORTHPORT)
    var second := visit_button(BREAKWATER)
    if not check(first != null and second != null and not first.disabled and not second.disabled, "Two available international partners are required."):
        return
    if not check(label_contains("260") and label_contains("295") and label_contains("+5") and label_contains("+10"),
        "The dossier did not compare the two total travel prices and trust outcomes."):
        return
    if not await capture("exchange-comparison.png"):
        return
    var lease := OS.get_cmdline_user_args().has("--lease")
    if lease:
        first.pressed.emit()
        if not press_named("field-enroll"):return
    else:
        second.pressed.emit()
        first = visit_button(NORTHPORT)
        if not check(first != null and first.disabled, "The competing visit stayed available after committing to Breakwater."):
            return
        if not press_named("exchange-open-matchday") or not press("Compare options in the Group Room  →", "Сравнить варианты в штабе  →"):
            return
        if not press_named("room-open-partner") or not selected_relationship_is(BREAKWATER):
            return
    if lease:
        if not press_named("exchange-lead-matchday"):return
    elif not press_named("nav-overview") or not press_named("room-open-fixture-plan"):
        return
    if not check(label_contains("Exchange arrangement" if not russian else "Организация обмена"), "The dated exchange payment is missing from Matchday."):
        return
    if not press("Compare options in the Group Room  →", "Сравнить варианты в штабе  →"):
        return
    if not check(label_contains("Бронь до" if russian else "Book by"), "The group travel choice did not show the actual booking deadline."):
        return

    var rail_caption := "Международный поезд" if russian else "Cross-border rail"
    var selected := false
    for button in current_scene.find_children("*", "Button", true, false):
        if button.is_visible_in_tree() and button.toggle_mode and not button.disabled and button.text == rail_caption:
            button.button_pressed = true
            selected = true
            break
    if not check(selected, "The international rail choice was unavailable."):
        return
    if not press("Pay 200 and book Cross-border rail", "Оплатить 200 и забронировать «Международный поезд»"):
        return
    var state := save_state()
    if not check(state.get("InternationalPrograms", []).size() == 1, "The international program did not save exactly once."):
        return
    var program: Dictionary = state["InternationalPrograms"][0]
    if not check(program["PartnerId"] == (NORTHPORT if lease else BREAKWATER) and program["Cost"] == (60 if lease else 95), "The saved program lost its partner or price."):
        return
    if OS.get_cmdline_user_args().has("--festival"):
        await festival(program)
        return
    if OS.get_cmdline_user_args().has("--cancel-trip"):
        await cancel_visit(program)
        return
    if not press("Load", "Загрузить"):
        return
    for round_number in range(2):
        if not press("To next fixture", "К матчу"):
            return
    state = save_state()
    var settled: Dictionary = state["InternationalPrograms"][0]
    var outcome: Variant = settled.get("Outcome")
    if not check(outcome is Dictionary and outcome.get("Participants", []).size() == 2, "The exchange did not record two actual attendees."):
        return
    var changed := false
    for relation in state.get("OrganizationRelationships", []):
        if relation["From"] == settled["OrganizerId"] and relation["To"] == BREAKWATER:
            changed = relation["Trust"] == 10
    if not check(changed, "The supported visit did not award the projected trust."):
        return
    if not press_named("nav-matchday") or not press_named("matchday-open-partner") or not selected_relationship_is(BREAKWATER):
        return
    if not check(label_contains("Обмен болельщиков на матче" if russian else "Supporter exchange at")
        and label_contains("доверие +10" if russian else "trust +10"), "The relationship dossier is missing the dated exchange or the group's own assessment."):
        return
    if not await capture("exchange-relationship.png"):
        return
    if not press_named("nav-world") or not press_named("world-open-exchange"):
        return
    var receipt := current_scene.find_child("exchange-receipt", true, false) as Label
    if not check(receipt != null and receipt.text.contains("Harbour Steps Ground") and receipt.text.contains("295")
        and receipt.text.contains("болельщиков · 2" if russian else "attended · 2"),
        "The dossier did not recover the foreign ground, recorded attendance, and receipt total."):
        return
    await process_frame
    if not press_named("exchange-open-register"):
        return
    var delegates := current_scene.find_child("exchange-delegates",true,false) as Label
    if not check(delegates!=null and delegates.get_meta("size")==2 and not delegates.text.is_empty(),"Missing delegates"):return
    if not await capture("exchange-outcome.png"):return
    if not await original_record("outcome",outcome.HistoryId):return
    if not open_exchange_register(str(program.OrganizerId)) or not await original_record("terms",program.AgreementHistoryId):return
    if not open_exchange_register(BREAKWATER):
        return
    var response := current_scene.find_child("exchange-response", true, false) as Label
    receipt = current_scene.find_child("exchange-receipt", true, false) as Label
    if not check(response != null and response.text.contains("· 2 чел." if russian else "recorded 2 supporters")
        and receipt != null and not receipt.text.contains("295") and not receipt.text.contains("95"),
        "The invited group did not see the recorded attendance without the payer's costs."):
        return
    if not check(current_scene.find_child("exchange-proof-terms",true,false)==null and
            current_scene.find_child("exchange-delegates",true,false)==null,"Leaked host-only records"):return
    if not await capture("exchange-attendance-partner.png"):
        return
    print("GODOT EXCHANGE PASS: priced comparison, competing choice lock, booking, reload, two perspectives on attendance and trust.")
    quit()


func series(slot: String, checksum: String) -> void:
    for i in 12:await process_frame
    var data := JSON.parse_string(FileAccess.get_file_as_string(slot)) as Dictionary
    var history: Array = data.InternationalPrograms
    if not check(history.size()==4 and data.CurrentDate.begins_with("2031-"),"Wrong annual fixture set"):return
    if not open_exchange_register(str(data.SelectedOrganizationId)):return
    var records := current_scene.find_child("exchange-register",true,false) as ItemList
    if not check(records!=null and records.item_count==4,"Lost a cancelled edition"):return
    for i in [1,2,3]:
        var row := -1
        for j in records.item_count:
            if str(records.get_item_metadata(j))==str(history[i].FixtureId):row=j
        if not check(row>=0,"Missing edition"):return
        records.select(row)
        records.item_selected.emit(row)
        for frame in 5:await process_frame
        var line := current_scene.find_child("festival-lineage",true,false)
        var stage: String = ["","Renewed","Interrupted","Resumed"][i]
        var prior := current_scene.find_child("festival-previous",true,false)
        if not check(line!=null and line.get_meta("stage")==stage and line.get_meta("seasons")==[1,2,0,1][i]
            and line.get_meta("held")==[1,2,2,3][i] and (i!=1 or line.get_meta("moved")) and
            str(prior.get_meta("source"))==str(history[i-1].Festival.Result.Record.Value),"Wrong history · "+stage):return
        var area: Node = line
        while area!=null:
            if area is ScrollContainer:area.ensure_control_visible(prior)
            area=area.get_parent()
        if not await capture("edition-0"+str(i)+"-"+stage+".png"):return
    var target := str(history[1].Festival.Result.Record.Value)
    var last := current_scene.find_child("festival-last-played",true,false)
    if not check(last!=null and str(last.get_meta("source"))==target,"The interruption replaced the last held event"):return
    if not press_named("festival-last-played"):return
    for i in 4:await process_frame
    var old := current_scene.find_child("archive-open-document",true,false)
    if not check(old!=null and str(old.get_meta("history_id",""))==target.replace("-",""),"Wrong annual host receipt"):return
    if not await capture("edition-04-source.png"):return
    if not press_named("nav-records") or not press_named("read-honours") or not press_named("honours-National"):return
    var year := current_scene.find_child("honours-year",true,false) as OptionButton
    for i in year.item_count:
        if year.get_item_text(i)=="2027":
            year.select(i)
            year.item_selected.emit(i)
            break
    for i in 5:await process_frame
    var list := current_scene.find_child("honours-index",true,false) as ItemList
    var found := false
    for i in list.item_count:
        if str(list.get_item_metadata(i))=="AnnualHost":
            list.select(i)
            list.item_selected.emit(i)
            found=true
    var link := current_scene.find_child("honours-record",true,false)
    if not check(found and link!=null and str(link.get_meta("source"))==target,"Host recognition lost original fixture"):return
    if not await capture("edition-05-award.png"):return
    if not check(FileAccess.get_sha256(slot)==checksum,"Changed the seed file"):return
    print("GODOT SERIES PASS ",root.size," rotated=1 lapse=1 held=3 season=1 award=2027")
    quit()


func print_cut(index: int, role: String) -> Array:
    var picker := current_scene.find_child("festival-cut",true,false) as OptionButton
    var plate := current_scene.find_child("festival-plate-"+role,true,false) as GridContainer
    if not check(picker!=null and plate!=null and picker.item_count==4,"Missing print desk"):return []
    var before := Array(plate.get_meta("pattern"))
    picker.select(index)
    picker.item_selected.emit(index)
    for i in 3:await process_frame
    var widget: Node = picker
    while widget!=null:
        if widget is ScrollContainer:
            widget.ensure_control_visible(picker)
        widget=widget.get_parent()
    for i in 3:await process_frame
    var after := Array(plate.get_meta("pattern"))
    if not check(before!=after and after.size()==5 and plate.get_child_count()==50 and
        root.get_visible_rect().encloses(picker.get_global_rect()),"Print cut did not change on screen"):return []
    return after


func show_programme() -> bool:
    var button := current_scene.find_child("match-programme",true,false) as Button
    if not check(button!=null and button.is_visible_in_tree() and not button.disabled,"Programme inaccessible"):return false
    button.button_pressed=true
    for i in 4:await process_frame
    return true

func final_bill(settled: Dictionary, cancelled: bool) -> void:
    var program: Dictionary = settled.InternationalPrograms[0]
    var booking: Dictionary = program.Festival
    var expected := 213 if cancelled else 313
    var session := 0 if cancelled or OS.get_cmdline_user_args().has("--decline") else 1
    if not press("Load","Загрузить") or not open_exchange_register(str(program.OrganizerId)) or not press_named("exchange-open-matchday"):return
    if not await show_programme():return
    var people := current_scene.find_child("programme-festival",true,false) as Label
    var bill := current_scene.find_child("programme-exchange-net",true,false) as Label
    var room := current_scene.find_child("programme-room",true,false) as Button
    if not check(people!=null and people.is_visible_in_tree() and people.get_meta("match")== (0 if cancelled else 2) and
        people.get_meta("session")==session and bill!=null and bill.text.contains(str(expected)) and
        room!=null and room.get_meta("transaction")==str(booking.Debit).replace("-",""),
        "Attendance, net cost or room debit mismatch: "+str([people.text if people else null,bill.text if bill else null,room])):return
    if not check(people.get_theme_color("font_color").get_luminance()<0.25 and
        bill.get_theme_color("font_color").get_luminance()<0.25,"Pale text on the printed page"):return
    var widget: Node = room
    while widget!=null:
        if widget is ScrollContainer:widget.ensure_control_visible(room)
        widget=widget.get_parent()
    for i in 4:await process_frame
    if not check(root.get_visible_rect().encloses(room.get_global_rect()),"Room debit clipped"):return
    if not await capture("bill-01-programme.png") or not press_named("programme-room"):return
    for i in 4:await process_frame
    var amount := current_scene.find_child("ledger-selected-amount",true,false) as Label
    var proof := current_scene.find_child("ledger-open-record",true,false) as Button
    if not check(amount!=null and amount.text=="−18" and proof!=null and proof.is_visible_in_tree()
            and proof.get_meta("history_id")==str(booking.Invitation.Value).replace("-",""),"Incorrect room receipt"):return
    if not await capture("bill-02-ledger.png") or not press_named("ledger-open-paid-fixture"):return
    if not await show_programme() or not press_named("programme-festival-source"):return
    for i in 4:await process_frame
    var report := current_scene.find_child("archive-open-document",true,false)
    if not check(report!=null and report.is_visible_in_tree() and
        report.get_meta("history_id")==str(booking.Result.Record.Value).replace("-",""),"Missing final report"):return
    if not await capture("bill-03-source.png"):return
    var after := save_state()
    for key in ["History","Transactions","InternationalPrograms","Memories","MatchdayPlans","IdentifierSequence"]:
        if not check(after.has(key) and after[key]==settled[key],"Changed or missing on re-entry: "+key):return
    print("GODOT FESTIVAL BILL PASS: ",expected," net, ",session," at session, room debit and settlement stable.")
    quit(0)

func festival(program: Dictionary) -> void:
    var sponsor := str(program.OrganizerId)
    var lease := OS.get_cmdline_user_args().has("--lease")
    var partner := str(program.PartnerId)
    var decline := OS.get_cmdline_user_args().has("--decline")
    var cup := OS.get_cmdline_user_args().has("--cup")
    var duel := OS.get_cmdline_user_args().has("--print-duel")
    var fee := 18 if duel else (24 if cup else 12)
    var category := "PrintDuel" if duel else ("TargetCup" if cup else "StoryTable")
    var first: Array = []
    var second: Array = []
    if not open_exchange_register(sponsor):return
    if duel:
        first=await print_cut(2,"a")
        if first.is_empty():return
    if not await capture("meet-01-programme.png"):return
    if not press_named("festival-book-"+category):return
    var started := save_state()
    var invitation: Dictionary = started.InternationalPrograms[0].Festival
    if not check(started.FormatVersion==(199 if duel else 198) and invitation.Fee==fee and
        (not duel or invitation.Cut==2) and
        started.Transactions.filter(func(t):return t.Category=="Supporter festival" and t.Amount==-fee).size()==1,
        "Incorrect venue charge"):return
    if OS.get_cmdline_user_args().has("--cancel-room"):
        if not press_named("exchange-open-matchday") or not press_named("matchday-cancel-travel"):return
        var dialog:=current_scene.find_child("cancel-away-travel-dialog",true,false) as ConfirmationDialog
        if not check(dialog!=null and dialog.visible,"Travel refund unavailable"):return
        dialog.get_ok_button().pressed.emit()
        await process_frame
        var net:=current_scene.find_child("matchday-net-paid",true,false) as Label
        if not check(net!=null and net.text=="213","Missing hire on cancelled ticket"):return
        for i in 2:
            if not press("To next fixture","К матчу"):return
        await final_bill(save_state(),true)
        return
    var role := OS.get_cmdline_user_args().has("--role")
    var refuse := OS.get_cmdline_user_args().has("--sit-out")
    var back := OS.get_cmdline_user_args().has("--step-back")
    var fixture_key := str(program.FixtureId).replace("-","")
    if role:
        if not press("Personal career","Личная карьера") or not press_named("read-day"):return
        for i in 4:await process_frame
        if not press_named("festival-game-"+fixture_key):return
        for i in 3:await process_frame
        var match_post := current_scene.find_child("post-"+str(program.FixtureId),true,false) as Button
        if not check(match_post!=null and match_post.button_pressed,"Personal calendar opened the wrong exchange"):return
        var apply := "festival-role-"+("Decline" if refuse else "Apply")+"-"+fixture_key
        var target := current_scene.find_child(apply,true,false) as Button
        if not await capture("meet-01a-duty.png"):return
        if not check(target!=null and target.is_visible_in_tree() and root.get_visible_rect().encloses(target.get_global_rect()),
            "Festival reply not visible in personal calendar"):return
        if not press_named(apply):return
        if back and not press_named("festival-role-Withdraw-"+fixture_key):return
        var choice := save_state()
        if not check(choice.FormatVersion==201 and choice.PersonalCareer.Activities.size()==(0 if refuse else 1)
            and choice.Transactions.size()==started.Transactions.size() and
            (choice.InternationalPrograms[0].Festival.Pledge.Withdrawal!=null)==back,
            "The personal role changed group funds or charged the wrong time"):return
        if not await capture("meet-01b-reply.png") or not press("Organization mode","Режим группы"):return
        var resumed := save_state()
        if not check(resumed.FormatVersion==201,"The group lost a personal answer"):return
    if not press("Load","Загрузить") or not open_exchange_register(partner):return
    if not check(current_scene.find_child("festival-accept",true,false)==null,"Unbooked side could sign"):return
    if not decline:
        if not press_named("exchange-open-matchday") or not press_named("matchday-book-on-ticket-home-banner"):return
        if not open_exchange_register(partner):return
    if duel and not decline:
        second=await print_cut(3,"b")
        if second.is_empty():return
    if not await capture("meet-02-invite.png") or not press_named("festival-decline" if decline else "festival-accept"):return
    var signed_save := save_state()
    if not check(signed_save.InternationalPrograms[0].Festival.Reply.Accepted==(not decline),"Wrong invitation reply"):return
    if not press("Load","Загрузить") or not select_group(sponsor):return
    for i in 2:
        if not press("To next fixture","К матчу"):return
    if lease:
        for i in 2:
            if not press_named("campaign-advance-week"):return
    var settled := save_state()
    if lease and not check(settled.NorthportLease.Ruling!=null and not settled.NorthportLease.Ruling.Renewed,
            "Harbour Field should have closed before visiting the archive"):return
    var meet: Dictionary = settled.InternationalPrograms[0].Festival
    var outcome: Dictionary = meet.Result
    if not check(outcome.State==(1 if decline else 0) and
        (outcome.Hosts.is_empty() and outcome.Guests.is_empty() if decline else
            (outcome.Hosts.size()==1 and outcome.Guests.size()==1 and meet.Reply.Cut==3 if duel else
                outcome.Hosts.size()>=2 and outcome.Guests.size()>=2)) and
        settled.Transactions.filter(func(t):return t.Category=="Supporter festival").size()==1,
        "Attendance, refusal or fee mismatch"):return
    if OS.get_cmdline_user_args().has("--bill"):
        await final_bill(settled,false)
        return
    if not press("Load","Загрузить") or not open_exchange_register(sponsor):return
    var result := current_scene.find_child("festival-result",true,false) as Label
    if not check(result!=null and result.get_meta("state")==("Declined" if decline else "Held"),"Missing meeting result"):return
    if duel and not decline:
        var a := current_scene.find_child("festival-plate-a",true,false)
        var b := current_scene.find_child("festival-plate-b",true,false)
        if not check(a!=null and b!=null and first==Array(a.get_meta("pattern")) and second==Array(b.get_meta("pattern")) and
            outcome.Home>0 and outcome.Away>0,"Restored print differs from its submitted stencil"):return
    if not await capture("meet-03-result.png"):return
    if not check(root.get_visible_rect().encloses(result.get_global_rect()),
            "Festival result is outside the viewport"):return
    var response := current_scene.find_child("exchange-response",true,false) as Label
    if not decline and not check(response.text.contains("На совместной встрече" if russian else "At the shared session")
        and response.text.contains(str(outcome.Guests.size())),"Meeting missing from partner response"):return
    if not press_named("festival-record"):return
    for i in 3:await process_frame
    var source := current_scene.find_child("archive-open-document",true,false)
    if not check(source!=null and str(source.get_meta("history_id",""))==str(outcome.Record.Value).replace("-",""),
        "Festival result lost its source"):return
    if not await capture("meet-04-history.png"):return
    if cup or duel:
        if not press_named("nav-records") or not press_named("read-honours") or not press_named("honours-International"):return
        for i in 4:await process_frame
        var entries := current_scene.find_child("honours-index",true,false) as ItemList
        if not check(entries!=null,"Missing international register"):return
        var nominations := 0
        for i in entries.item_count:
            if str(entries.get_item_metadata(i))==category:
                if not check(entries.get_item_text(i).contains("Номинант" if russian else "Nominee"),
                        "Cup awarded before calendar close"):return
                entries.select(i)
                entries.item_selected.emit(i)
                if duel:
                    var one := current_scene.find_child("festival-plate-a",true,false)
                    var two := current_scene.find_child("festival-plate-b",true,false)
                    if not check((one!=null and first==Array(one.get_meta("pattern"))) or
                            (two!=null and second==Array(two.get_meta("pattern"))),"Missing cited plate"):return
                nominations += 1
        if not check(nominations==(0 if decline else 2),"Missing cross-border cup nominations"):return
        if not decline:
            if not await capture("meet-05-honours.png"):return
            var link := current_scene.find_child("honours-record",true,false)
            if not check(link!=null and str(link.get_meta("source"))==str(outcome.Record.Value),"Wrong award citation"):return
            if not press_named("honours-record"):return
            for i in 4:await process_frame
            var original := current_scene.find_child("archive-open-document",true,false)
            if not check(original!=null and str(original.get_meta("history_id",""))==str(outcome.Record.Value).replace("-",""),
                    "Wrong award archive page"):return
    if role:
        if not press("Personal career","Личная карьера") or not press_named("read-day"):return
        for i in 4:await process_frame
        var role_label := current_scene.find_child("festival-role-"+fixture_key,true,false)
        var expected := "Declined" if refuse else ("Withdrawn" if back else "Served")
        if not check(role_label!=null and role_label.get_meta("role")==expected and
            (outcome.Hosts[0].Value==meet.Pledge.Actor.Value)==(not refuse and not back) and
            settled.InternationalPrograms[0].Outcome.Participants.size()==2,
            "The role and real match passengers disagree"):return
        if not await capture("meet-06-duty.png"):return
        print("GODOT ROLE PASS ",root.size," state=",expected," match=2 printers=1")
    elif OS.get_cmdline_user_args().has("--printer-career"):
        if not press("Personal career","Личная карьера") or not press_named("read-annual"):return
        for i in 4:await process_frame
        var my_print := current_scene.find_child("honours-print-source",true,false) as Button
        if not check(my_print!=null and my_print.is_visible_in_tree() and str(my_print.get_meta("source"))==str(outcome.Record.Value)
            and current_scene.find_child("honours-Members",true,false)==null,"No private printer credit or roster leak"):return
        if not await capture("meet-06-printer.png") or not press_named("honours-print-source"):return
        for i in 4:await process_frame
        var stamp := root.gui_get_focus_owner()
        if not check(stamp!=null and stamp.is_visible_in_tree() and str(stamp.get_meta("fixture_id",""))==str(program.FixtureId),
                "Private print credit did not lead to the exact passport stamp"):return
        if not await capture("meet-07-passport.png"):return
        if OS.get_cmdline_user_args().has("--letter"):
            if not press_named("campaign-advance-day") or not press_named("read-annual"):return
            for i in 4:await process_frame
            var teach := OS.get_cmdline_user_args().has("--teach")
            var key := "printer-Teach" if teach else "printer-Learn"
            var decision := current_scene.find_child(key,true,false) as Button
            if not await capture("meet-08-invitation.png"):return
            if not check(decision!=null and decision.is_visible_in_tree() and root.get_visible_rect().encloses(decision.get_global_rect()),
                "Print correspondence not visible after the match"):return
            var baseline := save_state()
            if not press_named(key):return
            var sent := save_state()
            var career: Dictionary = sent.PersonalCareer
            if not check(sent.FormatVersion==200 and career.PrintLetters.size()==1 and
                career.Activities.size()==baseline.PersonalCareer.Activities.size()+1 and
                career.Activities.back().Hours==3 and career.Health==baseline.PersonalCareer.Health-6 and
                career.PrintLetters[0].Contest.Value==outcome.Record.Value and
                career.PrintLetters[0].Reply==int(teach),"Wrong time, cost or credit for the letter"):return
            if not press("Load","Загрузить") or not press_named("read-annual"):return
            for i in 4:await process_frame
            var line := current_scene.find_child("printer-sent",true,false)
            if not check(line!=null and str(line.get_meta("source"))==str(career.PrintLetters[0].Record.Value) and
                current_scene.find_child(key,true,false)==null,"No receipt after reload or the shift can be repeated"):return
            if not await capture("meet-09-exchanged.png"):return
            print("GODOT PRINT LETTER PASS ",root.size," teach=",teach," hours=3 health=6")
        print("GODOT PRINTER PASS ",root.size," author=Aida credit=1 stamp=1")
    print("GODOT FESTIVAL PASS ",root.size," category=",category," declined=",decline," fee=",fee," sides=",outcome.Hosts.size(),"/",outcome.Guests.size()," scores=",outcome.Home,"/",outcome.Away)
    quit()

func cancel_visit(program: Dictionary) -> void:
    if not press_named("nav-world") or not press_named("world-open-exchange") \
        or not press_named("exchange-open-matchday") or not press_named("matchday-cancel-travel"):
        return
    var terms := current_scene.find_child("matchday-refund-today", true, false) as Label
    if not check(terms != null and terms.text.contains("100"), "Ticket did not show the current refund"): return
    var dialog := current_scene.find_child("cancel-away-travel-dialog", true, false) as ConfirmationDialog
    if not check(dialog != null and dialog.visible and dialog.dialog_text.contains("100"),
        "Cancellation did not preview the half refund."):
        return
    if not await capture("exchange-withdrawal-confirmation.png"): return
    dialog.get_cancel_button().pressed.emit()
    await process_frame
    var opted_out := save_state()
    if not check(not opted_out["MatchdayPlans"][0].has("Cancellation"), "Keeping the booking changed its state."):
        return
    if not press_named("matchday-cancel-travel"):
        return
    dialog = current_scene.find_child("cancel-away-travel-dialog", true, false) as ConfirmationDialog
    dialog.get_ok_button().pressed.emit()
    await process_frame
    var net_paid := current_scene.find_child("matchday-net-paid", true, false) as Label
    if not check(label_contains("Away travel cancelled" if not russian else "Выезд отменён")
        and label_contains("no seats booked" if not russian else "сняла бронь мест")
        and net_paid != null and net_paid.text == "195",
        "The original ticket did not distinguish the cancelled booking, the future fixture and the net cost."):
        return
    if not await capture("exchange-withdrawal-ticket.png"):
        return
    var saved := save_state()
    var plan: Dictionary = saved["MatchdayPlans"][0]
    var cancellation: Dictionary = plan.get("Cancellation", {})
    var notices: Array = saved.get("History", []).filter(func(item): return item.get("Type") == "ExchangeTravelWithdrawal")
    if not check(notices.size() == 1 and notices[0].get("RestrictedTo", []).size() == 2
        and notices[0]["RestrictedTo"].has(program["OrganizerId"]) and notices[0]["RestrictedTo"].has(BREAKWATER)
        and not notices[0].get("RelatedEntityIds", []).has(cancellation.get("HistoryId"))
        and not notices[0].get("RelatedEntityIds", []).has(cancellation.get("RefundTransactionId")),
        "The bilateral notice did not have its own audience or linked the payer's private records."):
        return
    if not check(saved.get("FormatVersion") == 23 and cancellation.get("Refund") == 100
        and cancellation.has("RefundTransactionId") and plan.get("Cost") == 200 and saved["InternationalPrograms"][0].get("Cost") == 95,
        "Cancellation did not save the withdrawal, separate refund and both original payments."):
        return
    if not press("Load", "Загрузить") or not press_named("nav-world") \
        or not press_named("world-open-exchange") or not press_named("exchange-open-matchday") \
        or not press_named("matchday-cancellation-record"):
        return
    var proof := current_scene.find_child("archive-selected-detail", true, false) as Label
    if not check(proof != null and proof.is_visible_in_tree() and proof.text.contains("100"),
        "The reopened ticket did not lead to its dated cancellation record."):
        return
    if not await capture("exchange-withdrawal-receipt.png"): return
    if not press_named("cashbook-refunds"): return
    var rows := current_scene.find_child("cashbook-breakdown", true, false)
    var refund_id := str(cancellation.RefundTransactionId).replace("-", "")
    if not check(rows.get_child_count() == 1 and rows.get_child(0).get_meta("transaction_id") == refund_id,
        "Expected exactly one monthly travel refund"): return
    rows.get_child(0).pressed.emit()
    await process_frame
    var paper := current_scene.find_child("cashbook-payment-paper", true, false) as Control
    if not check(paper != null and paper.is_visible_in_tree() and paper.get_meta("transaction_id") == refund_id
        and paper.get_meta("paper_form") == "credit-note", "Wrong cashbook document after reload"): return
    if not await capture("exchange-credit-note.png") or not open_exchange_register(BREAKWATER):
        return
    if not check(exchange_response_shows_withdrawal(), "The invited group could not see the withdrawal before matchday."):
        return
    if not await capture("exchange-withdrawal-notice.png") or not select_group(str(program["OrganizerId"])):
        return
    for round_number in range(2):
        if not press("To next fixture", "К матчу"):
            return
    var resolved := save_state()
    var outcome: Dictionary = resolved["InternationalPrograms"][0]["Outcome"]
    if not check(outcome.get("Participants", []).is_empty() and resolved["MatchdayPlans"][0].get("Outcome") == null,
        "The cancelled booking produced participants or a matchday outcome."):
        return
    var refunds: Array = resolved.get("Transactions", []).filter(func(item): return item.get("Id") == cancellation.get("RefundTransactionId"))
    if not check(refunds.size() == 1 and refunds[0].get("Amount") == 100
        and refunds[0].get("Destination") == program["OrganizerId"], "The refund changed after play or reached another group."):
        return
    for relation in resolved.get("OrganizationRelationships", []):
        if (relation["From"] == program["OrganizerId"] and relation["To"] == BREAKWATER) \
            or (relation["From"] == BREAKWATER and relation["To"] == program["OrganizerId"]):
            if not check(relation["Trust"] == 0, "Withdrawal created attendance-based trust."):
                return
    if not open_exchange_register(str(program.OrganizerId)) or not await original_record("refund",cancellation.HistoryId):return
    if not open_exchange_register(BREAKWATER):
        return
    if not check(exchange_response_shows_withdrawal(), "The invited group did not see the withdrawal without the payer's refund."):
        return
    if not await capture("exchange-withdrawal-partner.png"):
        return
    print("GODOT EXCHANGE CANCELLATION PASS: confirm, half refund, original payments, reload, readable receipt and zero participants.")
    quit()


func original_record(key: String, expected: String) -> bool:
    await process_frame
    if not press_named("exchange-proof-"+key):return false
    for i in 3:await process_frame
    var source := current_scene.find_child("archive-open-document",true,false)
    if not check(source!=null and source.is_visible_in_tree() and str(source.get_meta("history_id",""))==expected.replace("-",""),
            "The original "+key+" record is not selected"):return false
    return await capture("exchange-source-"+key+".png")

func select_group(group_id: String) -> bool:
    var picker := current_scene.find_child("campaign-group", true, false) as OptionButton
    for index in picker.item_count:
        if picker.get_item_metadata(index) == group_id:
            picker.select(index)
            picker.item_selected.emit(index)
            return true
    return check(false, "The requested group is not selectable: " + group_id)

func open_exchange_register(group_id: String) -> bool:
    return select_group(group_id) and press_named("nav-world") \
        and press_named("world-open-exchange") and press_named("exchange-open-register")

func exchange_response_shows_withdrawal() -> bool:
    var response := current_scene.find_child("exchange-response", true, false) as Label
    var receipt := current_scene.find_child("exchange-receipt", true, false) as Label
    if response == null or receipt == null or not response.text.contains("отменила выезд" if russian else "withdrew its group travel"):
        return false
    for amount in ["95", "100", "200", "195", "295"]:
        if response.text.contains(amount) or receipt.text.contains(amount):
            return false
    return true
