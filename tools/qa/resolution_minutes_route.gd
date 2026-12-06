extends SceneTree
# Real keyboard route from a supporter's motion to the single signed source.
var ru := false
var failed := false
var film := false
var folder := ""
var path := "user://campaign-save.json"

func _initialize() -> void:
    run.call_deferred()

func need(ok: bool, why: String) -> bool:
    if not ok:
        failed = true
        push_error(why)
    return ok

func local(en: String, russian: String) -> String:
    return russian if ru else en

func named(id: String) -> Control:
    return current_scene.find_child(id, true, false) as Control

func button(en: String, russian: String) -> Button:
    for item in current_scene.find_children("*", "Button", true, false):
        if item.is_visible_in_tree() and item.text == local(en,russian): return item
    return null

func key(code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = code
        event.pressed = down
        root.push_input(event)
        await process_frame

func press(target: Button) -> bool:
    if not need(target != null and target.is_visible_in_tree() and not target.disabled, "Unavailable command " + str(target)): return false
    var activated := [false]
    target.pressed.connect(func(): activated[0] = true, CONNECT_ONE_SHOT)
    target.grab_focus()
    await key(KEY_SPACE)
    await process_frame
    return need(activated[0], "Focused action did not fire")

func shot(name: String, anchor: Control, position := 0.6) -> bool:
    if not need(anchor != null and anchor.is_visible_in_tree(), "Missing visible stage " + name): return false
    var area := named("campaign-scroll") as ScrollContainer
    if area and area.is_ancestor_of(anchor):
        area.scroll_vertical += roundi(anchor.global_position.y-area.global_position.y-area.size.y*position)
    for i in 3: await process_frame
    if not folder.is_empty() and DisplayServer.get_name() != "headless":
        await RenderingServer.frame_post_draw
        if not need(root.get_texture().get_image().save_png(folder.path_join(name + ".png")) == OK, "Could not capture " + name): return false
    if film:
        for i in 30: await process_frame
    return true

func fold(id: String) -> bool:
    var node := named(id) as FoldableContainer
    if not need(node != null and node.is_visible_in_tree(), "Missing folder " + id): return false
    if node.folded:
        node.grab_focus()
        await key(KEY_ENTER)
    return need(not node.folded, "Unable to open " + id)

func saved() -> Dictionary:
    if not await press(button("Save","Сохранить")): return {}
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
    if not need(data is Dictionary, "No saved campaign"): return {}
    return data

func gid(value: Variant) -> String:
    if value is Dictionary: value = value.get("Value", "")
    return str(value).replace("-", "").to_lower()

func select_group(group_name: String) -> bool:
    var picker := named("campaign-group") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i) == group_name:
            picker.select(i)
            picker.item_selected.emit(i)
            await process_frame
            return true
    return need(false,"Group not on file: " + group_name)

func duty_kind(i: int) -> bool:
    if not await fold("career-duties"): return false
    var kinds := named("career-duty-kind") as OptionButton
    if not need(kinds != null and i < kinds.item_count,"Missing member duty"): return false
    kinds.select(i)
    kinds.item_selected.emit(i)
    await process_frame
    return true

func observer(state: Dictionary) -> Dictionary:
    var group := gid(state.SelectedOrganizationId)
    var claims: Array = state.get("KnowledgeClaims", []).filter(func(c): return gid(c.ObserverId) == group)
    var rows := named("relationship-claims") as ItemList
    var filed := []
    for i in rows.item_count: filed.append([str(rows.get_item_metadata(i)), rows.get_item_text(i)])
    var subject := named("relationship-subject") as OptionButton
    return {"observer":group,"subject":subject.get_item_text(subject.selected),"claims":claims,"filed":filed,
        "tier":(named("relationship-tier") as Label).text,"basis":(named("relationship-basis") as Label).text,
        "public":(named("relationship-public-record") as Label).text,"known":(named("relationship-private-record") as Label).text}

func same_private_view(before: Dictionary, after: Dictionary, adopted: bool) -> bool:
    for field in ["observer", "subject", "tier", "basis", "known", "claims", "filed"]:
        if not need(before[field] == after[field], "A ballot changed observer " + field): return false
    var old_lines: PackedStringArray = before.public.split("\n")
    var new_lines: PackedStringArray = after.public.split("\n")
    if not need(old_lines.size() == new_lines.size(), "A ballot exposed an additional fact"): return false
    var changed := 0
    for i in old_lines.size():
        if old_lines[i] != new_lines[i]:
            changed += 1
            if not need(adopted and local("Stated principles","Заявленные принципы") in old_lines[i]
                and local("Stated principles","Заявленные принципы") in new_lines[i],
                "A private vote exposed something other than the adopted public principle"): return false
    return need(changed == (1 if adopted else 0), "Public principles failed to follow the formal result")

