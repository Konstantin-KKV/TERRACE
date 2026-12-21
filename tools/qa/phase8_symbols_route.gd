extends "phase8_circuit_route.gd"

func option_key(key: String, delta: int) -> bool:
    var field := named_control(key) as OptionButton
    if not check(field!=null and field.is_visible_in_tree() and not field.disabled,"Missing choice "+key):return false
    var expected := field.selected + delta
    field.grab_focus()
    for i in 3:await process_frame
    await key_in(root,KEY_SPACE)
    for i in 40:
        if field.get_popup().visible and field.get_popup().has_focus():break
        await process_frame
    var menu:=field.get_popup()
    if not check(menu.visible and menu.has_focus() and expected>=0 and expected<menu.item_count,
        "Menu closed or target unavailable "+key):return false
    # Opening the native popup may focus the row under the desktop pointer.
    # Inspect the actual highlighted item before committing a single selection.
    for i in menu.item_count+2:
        if menu.get_focused_item()==expected:break
        row_key(KEY_UP if menu.get_focused_item()>expected else KEY_DOWN)
    if not check(menu.visible and menu.get_focused_item()==expected,
        "Unreachable item "+key+" focus="+str(menu.get_focused_item())+" wanted="+str(expected)):return false
    row_key(KEY_ENTER)
    for i in 16:await process_frame
    var changed := named_control(key) as OptionButton
    return check(changed!=null and changed.selected==expected,"Value lost "+key)

