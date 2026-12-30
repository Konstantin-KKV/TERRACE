extends SceneTree

var ru := false
var failed := false

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, message: String) -> bool:
    if not ok:
        push_error(message)
        failed = true
    return ok

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func key(code: Key) -> void:
    for down in [true, false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event)
        await process_frame

func activate(id: String) -> bool:
    var button := named(id) as Button
    if not check(button != null and button.is_visible_in_tree() and not button.disabled, "Unavailable action " + id):
        return false
    button.grab_focus()
    await key(KEY_SPACE)
    await process_frame
    return true

func shot(name: String) -> void:
    await process_frame
    await process_frame
    var folder := OS.get_environment("TERRACE_CAPTURE_DIR")
    if folder != "" and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        check(root.get_texture().get_image().save_png(folder.path_join(name + ".png")) == OK, "Could not capture assembly")

func first_view(id: String) -> bool:
    var target := named(id)
    return check(target != null and target.is_visible_in_tree() and root.get_visible_rect().has_point(target.get_global_rect().get_center()), "Outside first viewport: " + id)

# Geometry-only stress. Duplicate visual controls inside a disposable scene, never edit membership.
func seat_geometry() -> void:
    var people := named("assembly-front-people")
    for total in [2,4,6,8,12,16]:
        while people.get_child_count() < total:
            var sample := people.get_child(people.get_child_count()%2).duplicate(0) as Control
            people.add_child(sample)
        for i in 3: await process_frame
        people.resized.emit()
        for i in 4: await process_frame
        var bounds: Array[Rect2] = []
        for member in people.get_children():
            var rect: Rect2 = member.get_global_transform() * Rect2(Vector2.ZERO, member.size)
            if not check(people.get_global_rect().encloses(rect), "Seat outside table at "+str(total)):return
            for other in bounds:
                if not check(not other.intersects(rect.grow(3)), "Seat collision at "+str(total)):return
            bounds.append(rect)
        await shot("geometry-"+str(total))
    print("GODOT SEATING GEOMETRY PASS 2 4 6 8 12 16")

func set_scale() -> void:
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
    await process_frame
    await process_frame
    print("Assembly presentation factor ", root.content_scale_factor, " at ", root.size)

func pointer(id: String) -> bool:
    var target := named(id)
    if not first_view(id): return false
    var where := target.get_global_rect().get_center()
    var motion := InputEventMouseMotion.new()
    motion.position = where
    motion.global_position = where
    root.push_input(motion, true)
    for down in [true, false]:
        var event := InputEventMouseButton.new()
        event.button_index = MOUSE_BUTTON_LEFT
        event.position = where
        event.global_position = where
        event.pressed = down
        root.push_input(event,true)
        if down and not check(root.gui_get_hovered_control() == target, "Pointer hit another control"):
            return false
    await process_frame
    await process_frame
    return true

func press_text(en: String, russian: String) -> bool:
    for button in current_scene.find_children("*","Button",true,false):
        if button.is_visible_in_tree() and button.text == (russian if ru else en):
            button.grab_focus()
            await key(KEY_SPACE)
            return true
    return check(false,"Unavailable command " + en)

func select_railway() -> bool:
    var choice := named("campaign-group") as OptionButton
    for i in choice.item_count:
        if str(choice.get_item_metadata(i)) == "20000000-0000-0000-0000-000000000002":
            choice.select(i)
            choice.item_selected.emit(i)
            await process_frame
            return true
    return check(false,"Missing Railway Terrace Group")

func duty(index: int) -> bool:
    var cover := named("career-duties") as FoldableContainer
    if cover.folded:
        cover.grab_focus()
        await key(KEY_ENTER)
    var select := named("career-duty-kind") as OptionButton
    select.select(index)
    select.item_selected.emit(index)
    await process_frame
    return check(not cover.folded,"Duties folder unavailable")

func reload_decision() -> bool:
    if not await press_text("Save", "Сохранить") or not await press_text("Load", "Загрузить"):
        return false
    var status := named("campaign-status") as Label
    var loaded := "Кампания загружена." if ru else "Campaign loaded."
    var deadline := Time.get_ticks_msec() + 20000
    while status.text != loaded and Time.get_ticks_msec() < deadline:
        await process_frame
    if not check(status.text == loaded, "Decision failed to reload"): return false
    if not await select_railway(): return false
    return await activate("nav-group")