func question(data: Dictionary, id: String) -> Dictionary:
    for q in data.get("PolicyDisputes",[]):
        if gid(q.Id) == id: return q
    return {}

func latest_ballot(data: Dictionary, id: String) -> Dictionary:
    var result := {}
    for duty in data.PersonalCareer.Duties:
        if gid(duty.Subject) == id and duty.get("Ballot") is Dictionary: result = duty
    return result

func signed_minutes(id: String, duty: Dictionary, q: Dictionary, stage: String) -> bool:
    if not await select_group("Railway Terrace Group") or not await press(named("nav-group") as Button) or not await press(named("council-signed-record") as Button): return false
    var file := named("archive-open-document")
    var facts := named("archive-paper-facts") as Label
    var count: Dictionary = duty.Ballot
    var tally := local("For %d · Against %d · Abstained %d","За %d · Против %d · Воздержались %d") % [int(count.For),int(count.Against),int(count.Abstentions)]
    var day := named("archive-selected-date") as Label
    if not need(gid(file.get_meta("history_id")) == id and day.text == q.SettledOn and facts.is_visible_in_tree() and tally in facts.text
        and local("Votes required: 2","Для принятия нужно голосов: 2") in facts.text and "Elena Sokolova" in facts.text
        and local("Stay self-funded","Оставить самофинансирование") in facts.text,
        "Native minutes did not match the saved record, date, author and final aggregate: " + facts.text): return false
    return await shot(stage, file, 0.06)