# Keep navigation and confirmation in the same window input batch so
# a desktop hover cannot move the selection after checking the focused row.
func row_key(code:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=code
        root.push_input(event,true)

func run() -> void:
    var profile := "terrace-symbols-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    (named_control("start-setup") as FoldableContainer).folded = false
    var format := named_control("start-format") as OptionButton
    var berezina:=OS.get_cmdline_user_args().has("--berezina")
    format.select(format.get_item_index(10 if berezina else 4))
    format.item_selected.emit(format.selected)
    (named_control("start-seed") as LineEdit).text = "99"
    for tick in 4:await process_frame
    if not await click("start-home-end",true):return
    for tick in 3:await process_frame
    var panel := named_control("start-directory") as Window
    var query := named_control("directory-filter") as LineEdit
    var flag := named_control("directory-official") as TextureRect
    var seal := named_control("directory-union") as TextureRect
    if not check(flag!=null and seal!=null,"Missing directory emblem controls"):return
    if berezina:
        await by_symbols(panel,flag)
        return
    await type_query(panel,"zzzz")
    if not check(not flag.visible and not seal.visible,"Stale labels on an empty result"):return
    query.select_all()
    await type_query(panel,"Belvarre")
    if not check(flag.texture!=null and flag.get_meta("plate")=="symbol/lorvenne-01","Lorvenne flag missing"):return
    query.select_all()
    await type_query(panel,"Puerto Calandra")
    if not check(flag.texture!=null and flag.get_meta("plate")=="symbol/serrandia-01" and
        seal.texture!=null and seal.get_meta("plate")=="symbol/union-ports-01","Wrong geography or association"):return
    if not await capture("01-register.png"):return
    (named_control("directory-choose") as Button).grab_focus()
    await key_in(panel,KEY_ENTER)
    for tick in 4:await process_frame
    if not await click("start-new",true):return
    for tick in 15:await process_frame
    if OS.get_cmdline_user_args().has("--mandate") and not await mandate_ballot():return
    if not await click("nav-culture",true):return
    var title := choose("Landing","Пристань")
    var label := named_control("design-name-input") as LineEdit
    label.text = title
    label.text_changed.emit(title)
    var marks := named_control("design-motif") as OptionButton
    if not check(marks.item_count==4 and marks.is_visible_in_tree(),"Local workshop library missing"):return
    if not await option_key("design-motif",1):return
    if not check(marks.get_item_metadata(1)=="symbol/quay-01" and marks.get_item_icon(1)!=null,"Historic print missing"):return
    if OS.get_cmdline_user_args().has("--ink-guard"):
        await check_motif_inks()
        return
    if not await click("design-motif-add",true) or not await capture("02-workshop.png"):return
    if OS.get_cmdline_user_args().has("--hearing"):
        await review_print()
        return
    if not await click("design-save",true):return
    var state := await read_pointer_save()
    if not check(state.get("FormatVersion")==69 and state.StandDesigns[0].Revisions[0].Layers[0].StencilId=="symbol/quay-01","Wrong revision"):return
    if not await click("campaign-career-mode",true):return
    var people := named_control("career-candidate") as OptionButton
    var name := "Ileana Ortúzar"
    for index in people.item_count:
        if people.get_item_text(index).begins_with(name):
            people.select(index)
            people.item_selected.emit(index)
            await process_frame
            break
    if not await click(choose("Begin as ", "Начать за: ")+name):return
    if not await click("read-personal-profile",true) or not await click("profile-tab-3",true):return
    if not await option_key("symbol-Notebook-0",2) or not await option_key("symbol-Yearbook-1",1):return
    if not await option_key("symbol-Notebook-1",-1) or not await capture("03-personal.png"):return
    for i in 7:
        var heading := named_control("symbol-heading-"+str(i)) as Label
        if not check(heading.size.x>250 and heading.get_line_count()<=2,"Motif caption too narrow"):return
    var changed := await read_pointer_save()
    if not check(changed.PersonalCareer.SymbolChoices.size()==3 and changed.StandDesigns==state.StandDesigns,
        "Private cover changed a group design"):return
    if not await click("campaign-load-command",true) or not await click("read-personal-profile",true):return
    if not check(named_control("symbol-notebook-cover").get_meta("plate")=="symbol/coast-01","Lost personal preference"):return
    if not await click("read-annual",true) or not await capture("04-yearbook.png"):return
    if not check(named_control("symbol-yearbook-cover").get_meta("plate")=="symbol/inland-01","Wrong book"):return
    print("GODOT SYMBOLS PASS ",choose("EN","RU")," ",root.size," dated country, union, regional artwork, private covers and reload")
    root.close_requested.emit()

func check_motif_inks() -> void:
    # Save a white and a blue single-ink swatch, then try them on the red/white quay.
    for i in 2:
        if not await click("design-cut-disc",true):return
        var ink := named_control("design-ink") as OptionButton
        if i==0 and not await option_key("design-ink",1-ink.selected):return
        if not check(ink.selected==(1 if i==0 else 3),"Unexpected source colour"):return
        var field := named_control("design-layer-name") as LineEdit
        field.grab_focus()
        await process_frame
        await type_query(root,"Snow" if i==0 else "Sea")
        await key_in(root,KEY_ENTER)
    if not await click("design-save",true):return
    var source := await read_pointer_save()
    if not check(source.get("StandDesigns",[]).size()==1,"Swatches were not saved"):return
    var marks := named_control("design-motif") as OptionButton
    if marks.selected!=1 and not await option_key("design-motif",1-marks.selected):return
    if not await click("design-motif-add",true):return
    var layers := named_control("design-layers") as ItemList
    if not check(layers.item_count==3 and layers.get_item_icon(2)!=null,"Missing target plate"):return
    var before := hash(layers.get_item_icon(2).get_image().get_data())
    var price := named_control("workshop-cut-price") as Label
    var quote := price.text
    var drawer := named_control("design-ink-presets") as FoldableContainer
    drawer.grab_focus()
    if drawer.folded:await key_in(root,KEY_ENTER)
    for i in 5:await process_frame
    var recipes := named_control("design-ink-sources") as OptionButton
    if not check(recipes.item_count==2 and recipes.selected==0,"Missing saved recipes"):return
    recipes.grab_focus()
    for i in 6:await process_frame
    var apply := named_control("design-ink-apply") as Button
    var note := named_control("design-ink-description") as Label
    var warning := choose("two different colours","два разных цвета")
    if not check(apply.disabled and note.text.contains(warning) and apply.tooltip_text.contains(warning),
        "No collision warning for the white preset"):return
    if not await capture("02-ink-guard.png"):return
    # A late callback must recheck the selected plate even if the UI already disabled Apply.
    apply.pressed.emit()
    await process_frame
    if not check(layers.get_item_icon(2)!=null and hash(layers.get_item_icon(2).get_image().get_data())==before and
        price.text==quote,"Blocked transfer altered the plate or quote"):return
    if not await option_key("design-ink-sources",1) or not await click("design-ink-apply",true):return
    if not check(layers.get_item_icon(2)!=null and hash(layers.get_item_icon(2).get_image().get_data())!=before,
        "Blue ink did not reach the motif"):return
    if not await click("design-layer-undo",true):return
    if not check(hash(layers.get_item_icon(2).get_image().get_data())==before,"Undo changed the original"):return
    if not await click("design-layer-redo",true) or not await click("design-save",true):return
    var saved := await read_pointer_save()
    var revisions: Array = saved.StandDesigns[0].Revisions
    if not check(revisions.size()==2 and revisions[0]==source.StandDesigns[0].Revisions[0] and
        saved.Transactions==source.Transactions,"Prior artwork or charges changed"):return
    var layer: Dictionary = revisions[1].Layers[2]
    if not check(layer.StencilId=="symbol/quay-01" and layer.Colour==3 and layer.SecondaryColour==1,
        "The saved plate lost its origin or contrast"):return
    if not await click("campaign-load-command",true):return
    var replay := await read_pointer_save()
    if not check(replay.StandDesigns==saved.StandDesigns,"Reopened artwork changed"):return
    print("GODOT MOTIF INKS PASS ",choose("EN","RU")," ",root.size)
    root.close_requested.emit()

func review_print() -> void:
    var marks:=named_control("design-motif") as OptionButton
    if not await option_key("design-motif",3-marks.selected):return
    if not check(marks.get_item_metadata(3)=="symbol/ledger-01","Missing group mark"):return
    if not await click("design-motif-add",true):return
    named_control("design-canvas").grab_focus()
    for i in 6:await key_in(root,KEY_RIGHT)
    if not await click("design-save",true):return
    var first := await read_pointer_save()
    var layers: Array=first.StandDesigns[0].Revisions[0].Layers
    if not check(layers.size()==2 and layers[1].Column==6,"Signature hidden or misplaced"):return
    if not await click("workshop-review-saved-design",true):return
    for i in 8:await process_frame
    var pay:=named_control("matchday-choreography-commit") as Button
    if not check(pay.disabled and named_control("motif-Submit")!=null,"Unsigned booking"):return
    if not await capture_folio("03-submit.png",named_control("motif-Submit")):return
    if not await click("motif-Submit",true):return
    if OS.get_cmdline_user_args().has("--mandate"):
        await mandate_print(first)
        return
    if not await click("motif-AsDrawn",true):return
    if not check(pay.disabled and named_control("motif-AsDrawn")==null,"Vote could be repeated"):return
    var rule:=OS.get_cmdline_user_args().has("--charter")
    var amend:="motif-Charter" if rule else "motif-Programme"
    if not await capture_folio("04-opposition.png",named_control(amend)):return
    var disputed:=await read_pointer_save()
    if not check(disputed.FormatVersion==78 and disputed.MotifReviews.size()==2 and
        disputed.Transactions==first.Transactions and disputed.MotifReviews[1].Voices.size()==4,
        "Panel or no-charge guarantee broken"):return
    if not await click(amend,true) or not check(not pay.disabled,"Vote did not allow payment"):return
    if not await capture_folio("05-accepted.png",pay):return
    if not await click("matchday-choreography-commit",true):return
    var signed:=await read_pointer_save()
    if not check(signed.MotifReviews.size()==3 and signed.Choreographies.size()==1 and
        signed.Transactions.size()==first.Transactions.size()+1,"Wrong order or payment"):return
    for i in 12:await process_frame
    if not check(signed.History.filter(func(r):return r.Type=="LocalPrintApproved").size()==1,"Unlinked approval"):return
    if not await click("signed-vote" if rule else "signed-receipt",true):return
    var detail:=named_control("archive-selected-detail") as Label
    if not check(detail!=null and detail.is_visible_in_tree() and
        (choose("Approved","Одобрено") if rule else choose("Landing","Пристань")) in detail.text,"Missing source "+str(detail.text)):return
    if not await capture("05-linked.png"):return
    if not await click("campaign-load-command",true):return
    var restored:=await read_pointer_save()
    if not check(restored.MotifReviews==signed.MotifReviews and restored.Transactions==signed.Transactions and
        restored.Choreographies==signed.Choreographies,"Changed receipt or approval after reload"):return
    if not await capture("06-reload.png"):return
    print("GODOT MOTIF VOTE PASS ",choose("EN","RU")," ",root.size," disputed=1 charter=",rule," paid=1 reload=1")
    root.close_requested.emit()

func load_mandate()->bool:
    if not await click("campaign-load-command",true):return false
    for i in 800:
        await process_frame
        if named_control("campaign-loading")==null:break
    var status:=named_control("campaign-status") as Label
    return check(status!=null and status.text==choose("Campaign loaded.","Кампания загружена."),
        "Load did not complete "+str(status.text if status else "no status"))

func cultural_only()->bool:
    return OS.get_cmdline_user_args().has("--amend")

func private_objection()->bool:
    if not await click("read-personal-profile",true) or not await click("profile-tab-2",true):return false
    if not await option_key("self-topic",3) or not await option_key("self-view",-2):return false
    if not await option_key("self-importance",1) or not await click("self-confirm-view",true):return false
    var self_state:=await read_pointer_save()
    var view:Dictionary=self_state.PersonalCareer.Descriptions[-1].View
    if not check(view.Topic==3 and view.Value==-2 and view.Audience==0,
        "Expected a private concern about this specific issue"):return false
    return await capture_folio("01d-conviction.png",named_control("self-topic"))

func compare_members()->bool:
    if not await click("nav-group",true) or not await click("read-minutes",true):return false
    var views:=named_control("stand-public-views") as Label
    if not check(views!=null and views.is_visible_in_tree() and named_control("stand-rule")!=null,
        "Missing current composition"):return false
    var expected:=[4,1,1,0,2]
    var rows:=views.text.split("\n")
    if not check(rows.size()==expected.size(),"Missing positions"):return false
    for i in rows.size():
        if not check(rows[i].ends_with(str(expected[i])),"An undisclosed view was exposed or misclassified"):return false
    if not await capture_folio("01e-members.png",named_control("minutes-binding")):return false
    return await click("minutes-to-agenda",true)

func abstain()->bool:
    if not await click("career-duty-vote-Uncommitted",true):return false
    var poll:=await read_pointer_save()
    var tally:Dictionary=poll.PersonalCareer.Duties[-1].Ballot
    if not check(tally.Vote==2 and tally.For==1 and tally.Against==2 and tally.Abstentions==1 and
        poll.PolicyDisputes[0].get("SettledPosition")==null,"An abstention counted as support"):return false
    if not await capture_folio("01b-wait.png",named_control("career-duty-kind")):return false
    if not await load_mandate() or not await click("campaign-advance-week",true):return false
    if not named_control("career-duty-kind").is_visible_in_tree() and not await click("read-duties",true):return false
    var picker:=named_control("career-duty-kind") as OptionButton
    if picker.selected!=4 and not await option_key("career-duty-kind",4-picker.selected):return false
    return true

func mandate_ballot()->bool:
    var neutral:=OS.get_cmdline_user_args().has("--neutral")
    var who:="Inés Calderón" if cultural_only() else ("Damián Lucero" if neutral else "Ileana Ortúzar")
    if not await click("campaign-career-mode",true):return false
    var people:=named_control("career-candidate") as OptionButton
    for i in people.item_count:
        if people.get_item_text(i).begins_with(who):
            people.select(i)
            people.item_selected.emit(i)
            await process_frame
            break
    if not await click(choose("Begin as ", "Начать за: ")+who):return false
    if not await click("read-duties",true):return false
    var picker:=named_control("career-duty-kind") as OptionButton
    if picker.selected!=2 and not await option_key("career-duty-kind",2-picker.selected):return false
    if not await capture_folio("01a-question.png",named_control("career-duty-kind")):return false
    if not await click("career-duty-terrace-neutrality",true):return false
    var open:=await read_pointer_save()
    if not check(open.FormatVersion==98 and open.PolicyDisputes.size()==1 and open.PolicyDisputes[0].DeclaredStances.size()==2,
        "Expected two volunteered views, private views stay off the record"):return false
    if not await load_mandate():return false
    if not await click("campaign-advance-week",true):return false
    if not find_button("read-duties",true):return check(false,"Lost duties")
    if not named_control("career-duty-kind").is_visible_in_tree() and not await click("read-duties",true):return false
    picker=named_control("career-duty-kind") as OptionButton
    if picker.selected!=4 and not await option_key("career-duty-kind",4-picker.selected):return false
    if not await capture_folio("01b-vote.png",named_control("career-duty-kind")):return false
    if cultural_only() and not await abstain():return false
    if not await click("career-duty-vote-For" if neutral else "career-duty-vote-Against",true):return false
    var vote:=await read_pointer_save()
    var q:Dictionary=vote.PolicyDisputes[0]
    var ballot:Dictionary=vote.PersonalCareer.Duties[-1].Ballot
    if not check(q.Id==open.PolicyDisputes[0].Id and q.SettledPosition==(0 if neutral else 1) and
        ballot.For==(3 if neutral else 1) and ballot.Against==(1 if neutral else 3) and
        vote.CharacterBeliefs==open.CharacterBeliefs and named_control("career-mandate")!=null,
        "Unexpected council result "+str(ballot)):return false
    if not await capture_folio("01c-decision.png",named_control("career-duty-kind")):return false
    if cultural_only() and not await private_objection():return false
    if not await click("campaign-career-mode",true):return false
    return await compare_members() if cultural_only() else true

func mandate_print(first:Dictionary)->void:
    var neutral:=OS.get_cmdline_user_args().has("--neutral")
    var text:=named_control("motif-mandate") as Label
    if not check(text!=null and (named_control("motif-Civic")==null)==neutral and
        (named_control("appeal-copy")==null)==neutral and named_control("motif-Programme")!=null,
        "Rule and workshop differ"):return
    if not await capture_folio("04-options.png",text):return
    if not await click("motif-Programme" if neutral else "motif-Civic",true):return
    var pay:=named_control("matchday-choreography-commit") as Button
    if cultural_only():
        if not check(pay.disabled and named_control("appeal-rejected")!=null and named_control("motif-Civic")==null and
            named_control("motif-AsDrawn")==null and named_control("motif-Charter")==null,
            "The defeated appeal was repeated or charged"):return
        var rejected:=await read_pointer_save()
        if not check(rejected.Transactions==first.Transactions and rejected.MotifReviews.size()==2,
            "Failed appeal moved funds"):return
        if not await capture_folio("04b-rejected.png",named_control("appeal-rejected")):return
        if not await click("motif-Programme",true):return
    if not check(not pay.disabled,"Vote did not allow payment "+pay.tooltip_text):return
    if not neutral and not cultural_only():
        var counts:={"Back":2,"Explain":1,"Remove":1}
        for decision in counts:
            var count:=named_control("appeal-tally-"+decision) as Label
            if not check(count!=null and count.text.ends_with(str(counts[decision])) and
                not "Tomás" in count.text and not "Inés" in count.text,"Invalid or named ballot count"):return
    if not await capture_folio("05-accepted.png",pay):return
    if not await click("matchday-choreography-commit",true):return
    var signed:=await read_pointer_save()
    if not check(signed.MotifReviews.size()==(3 if cultural_only() else 2) and
        signed.MotifReviews[-1].Motion==(2 if neutral or cultural_only() else 4) and
        signed.Choreographies.size()==1 and signed.Transactions.size()==first.Transactions.size()+1,
        "Missing approval or duplicate debit"):return
    if not await click("signed-receipt",true):return
    var detail:=named_control("archive-selected-detail") as Label
    var appeal:=choose("seat for supporters","Место болельщикам")
    if not check(detail!=null and detail.is_visible_in_tree() and (appeal in detail.text)==(not neutral and not cultural_only())
        and choose("Landing","Пристань") in detail.text,"Caption missing or inconsistent "+str(detail.text)):return
    var archive:=named_control("archive-records") as ItemList
    var rows:=""
    for i in archive.item_count:rows+=archive.get_item_text(i)+"\n"
    if not check(choose("Motion tabled","Вопрос внесён") in rows and "Policy question raised" not in rows,
        "An agenda record has no translation"):return
    if not await capture_folio("06-record.png",named_control("archive-desk")):return
    if not await click("archive-mandate",true):return
    for i in 12:await process_frame
    var minutes:=named_control("archive-open-document")
    var expected:=str(signed.PolicyDisputes[0].SettledHistoryId).replace("-","")
    if not check(minutes.get_meta("history_id","")==expected and minutes.get_meta("paper_kind","")=="minutes"
        and not named_control("archive-mandate").visible,"Receipt opened the wrong minutes"):return
    if not await capture_folio("07-minutes.png",minutes):return
    if not await load_mandate():return
    var stored:=await read_pointer_save()
    if not check(stored.MotifReviews==signed.MotifReviews and stored.PolicyDisputes==signed.PolicyDisputes and
        stored.Choreographies==signed.Choreographies and stored.Transactions==signed.Transactions,
        "Changed receipt, policy or payment after reload"):return
    if cultural_only():
        print("GODOT AMENDMENT PASS ",choose("EN","RU")," ",root.size," abstain=1 private=2 declined=1 paid=1 reload=1")
    if OS.get_cmdline_user_args().has("--repeat") and not await return_to_stand(stored):return
    print("GODOT MANDATE PASS ",choose("EN","RU")," ",root.size," neutral=",neutral," majority=3/4 paid=1 reload=1")
    root.close_requested.emit()

func return_to_stand(first:Dictionary)->bool:
    if not await click("campaign-advance-fixture",true):return false
    var carried:=await read_pointer_save()
    var outcome:Dictionary=carried.Choreographies[0].Outcome
    if not check(outcome.get("OrganizerParticipantIds",[]).size()==4 and carried.StandDesigns==first.StandDesigns,
        "Expected four actual holders and the original signed design"):return false
    if not await capture("08-carried.png"):return false
    if not await reopen_print():return false
    if OS.get_cmdline_user_args().has("--port"):return await file_at_port(carried)
    if not await click("motif-Submit",true):return false
    var caution:=named_control("appeal-repeat") as Label
    if not check(caution!=null and caution.is_visible_in_tree() and "10" in caution.text,"No link to the previous league display"):return false
    var registry:=named_control("stand-display-record") as Label
    var line:=choose("4 took part · minimum 3","Участвовали 4 · минимум 3")
    var score:=choose("Score ","Оценка ")+str(int(outcome.Quality))+"/100"
    if not check(registry!=null and registry.is_visible_in_tree() and line in registry.text and score in registry.text and
        "participants took part" not in registry.text, "Incorrect or untranslated display record"):return false
    if not await capture_folio("09-previous.png",caution):return false
    if not await click("motif-Civic",true):return false
    var declined:=await read_pointer_save()
    var pay:=named_control("matchday-choreography-commit") as Button
    if not check(pay.disabled and named_control("appeal-rejected")!=null and named_control("motif-Civic")==null and
        declined.Transactions==carried.Transactions and declined.MotifReviews.size()==4,
        "Second appeal ignored prior participation"):return false
    if not await capture_folio("10-declined.png",named_control("appeal-rejected")):return false
    if not await click("motif-Programme",true) or not await click("matchday-choreography-commit",true):return false
    var paired:=await read_pointer_save()
    if not check(paired.Choreographies.size()==2 and paired.Transactions.size()==carried.Transactions.size()+1
        and paired.MotifReviews.size()==5 and paired.MotifReviews[-1].Motion==2 and paired.StandDesigns==first.StandDesigns
        and paired.Choreographies[0]==carried.Choreographies[0] and paired.Choreographies[1].Design.Revision==1,
        "Amendment changed a prior display, duplicated payment or overwrote the design"):return false
    if not await click("signed-receipt",true):return false
    var detail:=named_control("archive-selected-detail") as Label
    if not check(detail!=null and detail.is_visible_in_tree() and choose("Landing","Пристань") in detail.text and
        choose("seat for supporters","Место болельщикам") not in detail.text,"Refused caption in the new receipt"):return false
    if not await capture_folio("11-receipt.png",named_control("archive-desk")) or not await load_mandate():return false
    var after:=await read_pointer_save()
    if not check(after.MotifReviews==paired.MotifReviews and after.Choreographies==paired.Choreographies and
        after.Transactions==paired.Transactions,"Paid compromise changed at reload"):return false
    print("GODOT REPEAT PASS ",choose("EN","RU")," ",root.size," holders=4 declined=1 editions=1 orders=2 reload=1")
    return true

func reopen_print()->bool:
    if not await click("nav-culture",true):return false
    if not find_button("workshop-review-saved-design",true):
        if not await click("design-projects",true):return false
        var projects:=named_control("project-register") as Window
        var opener:=named_control("project-open") as Button
        if not check(projects!=null and opener!=null and not opener.disabled,"Missing signed print in the register"):return false
        opener.grab_focus()
        for i in 6:await process_frame
        await key_in(projects,KEY_ENTER)
        for i in 12:await process_frame
    if not await click("workshop-review-saved-design",true):return false
    return true

func file_at_port(carried:Dictionary)->bool:
    var seat:=not OS.get_cmdline_user_args().has("--neutral")
    var label:=named_control("port-offer") as Label
    if not check(label!=null and label.is_visible_in_tree() and named_control("port-file")!=null,"Missing city application"):return false
    if not await capture_folio("09-offer.png",label) or not await click("port-file",true):return false
    var filed:=await read_pointer_save()
    if not check(filed.get("FormatVersion")==99 and filed.Harbour.SupporterSeat==seat and
        filed.Transactions==carried.Transactions and filed.Harbour.Filed=="2026-07-10" and named_control("port-file")==null,
        "Invalid, duplicate or charged city application"):return false
    if not await capture_folio("10-filed.png",named_control("port-status")) or not await load_mandate():return false
    if not await click("campaign-advance-week",true) or not await click("nav-world",true):return false
    var search:=named_control("atlas-find") as LineEdit
    search.grab_focus()
    search.select_all()
    await type_query(root,choose("Old Customs","Пуэрто-Каландра"))
    await key_in(root,KEY_ENTER)
    for i in 12:await process_frame
    var link:=named_control("atlas-registration") as Label
    if not check(link!=null and link.is_visible_in_tree() and choose("Football Union","Футбольный союз") in link.text and
        choose("The city checks","проверяет город") in link.text and (choose("advisory seat","совещательный голос") in link.text)==seat,
        "Expected city jurisdiction before union approval: "+str(link.text if link else "none")):return false
    var agencies:={"official":"serrandia-01","region":"coast-01","association":"union-ports-01","memory":"quay-01"}
    for kind in agencies:
        var plate:=named_control("atlas-"+kind) as TextureRect
        if not check(plate!=null and plate.is_visible_in_tree() and plate.texture!=null and
            plate.get_meta("plate","")=="symbol/"+agencies[kind] and plate.get_meta("asof",-1)>=0,
            "Missing or misdated plate for "+kind):return false
    if not await capture_folio("11-city.png",named_control("world-atlas-city-title")):return false
    if not await click("port-application",true):return false
    var old:=named_control("archive-selected-detail") as Label
    if not check(old!=null and old.is_visible_in_tree() and choose("Regional office","Ведает регион") in old.text and
        choose("two capes","два мыса") in old.text and "31.12.2027" in old.text and
        choose("Serrandia Football Union","Футбольный союз Серрандии") in old.text and
        choose("The city checks","проверяет город") not in old.text,"Rewrote the prior administration when reading the old record"):return false
    if not await capture_folio("11b-file.png",named_control("archive-desk")) or not await click("campaign-advance-week",true):return false
    if not await reopen_print():return false
    var timing:=named_control("port-deadline")
    if not check(timing!=null and timing.is_visible_in_tree() and named_control("port-file")==null,"No local filing after union approval"):return false
    if not await click("motif-Submit",true) or not await click("motif-Programme",true):return false
    if not await capture_folio("12-local.png",named_control("port-status")):return false
    var prior:=await read_pointer_save()
    if not await click("matchday-choreography-commit",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.CurrentDate=="2026-07-24" and paid.Harbour==filed.Harbour and
        paid.History.filter(func(r):return r.Type=="PortProgrammeTrial").size()==3 and
        paid.Transactions.size()==prior.Transactions.size()+1 and paid.Choreographies.size()==2 and
        paid.Choreographies[0]==carried.Choreographies[0] and paid.StandDesigns==carried.StandDesigns and
        paid.Choreographies[1].Cost==paid.Choreographies[0].Cost and
        paid.Choreographies[1].Design.PreparationDays+1==paid.Choreographies[0].Design.PreparationDays,
        "Expected an unchanged price, one day saved, current dated approval and the original outcome"):return false
    if not await click("signed-receipt",true):return false
    var receipt:=named_control("archive-selected-detail") as Label
    if not check(receipt!=null and choose("Local filing","Местная регистрация") in receipt.text,
        "Missing city receipt"):return false
    if not await capture_folio("13-receipt.png",named_control("archive-desk")) or not await load_mandate():return false
    var restored:=await read_pointer_save()
    if not check(restored.Harbour==paid.Harbour and restored.Transactions==paid.Transactions and
        restored.Choreographies==paid.Choreographies,"Changed receipt, charter or term after reload"):return false
    print("GODOT PORT PASS ",choose("EN","RU")," ",root.size," seat=",seat," stages=3 days_saved=1 orders=2 reload=1")
    return true

func by_symbols(panel:Window,flag:TextureRect)->void:
    var state:="symbol/by-state-2026"
    var historical:="symbol/by-heritage-01"
    var hearing:=OS.get_cmdline_user_args().has("--public")
    var refusal:=OS.get_cmdline_user_args().has("--decline")
    await type_query(panel,("Vitebsk" if refusal else "Gomel") if hearing else "Minsk")
    if not check(flag.texture!=null and flag.get_meta("plate")==state and flag.is_visible_in_tree(),"Wrong country"):return
    var image:=flag.texture.get_image()
    var width:=image.get_width()
    var height:=image.get_height()
    if not check(width==2*height and image.get_pixel(width-1,2*height/3-1).r>0.6 and image.get_pixel(width-1,2*height/3).g>0.4,
        "Incorrect band proportions"):return
    var white:=false
    var red:=false
    for x in width/9:
        for y in height:
            white=white or image.get_pixel(x,y).b>0.95
            red=red or image.get_pixel(x,y).b<0.5
    if not check(white and red,"Missing ornament"):return
    if not await capture("01-state.png"):return
    (named_control("directory-choose") as Button).grab_focus()
    await key_in(panel,KEY_ENTER)
    for tick in 5:await process_frame
    if not await click("start-new",true):return
    for tick in 14:await process_frame
    if not await click("nav-culture",true):return
    var marks:=named_control("design-motif") as OptionButton
    if not check(marks.item_count==1 and marks.get_item_metadata(0)==historical and marks.is_visible_in_tree(),
        "Country flag entered the cultural stencil rack"):return
    var label:=named_control("design-name-input") as LineEdit
    label.text=choose("Memory","Память")
    label.text_changed.emit(label.text)
    if not await click("design-motif-add",true) or not await capture("02-workshop.png"):return
    if not await click("design-save",true):return
    var draft:=await read_pointer_save()
    if not check(draft.StandDesigns.size()==1 and draft.StandDesigns[0].Revisions[0].Layers[0].StencilId==historical,
        "Wrong workshop record"):return
    if hearing:
        await by_hearing(draft,refusal)
        return
    if not await click("campaign-career-mode",true):return
    var people:=named_control("career-candidate") as OptionButton
    for index in people.item_count:
        if people.get_item_text(index).begins_with("Ira Sianko"):
            people.select(index)
            people.item_selected.emit(index)
            await process_frame
            break
    if not await click(choose("Begin as ","Начать за: ")+"Ira Sianko") or not await click("read-personal-profile",true):return
    var identity:=named_control("career-citizenships") as LineEdit
    var sign:=named_control("citizenship-official") as TextureRect
    if not check(identity!=null and sign!=null and not sign.is_visible_in_tree() and identity.text.is_empty(),"Assigned citizenship"):return
    identity.grab_focus()
    await type_query(root,"Belarus")
    if not check(sign.is_visible_in_tree() and sign.get_meta("plate")==state,"Wrong citizenship indicator"):return
    if not await capture("03-private.png") or not await click("career-identity-save",true):return
    if not await click("profile-tab-3",true):return
    if not check(named_control("symbol-sample-0").get_meta("plate")==state and
        named_control("symbol-sample-1").get_meta("plate")==historical,"Private record lost the distinction"):return
    if not check(named_control("symbol-heading-0").text.begins_with(choose("Country","Страна")) and
        named_control("symbol-heading-1").text.begins_with(choose("Historic","История")),"Mislabeled current or historic flag"):return
    if not await option_key("symbol-Notebook-0",-2) or not await option_key("symbol-Notebook-1",2):return
    if not await option_key("symbol-Yearbook-0",1) or not await capture("04-views.png"):return
    var saved:=await read_pointer_save()
    if not check(saved.PersonalCareer.SymbolChoices.size()==3 and saved.StandMinutes==draft.StandMinutes and
        saved.StandDesigns==draft.StandDesigns,"Private choices changed the stand"):return
    if not await click("campaign-load-command",true):return
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return
    if not await click("read-personal-profile",true):return
    if not check(named_control("symbol-notebook-cover").get_meta("plate")==historical and
        named_control("citizenship-official").get_meta("plate")==state and named_control("career-citizenships").text=="Belarus",
        "Lost independent preferences"):return
    if not await capture("05-reload.png") or not await click("read-annual",true):return
    if not check(named_control("symbol-yearbook-cover").get_meta("plate")==state,"Wrong yearbook choice"):return
    if not await capture("06-book.png"):return
    print("GODOT BEREZINA FLAGS PASS ",choose("EN","RU")," ",root.size," country=1 stencil=1 private=3 ruling=unchanged reload=1")
    root.close_requested.emit()

func by_hearing(draft:Dictionary,refusal:bool)->void:
    if not await click("workshop-review-saved-design",true):return
    for tick in 9:await process_frame
    var pay:=named_control("matchday-choreography-commit") as Button
    var heading:=named_control("motif-hearing") as Label
    var opinions:=named_control("print-opinions") as Label
    if not check(pay!=null and pay.disabled and heading!=null and opinions!=null and
        choose("Historical flag","Исторический флаг") in heading.text and
        choose("for 2","за 2") in opinions.text and named_control("motif-Submit")!=null,
        "Expected two supporters and a mandatory hearing"):return
    if not await capture_folio("03-submit.png",heading):return
    if not await click("motif-Submit",true) or not await click("motif-AsDrawn",true):return
    var result:=named_control("motif-hearing") as Label
    var opposed:=named_control("print-tally-Remove") as Label
    if not check(pay.disabled and named_control("motif-AsDrawn")==null and result!=null and opposed!=null and
        opposed.text.ends_with("2" if refusal else "1"),"Invalid split or disclosure"):return
    if not await capture_folio("04-ballot.png",result):return
    var split:=await read_pointer_save()
    if not check(split.MotifReviews.size()==2 and split.MotifReviews[1].Voices.size()==4 and
        split.MotifReviews[1].Required==3 and split.Transactions==draft.Transactions and
        split.StandMinutes==draft.StandMinutes,"Cost, electorate or attendance changed during vote"):return
    if refusal:
        if not check(choose("Declined","Отклонено") in result.text and named_control("motif-Programme")==null and
            named_control("motif-Charter")==null and split.Choreographies.is_empty(),"Refusal can be bypassed"):return
    else:
        if not await click("motif-Programme",true) or not check(not pay.disabled,"Compromise not accepted"):return
        if not await capture_folio("05-note.png",named_control("motif-hearing")):return
        if not await click("matchday-choreography-commit",true):return
        for tick in 12:await process_frame
        split=await read_pointer_save()
        if not check(split.Choreographies.size()==1 and split.MotifReviews.size()==3 and
            split.Transactions.size()==draft.Transactions.size()+1 and
            split.History.filter(func(r):return r.Type=="LocalPrintApproved").size()==1,"Wrong order or payment"):return
        if not await click("signed-receipt",true):return
        var record:=named_control("archive-selected-detail") as Label
        if not check(record!=null and choose("Memory","Память") in record.text,"Lost print source"):return
        if not await capture("06-receipt.png"):return
    if not await load_mandate():return
    var restored:=await read_pointer_save()
    if not check(restored.MotifReviews==split.MotifReviews and restored.StandMinutes==draft.StandMinutes and
        restored.Choreographies==split.Choreographies and restored.Transactions==split.Transactions,
        "Reload rewrote a vote, payment, group position or order"):return
    if not await capture("07-reload.png"):return
    print("GODOT BEREZINA HEARING PASS ",choose("EN","RU")," ",root.size," voices=4 threshold=3 refused=",refusal,
        " paid=",0 if refusal else 1," reload=1")
    root.close_requested.emit()