func ballot_story() -> void:
    if not await select_railway() or not await activate("campaign-career-mode"): return
    var person := named("career-candidate") as OptionButton
    var elena := -1
    for i in person.item_count:
        if person.get_item_text(i).begins_with("Елена Соколова" if ru else "Elena Sokolova"): elena = i
    if not check(elena >= 0,"Elena missing"): return
    person.select(elena)
    person.item_selected.emit(elena)
    await process_frame
    if not await activate("application-start") or not await duty(2): return
    if not await activate("career-duty-club-funded-materials") or not await activate("campaign-career-mode"): return
    if not await select_railway() or not await activate("nav-group") or not await activate("assembly-consult-action"): return
    for position in ["For","Against"]:
        if not await press_text("+7 days","+7 дней") or not await activate("campaign-career-mode") or not await duty(4): return
        if not await activate("career-duty-vote-"+position) or not await activate("campaign-career-mode"): return
        if not await select_railway() or not await activate("nav-group"): return
        if position == "For":
            var tally := named("council-recorded-ballot") as Label
            if not check(tally.is_visible_in_tree() and ("За 1 · Против 1" if ru else "For 1 · Against 1") in tally.text, "Missing tied aggregate from the filed ballot: "+tally.text): return
            var filed := tally.text
            if not await reload_decision(): return
            if not check((named("council-recorded-ballot") as Label).text == filed and named("council-recorded-ballot").is_visible_in_tree(), "Tie lost on reload"): return
            await shot("08-ballot-tied")
        else:
            if not await reload_decision(): return
            var record := named("council-signed-record")
            if not check(record != null and record.is_visible_in_tree() and not named("council-recorded-ballot").is_visible_in_tree(), "Signed minutes did not replace the open question"): return
            (named("campaign-scroll") as ScrollContainer).ensure_control_visible(record)
            await shot("09-settled-question")
            if not await activate("read-minutes"): return
            var book := named("council-page")
            var deciding := false
            for line in book.find_children("*", "Label", true, false):
                if ("За 0 · Против 2" if ru else "For 0 · Against 2") in line.text: deciding = true
            if not check(deciding and book.find_children("minutes-record-*", "Button", true, false).size() == 1, "Minute book lost the deciding ballot"): return
            await shot("09b-minute-book")
            if not await activate("council-back") or not await activate("council-signed-record"): return
            var facts := named("archive-paper-facts") as Label
            if not check(facts != null and facts.is_visible_in_tree() and ("За 0 · Против 2" if ru else "For 0 · Against 2") in facts.text, "Minutes lack the actual deciding count"): return
            await shot("10-signed-minutes")
    print("GODOT ASSEMBLY TABLE PASS ", "RU" if ru else "EN", " tied then settled")

func council_stress() -> void:
    if not await select_railway() or not await press_text("Save","Сохранить"): return
    var path := "user://campaign-save.json"
    var raw := FileAccess.get_file_as_string(path)
    var additional := "30000000-0000-0000-0000-000000000005"
    var voter := "30000000-0000-0000-0000-000000000004"
    var long_name := "Валентина Александровна Рождественская-Волконская" if ru else "Valentina Alexandra Rozhdestvenskaya-Volkonskaya"
    # Preserve the save's integer/decimal representation. Only two exact, validated JSON tokens are substituted.
    var roster_key := RegEx.new()
    roster_key.compile('"'+voter+'"\\s*:\\s*3(?=\\s*})')
    var match_roster := roster_key.search(raw)
    var character_name := '"Elena Sokolova"'
    if not check(match_roster != null and roster_key.search_all(raw).size()==1 and raw.count(character_name)==1,"Unexpected pilot roster layout"): return
    var replacement := match_roster.get_string() + ',"' + additional + '":2'
    raw = raw.left(match_roster.get_start()) + replacement + raw.substr(match_roster.get_end())
    raw = raw.replace(character_name, JSON.stringify(long_name))
    var out := FileAccess.open(path,FileAccess.WRITE)
    out.store_string(raw)
    out.close()
    if not await press_text("Load","Загрузить"): return
    var status := named("campaign-status") as Label
    var deadline := Time.get_ticks_msec() + 15000
    while status.text != ("Кампания загружена." if ru else "Campaign loaded.") and Time.get_ticks_msec() < deadline:
        await process_frame
    if not check(status.text == ("Кампания загружена." if ru else "Campaign loaded."),"Invalid isolated edge-case fixture: "+status.text): return
    if not await select_railway() or not await activate("nav-group"): return
    var people := named("assembly-front-people")
    var observed := {}
    for entry in people.get_children():
        observed[str(entry.get_meta("seat_member"))] = entry.get_meta("may_vote")
    var voter_name := named("council-member-"+voter) as Button
    if not check(observed.size()==3 and observed.get(voter)==true and observed.get(additional)==false and
        voter_name.text == long_name and voter_name.tooltip_text == long_name and voter_name.autowrap_mode == TextServer.AUTOWRAP_WORD_SMART,
        "Formal council seats or long-name display are incorrect"): return
    voter_name.grab_focus()
    if not first_view("assembly-raise-club-funded-materials"): return
    await shot("11-long-name")
    if not await activate("council-open-roll"): return
    var nonvoters := named("council-without-vote")
    if not check(nonvoters != null and nonvoters.find_children("*","Button",true,false).size()==1,"Unseated full member missing from register"): return
    (named("campaign-scroll") as ScrollContainer).ensure_control_visible(nonvoters)
    await shot("12-council-seats")
    print("GODOT ASSEMBLY TABLE PASS ", "RU" if ru else "EN", " long name and unseated full member")