func exercise() -> void:
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    if not await press(named("nav-relationships") as Button): return
    if not await press(named("relationship-inquiry") as Button): return
    var initial := observer(await saved())
    if not need(initial.claims.size() == 1 and initial.claims[0].Evidence.size() == 1 and not initial.filed.is_empty(),
        "Expected an actual one-source claim for the selected observer"): return
    if not await shot("01-observer-before",named("relationship-tier"),0.07): return
    if not await select_group("Railway Terrace Group") or not await press(named("nav-group") as Button) or not await fold("assembly-administration"): return
    if not await press(named("assembly-nominate-candidate") as Button) or not await press(named("campaign-career-mode") as Button): return
    var candidates := named("career-candidate") as OptionButton
    var elena := -1
    for i in candidates.item_count:
        if candidates.get_item_text(i).begins_with("Elena Sokolova"): elena=i
    if not need(elena>=0,"Missing the pilot's eligible member"): return
    candidates.select(elena)
    candidates.item_selected.emit(elena)
    await process_frame
    if not await press(button("Begin as Elena Sokolova","Начать за: Elena Sokolova")) or not await duty_kind(2): return
    var motion := named("career-duty-club-funded-materials") as Button
    if not await shot("02-proposal", motion) or not await press(motion): return
    var proposed := await saved()
    var q: Dictionary = proposed.PolicyDisputes.back()
    var id := gid(q.Id)
    var original_duty: Dictionary = proposed.PersonalCareer.Duties.back()
    if not need(gid(original_duty.Subject) == id and original_duty.Day == q.RaisedOn and gid(q.OrganizationId) != initial.observer and original_duty.Group.Value == q.OrganizationId,
        "Personal proposal did not file against the observer and question on the same day"): return
    if not await press(named("campaign-career-mode") as Button) or not await select_group("Railway Terrace Group") or not await press(named("nav-group") as Button): return
    if not await shot("02b-question-on-table", named("council-question"), 0.5): return
    if not await press(named("assembly-consult-action") as Button) or not await fold("assembly-participants"): return
    var consulted := await saved()
    var declarations: Array = question(consulted,id).DeclaredStances
    var nonvoters := named("council-without-vote")
    if not need(not declarations.is_empty() and nonvoters != null and nonvoters.is_visible_in_tree(),"Declarations or nonvoting participant missing"): return
    if not await shot("03-declarations",named("council-table"),0.08) or not await shot("03b-nonvoter",nonvoters,0.7): return
    var settled := {}
    var decided := {}
    var ballot := {}
    for position in ["For","Against"]:
        if not await press(button("+7 days","+7 дней")) or not await select_group("North Stand Collective") or not await press(named("nav-relationships") as Button): return
        var before := observer(await saved())
        if not await press(named("campaign-career-mode") as Button) or not await duty_kind(4): return
        var cast := named("career-duty-vote-"+position) as Button
        if not await shot("04-ballot-"+position.to_lower(), cast) or not await press(cast): return
        settled = await saved()
        decided = question(settled,id)
        ballot = latest_ballot(settled,id)
        if not need(not ballot.is_empty() and ballot.Day == settled.CurrentDate, "Ballot not filed on the current day"): return
        if not await shot("05-ballot-result-"+position.to_lower(), named("career-ballot-receipt")): return
        if not await press(named("campaign-career-mode") as Button) or not await select_group("North Stand Collective") or not await press(named("nav-relationships") as Button): return
        var after := observer(await saved())
        if not same_private_view(before,after,decided.get("SettledOn") != null): return
        if decided.get("SettledOn") != null: break
    if not need(decided.get("SettledOn") == ballot.Day and decided.get("SettledPosition") != null,"No genuine majority was reached"): return
    var group: Dictionary = settled.Organizations.filter(func(g): return g.Id == decided.OrganizationId)[0]
    var candidate: Dictionary = settled.MembershipCandidacies.filter(func(c): return c.OrganizationId == group.Id)[0]
    var votes: Dictionary = ballot.Ballot
    if not need(group.Members.get(candidate.CharacterId) == 0 and group.Members.size() == 3 and
        int(votes.For + votes.Against + votes.Abstentions) == 2 and int(votes.Against) == 2 and
        declarations.all(func(d): return d.CharacterId != candidate.CharacterId),
        "The candidate must remain in the group without a recorded declaration or third ballot"): return
    var record := gid(decided.SettledHistoryId)
    var source: Array = settled.History.filter(func(h): return gid(h.Id) == record)
    if not need(source.size()==1 and source[0].Type=="PolicySettled" and source[0].Date==decided.SettledOn and
        gid(decided.RaisedHistoryId)!=record and gid(ballot.Record)!=record and gid(original_duty.Record)!=record,
        "Settlement was confused with the proposal or personal ballot receipt"): return
    if not await shot("06-observer-after",named("relationship-tier"),0.07) or not await signed_minutes(record,ballot,decided,"07-signed-minutes"): return
    if (await saved()).is_empty(): return
    var stamp := named("campaign-date-record") as Label
    var filed_day := stamp.text
    if not await press(button("+1 day","+1 день")) or not need(stamp.text != filed_day, "Live date did not advance beyond the saved file"): return
    if not await press(button("Load","Загрузить")): return
    var status := named("campaign-status") as Label
    var deadline := Time.get_ticks_msec() + 30000
    while status.text != local("Campaign loaded.","Кампания загружена.") and Time.get_ticks_msec() < deadline:
        await process_frame
    if not need(status.text == local("Campaign loaded.","Кампания загружена.") and stamp.text == filed_day,
        "Load did not bring the live calendar back to the filed day"): return
    var reloaded := await saved()
    if not need(question(reloaded,id)==decided and latest_ballot(reloaded,id)==ballot and reloaded.PersonalCareer.Duties.has(original_duty),
        "Loading changed the filed proposal, final ballot, outcome, declarations or dates"): return
    if not await signed_minutes(record,ballot,decided,"08-reloaded-minutes"): return
    if not await press(named("nav-group") as Button): return
    var relation := named("assembly-relations-club-funded-materials") as Button
    if not need(relation != null and gid(relation.get_meta("dispute_id","")) == id, "Relationship action belongs to a different motion"): return
    if not await press(relation): return
    var internal := named("relationship-policy-"+id)
    var minutes := named("relationship-minutes-"+id) as Button
    if not need(internal != null and internal.is_visible_in_tree() and minutes != null and gid(minutes.get_meta("history_id",""))==record,
        "Group's relationship register linked a different resolution"): return
    if not await shot("09-issuer-declarations",internal,0.1) or not await press(minutes): return
    if not need(gid(named("archive-open-document").get_meta("history_id",""))==record,"Cross-reference opened another archive document"): return

    print("GODOT RESOLUTION MINUTES PASS ", local("EN","RU"), " proposal=",id," proposed=",decided.RaisedOn,
        " declarations=",declarations.size()," ballot_receipt=",gid(ballot.Record)," tally=",JSON.stringify(ballot.Ballot),
        " settled=",decided.SettledOn," outcome=",decided.SettledPosition," signed=",record,
        " observer=",initial.observer," subject=",initial.subject," initial evidence=",initial.claims[0].Evidence.size()," tier=",initial.tier)

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    film = OS.get_cmdline_user_args().has("--film")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    var isolated := "terrace-codex-resolution-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",isolated)
    if not need(ProjectSettings.globalize_path(path).get_base_dir().get_file()==isolated and not FileAccess.file_exists(path),"Unsafe save path"):
        quit(1)
        return
    await exercise()
    if failed: quit(1)
    else: root.close_requested.emit()