# Exercise the real governance view after loading isolated campaign fixtures, not a duplicated UI.
func participant_id(n: int) -> String:
    return "34000000-0000-0000-0000-%012d" % n

func participant_name(n: int) -> String:
    return ("Участник %03d Петров" if ru else "Member %03d Peters") % n

func roster_fixture(baseline: String,total: int) -> String:
    var voter := "30000000-0000-0000-0000-000000000004"
    var key_pattern := RegEx.new()
    key_pattern.compile('"'+voter+'"\\s*:\\s*3(?=\\s*})')
    var record_pattern := RegEx.new()
    record_pattern.compile('\\{\\s*"Id"\\s*:\\s*"'+voter+'"\\s*,\\s*"Name"\\s*:\\s*"Elena Sokolova"[^{}]*\\}')
    if not check(key_pattern.search_all(baseline).size()==1 and record_pattern.search_all(baseline).size()==1, "Pilot roster fixture changed"): return ""
    var roster_key := key_pattern.search(baseline).get_string()
    var record := record_pattern.search(baseline).get_string()
    # Keep stored numeric precision intact while cloning the public member record.
    var roster := roster_key
    var members := record
    for i in range(3,total+1):
        var subject := participant_id(i)
        roster += ',"' + subject + '":2'
        members += "," + record.replace(voter,subject).replace("Elena Sokolova",participant_name(i))
    return baseline.replace(roster_key,roster).replace(record,members)

func size_roll() -> void:
    if not await select_railway() or not await press_text("Save","Сохранить"): return
    var path := "user://campaign-save.json"
    var baseline := FileAccess.get_file_as_string(path)
    var initials := 0
    for total in [10,50,200]:
        var fixture := roster_fixture(baseline,total)
        if fixture.is_empty(): return
        var subject := participant_id(total)
        var term := participant_name(total)
        var file := FileAccess.open(path,FileAccess.WRITE)
        file.store_string(fixture)
        file.close()
        if not await press_text("Load","Загрузить"): return
        var status := named("campaign-status") as Label
        var deadline := Time.get_ticks_msec()+15000
        var loaded := "Кампания загружена." if ru else "Campaign loaded."
        while status.text != loaded and Time.get_ticks_msec()<deadline: await process_frame
        if not check(status.text == loaded,"Invalid isolated group: "+status.text): return
        if not await select_railway() or not await activate("nav-group"): return
        await shot("18-desk-%03d" % total)
        if not await activate("council-find-person"): return
        if not check(root.gui_get_focus_owner()==named("council-roll-search"),"Find did not focus the live roll"):return
        var tally := named("council-roll-count") as Label
        var rows := named("council-roll-rows")
        if not check(tally != null and tally.get_meta("members") == total and rows.find_children("council-row-*","HBoxContainer",true,false).size()==6,
            "Register did not load exactly "+str(total)+" members on bounded pages"): return
        var scroll := named("campaign-scroll") as ScrollContainer
        scroll.ensure_control_visible(named("council-roll-search"))
        scroll.scroll_vertical += roundi(named("council-roll-search").global_position.y - scroll.global_position.y) - 5
        await shot("19-roll-%03d" % total)
        if not await pointer("council-roll-next") or not check(tally.get_meta("page")==1, "Cannot reach second page"): return
        var vote := named("council-roll-vote") as OptionButton
        for index in [1,2]:
            vote.select(index)
            vote.item_selected.emit(index)
            await process_frame
            if not check(tally.get_meta("matches") == (2 if index==1 else total-2) and tally.get_meta("page")==0,"Incorrect formal voters"): return
            for row in rows.find_children("council-row-*","HBoxContainer",true,false):
                if not check(row.get_meta("may_vote")== (index==1), "Incorrect seat"): return
        var sort := named("council-roll-sort") as OptionButton
        sort.select(1)
        sort.item_selected.emit(1)
        var first := named("council-row-"+participant_id(3))
        if not check(first!=null and first.get_index()==0,"Name sort lost the first unseated member"):return
        var portrait := first.find_children("*","TextureRect",true,false)[0] as TextureRect
        if not check(portrait.get_meta("portrait_kind")=="initials","A generated member borrowed another person's photo"):return
        var ink := hash(portrait.texture.get_image().get_data())
        if not check(initials==0 or ink==initials,"An existing member changed identity after loading"):return
        initials = ink
        var search := named("council-roll-search") as LineEdit
        search.grab_focus()
        search.text = term.to_lower()
        search.text_changed.emit(search.text)
        await process_frame
        var target := "council-profile-member-" + subject
        if not check(tally.get_meta("matches")==1 and named(target)!=null,"Unable to locate the last member"): return
        if not await activate(target): return
        var profile := named("assembly-member-list") as ItemList
        if not check(profile.is_visible_in_tree() and profile.get_selected_items().size()==1 and profile.get_item_metadata(profile.get_selected_items()[0])==subject,"Wrong member dossier"): return
        await key(KEY_ESCAPE)
        if not check(root.gui_get_focus_owner()==named(target) and search.text==term.to_lower(), "Lost filter and seat after reading profile"): return
        if not await activate("council-return-to-question"):return
        if total==200:
            if not await activate("read-constitution"):return
            var rule := named("assembly-governance-kind") as OptionButton
            rule.select(2)
            rule.item_selected.emit(2)
            if not await press_text("Adopt governance", "Изменить порядок управления"):return
            if named("council-back").is_visible_in_tree() and not await activate("council-back"):return
        if not await activate("assembly-raise-club-funded-materials"):return
        if not await activate("council-open-roll"):return
        var position := named("council-roll-position") as OptionButton
        if not check(position!=null and position.is_visible_in_tree(),"Public stance filter unavailable on an open motion"):return
        if total==200:
            vote = named("council-roll-vote") as OptionButton
            vote.select(1)
            vote.item_selected.emit(1)
            if not check(named("council-roll-count").get_meta("matches")==200,"Democratic assembly lost eligible voters"):return
            await shot("21-ballot-200")
        position.select(4)
        position.item_selected.emit(4)
        await process_frame
        if not check(named("council-roll-count").get_meta("matches")>=total-2,"Unstated members lost on election filter"):return
        for chapter in ["overview","culture","records","museum","matchday"]:
            if not await activate("nav-"+chapter):return
            if not check((named("nav-"+chapter) as Button).button_pressed, "Large membership broke "+chapter):return
            if chapter=="matchday":
                var fixtures := named("fixture-binding").find_children("*","Button",true,false).filter(func(b):return b.has_meta("fixture_id"))
                if not check(fixtures.size()>=2,"Missing away fixture"):return
                fixtures[1].grab_focus()
                await key(KEY_SPACE)
                await process_frame
            await shot("20-%s-%03d" % [chapter,total])
        print("GODOT REGISTER SIZE ",total," OK")
    print("GODOT REGISTER PASS ", "RU" if ru else "EN", " 10 50 200")

func council_pages() -> void:
    var seat := named("assembly-front-people").get_child(1)
    var member := "council-member-" + str(seat.get_meta("seat_member"))
    if not await activate(member): return
    var roster := named("assembly-member-list") as ItemList
    if not check(named("council-back").is_visible_in_tree() and roster.is_visible_in_tree() and roster.get_selected_items().size() == 1
        and roster.get_item_metadata(roster.get_selected_items()[0]) == seat.get_meta("seat_member"), "Charter failed to select the chosen participant"): return
    await shot("13-charter")
    await key(KEY_ESCAPE)
    if not check(root.gui_get_focus_owner() == named(member), "Charter lost the original seat"): return
    var pages := {"leadership":"leadership-consent-terms", "admissions":"admissions-file", "branches":"branch-office", "minutes":"minutes-to-agenda"}
    for page in pages:
        if not await activate("read-" + page): return
        var root_control := named(pages[page])
        if not check(root_control != null and root_control.is_visible_in_tree() and not named("council-summary").is_visible_in_tree(), "Missing council page " + page): return
        await shot("14-"+page)
        if page == "branches":
            var founders := named("branch-founder-requirements") as Label
            if not check(founders.is_visible_in_tree() and "3" in founders.text and "0" in founders.text, "Missing local founder requirements"): return
            if not await activate("branch-open-admissions"): return
            if not check(named("admissions-file").is_visible_in_tree(), "Branch recruitment shortcut did not open the correct list"): return
    if not await activate("minutes-review-club-funded-materials"): return
    if not check(root.gui_get_focus_owner() == named("assembly-raise-club-funded-materials"), "Blank minute book did not return to selected initiative"): return
    if not await activate("assembly-raise-club-funded-materials"): return
    var title := (named("council-question") as Label).text
    if not await activate("read-minutes"): return
    var indexed := false
    for line in named("council-page").find_children("*", "Label", true, false):
        if line.text == title: indexed = true
    if not check(indexed, "Visible open motion is missing from minutes"): return
    await shot("15-minutes-open")
    if not await activate("minutes-to-agenda"): return
    if not check(root.gui_get_focus_owner() == named("assembly-consult-action"), "Returning from the minutes lost the motion"): return
    print("GODOT ASSEMBLY PAGES PASS ", "RU" if ru else "EN")

func council_governance() -> void:
    if not check(("Голосование участников" if ru else "Democratic") in (named("council-eligibility") as Label).text,
            "Expected the pilot majority rule on the initial agenda"): return
    if not await activate("read-constitution"): return
    var selector := named("assembly-governance-kind") as OptionButton
    selector.select(0)
    selector.item_selected.emit(0)
    if not await press_text("Adopt governance", "Изменить порядок управления"): return
    if named("council-back").is_visible_in_tree() and not await activate("council-back"): return
    var rule := (named("council-decision-rule") as Label).text
    if not check(("руководитель решает сам" if ru else "leader in office decides") in rule, "Leader decision missing: " + rule): return
    for person in named("assembly-front-people").get_children():
        if not check(person.get_meta("may_vote") == false, "Leader-only decision incorrectly granted voting rights"): return
    await shot("16-leader")
    if not await activate("assembly-raise-club-funded-materials") or not await activate("assembly-review-action"): return
    if not await activate("read-leadership"): return
    var terms := named("leadership-consent-terms") as Label
    if not check(terms.is_visible_in_tree() and terms.text == rule, "Leadership terms conflict with the selected charter"): return
    await shot("17-leader-terms")
    print("GODOT ASSEMBLY GOVERNANCE PASS ", "RU" if ru else "EN")

func declared_undecided() -> void:
    change_scene_to_file(str(ProjectSettings.get_setting("application/run/main_scene")))
    await scene_changed
    var format := named("start-format") as OptionButton
    format.select(format.get_item_index(2))
    (named("start-new") as Button).pressed.emit()
    await scene_changed
    await set_scale()
    var picker := named("campaign-group") as OptionButton
    var selected := false
    for index in picker.item_count:
        if picker.get_item_text(index) == "Brow End":
            picker.select(index)
            picker.item_selected.emit(index)
            selected = true
            break
    if not check(selected, "Missing Veyland group"):
        return
    await activate("nav-group")
    if not await activate("assembly-raise-club-funded-materials") or not await activate("assembly-consult-action"):
        return
    var declared := named("council-position-uncommitted")
    if not check(declared != null and declared.find_children("council-seat-*", "PanelContainer", true, false).size() > 0,
        "Consultation did not record an undecided position"):
        return
    check((named("council-declared-count") as Label).text.contains("3"), "Voting member projection changed")
    check(named("council-public-undecided").get_meta("count") > 0, "Undecided missing in public summary")
    await shot("07-declared-undecided")
    print("GODOT ASSEMBLY TABLE PASS ", "RU" if ru else "EN", " declared undecided")

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var nonvoter := OS.get_cmdline_user_args().has("--nonvoter")
    var dir := "terrace-council-table-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", dir)
    if not check(ProjectSettings.globalize_path("user://campaign-save.json").get_base_dir().get_file() == dir, "Unsafe save directory"):
        quit(1)
        return
    if OS.get_cmdline_user_args().has("--undecided"):
        await declared_undecided()
        quit(1 if failed else 0)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    await set_scale()
    if OS.get_cmdline_user_args().has("--ballots"):
        await ballot_story()
        quit(1 if failed else 0)
        return
    if OS.get_cmdline_user_args().has("--size-roll"):
        await size_roll()
        quit(1 if failed else 0)
        return
    if OS.get_cmdline_user_args().has("--council-stress"):
        await council_stress()
        quit(1 if failed else 0)
        return
    await activate("nav-group")
    if OS.get_cmdline_user_args().has("--council-governance"):
        await council_governance()
        quit(1 if failed else 0)
        return
    if OS.get_cmdline_user_args().has("--council-pages"):
        await council_pages()
        quit(1 if failed else 0)
        return
    if OS.get_cmdline_user_args().has("--seat-geometry"):
        await seat_geometry()
        quit(1 if failed else 0)
        return
    if nonvoter:
        var admin := named("assembly-administration") as FoldableContainer
        admin.grab_focus()
        await key(KEY_ENTER)
        if not check(not admin.folded, "Unable to open the recruitment register") or not await activate("assembly-nominate-candidate"):
            quit(1)
            return
        admin.grab_focus()
        await key(KEY_ENTER)
        await activate("nav-group")
    var photo := named("council-meeting-photo") as TextureRect
    var without_kit := OS.get_cmdline_user_args().has("--without-local-kit")
    var face := photo.texture if photo != null else null
    var expected_art := face != null and (face.resource_path == "res://art/room-informal.jpg" if without_kit else
        face is AtlasTexture and (face as AtlasTexture).region == Rect2(209,154,1034,277))
    var room_path := OS.get_environment("TERRACE_DEV_LIBRARY").path_join("phase5/05_ENVIRONMENT_ASSETS/meeting-room.png")
    if not without_kit and OS.get_environment("TERRACE_DEV_LIBRARY").is_absolute_path() and FileAccess.file_exists(room_path):
        var reference := Image.load_from_file(room_path)
        expected_art = face != null and reference != null and face.get_image().get_data() == reference.get_data()
    if not check(expected_art, "Meeting room source or crop wrong"):
        quit(1)
        return
    first_view("council-meeting-photo")
    first_view("council-decision-rule")
    first_view("assembly-raise-club-funded-materials")
    var people := named("assembly-front-people")
    check(people.get_child_count() == (3 if nonvoter else 2), "Wrong group roster size")
    var boxes: Array[Rect2] = []
    for participant in people.get_children():
        # Global rect ignores rotation. Transform the four corners into a screen-space bounding box.
        var rect: Rect2 = participant.get_global_transform() * Rect2(Vector2.ZERO, participant.size)
        check(named("council-stage").get_global_rect().encloses(rect), "Seat outside meeting")
        for previous in boxes:
            check(not previous.intersects(rect), "Overlapping meeting seats")
        boxes.append(rect)
        var seat_face := participant.get_child(0) as TextureRect
        check(seat_face != null and seat_face.texture != null and seat_face.is_visible_in_tree() and seat_face.get_meta("portrait_id") == participant.get_meta("seat_member") and Rect2(Vector2.ZERO, participant.size).encloses(seat_face.get_rect()), "Seat portrait identity or bounds")
        var profile := named("council-member-" + str(participant.get_meta("seat_member"))) as Button
        profile.grab_focus()
        await process_frame
        check((named("council-speaker-name") as Label).text == profile.text, "Speaker did not follow keyboard focus")
        var standing:=named("council-speaker-standing") as Label
        if participant.get_meta("may_vote"):
            var evidence:=standing.tooltip_text
            check(("Статус в группе" if ru else "Standing") in evidence and
                "+" in evidence and not "ActiveMember" in evidence and
                not "RegularMember" in evidence and (not ru or not "Leadership ability" in evidence)
                and evidence==standing.accessibility_description, "Authority evidence missing or untranslated "+evidence)
    var readers := named("assembly-participants") as FoldableContainer
    check(readers.folded, "Detailed participants sheet began open")
    await shot("03-candidate" if nonvoter else "01-no-question")
    if "--compare-terms" in OS.get_cmdline_user_args():
        var margin:=named("council-settlement-margin") as Label
        for policy in ["open-terrace-admission","terrace-neutrality","club-funded-materials"]:
            var motion:=named("assembly-raise-"+policy) as Button
            if not check(motion and margin,"Missing motion "+policy):return
            motion.grab_focus()
            for tick in 5:await process_frame
            var words:String=motion.tooltip_text
            if not check(margin.text==words and motion.accessibility_description==words and
                (("о" in words) if ru else (" " in words)) and motion.has_focus(),"Inaccessible terms "+policy):return
            if policy=="club-funded-materials" and not check("60" in words and "140" in words and "28" in words,"No quote"):return
            if not first_view("council-settlement-margin"):return
            await shot("preview-"+policy)
    await activate("assembly-raise-club-funded-materials")
    first_view("council-question")
    var current:=(named("council-settlement-margin") as Label).text
    if not check("60" in current and "140" in current and "28" in current and
        ("Сначала платим сами" if ru else "Pay up front") in current,
        "A retired preview overwrote the current motion "+current):return
    var known := 0
    for key in ["for", "against", "undecided", "silent"]:
        var cell := named("council-public-" + key)
        if not check(cell != null and cell.is_visible_in_tree(), "Missing declaration category " + key): return
        known += int(cell.get_meta("count"))
    check(known == 2, "Public positions should cover the two authority members")
    var statements:=(named("assembly-statements-body") as Label).text
    check(statements.split("\n").size()==known and not "has not said" in statements and
        ("Михаил Орлов" if ru else "Mikhail Orlov") in statements and
        ("Аида Каримова" if ru else "Aida Karimova") in statements,"Public roll inconsistent "+statements)
    print("P91 DECLARATIONS ",statements.replace("\n"," / "))
    if not nonvoter:
        check(named("council-public-against").get_meta("count") == 1 and named("council-public-silent").get_meta("count") == 1, "Silence confused with opposition")
    first_view("council-next-actions")
    check(root.gui_get_focus_owner() == named("assembly-consult-action"), "The action replacing the raised question did not receive focus")
    if not nonvoter:
        check(named("council-position-silent").find_children("council-seat-*", "PanelContainer", true, false).size() == 1, "The undeclared pilot member was lost")
        check(named("council-position-against").find_children("council-seat-*", "PanelContainer", true, false).size() == 1, "The declared pilot opponent was lost")
    else:
        check(named("council-without-vote") != null and named("council-without-vote").get_child_count() == 2, "New member missing from nonvoting record")
    await shot("04-candidate-question" if nonvoter else "02-open-question")
    await pointer("council-open-roll")
    if not check(not readers.folded and root.gui_get_focus_owner() == named("council-return-to-question"), "Pointer did not open the roll with a keyboard return"):
        quit(1)
        return
    await key(KEY_SPACE)
    if not check(readers.folded and root.gui_get_focus_owner() == named("council-open-roll"), "Keyboard return lost agenda focus"):
        quit(1)
        return
    if not await activate("council-open-roll") or not check(not readers.folded, "Keyboard did not reopen participant record"):
        quit(1)
        return
    var scroll := named("campaign-scroll") as ScrollContainer
    var record := named("council-without-vote") if nonvoter else named("council-position-silent")
    if not check(record != null, "Missing authoritative participant register"):
        quit(1)
        return
    scroll.ensure_control_visible(record)
    await shot("06-nonvoting-record" if nonvoter else "05-silence-record")
    if not failed: print("GODOT ASSEMBLY TABLE PASS ", "RU" if ru else "EN", " nonvoter=" ,nonvoter," privateKit=",not without_kit)
    quit(1 if failed else 0)
