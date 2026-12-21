extends "phase8_workshop_goods_route.gd"

func imprint_label(drawing: Dictionary, title: String) -> bool:
    var sample := goods("sample")
    var label := goods("source") as Label
    return need(sample != null and sample.get_meta("source", "") == gid(drawing.Id)
        and sample.get_meta("revision", -1) == 1 and label != null and label.is_visible_in_tree()
        and title in label.text and drawing.Name in label.text, "Wrong group mark or original edition on proof")

func imprint_record(state: Dictionary, base: Dictionary, title: String, field: int, ink: int) -> bool:
    if not need(state.FormatVersion == 178 and state.get("GroupMarks", []).size() == 1
        and state.get("GoodsRuns", []).size() == 1 and state.StandDesigns == base.StandDesigns
        and state.Clubs == base.Clubs and state.Transactions.size() == base.Transactions.size() + 1,
        "Expected one signed run, one payment, original art and unchanged clubs"): return false
    var owner: String = base.SelectedOrganizationId
    var before: Dictionary = base.Organizations.filter(func(o): return o.Id == owner)[0]
    var after: Dictionary = state.Organizations.filter(func(o): return o.Id == owner)[0]
    var drawing: Dictionary = base.StandDesigns[0]
    var mark: Dictionary = state.GroupMarks[0]
    var votes := 0
    for vote in mark.Votes:
        if vote.Backs: votes += int(vote.Weight)
    if not need(after.Name == before.Name and after.ClubId == before.ClubId and after.Cash == before.Cash - 9
        and gid(mark.Owner) == gid(owner) and gid(mark.Design) == gid(drawing.Id)
        and gid(mark.Edition) == gid(drawing.Revisions[0].HistoryId) and mark.Revision == 1
        and mark.Version == 1 and mark.get("Previous") == null and mark.Name == title
        and mark.Field == field and mark.Ink == ink and mark.On == base.CurrentDate
        and mark.Required > 0 and votes >= mark.Required, "Incorrect electorate, original credit, version or palette"): return false
    var decisions: Array = state.History.filter(func(h): return h.Type == "GroupMarkDecision")
    var job: Dictionary = state.GoodsRuns[0]
    var proof: Dictionary = job.Proof
    var debit: Dictionary = state.Transactions[-1]
    if not need(decisions.size() == 1 and decisions[0].RestrictedTo == [owner]
        and decisions[0].RelatedEntityIds.slice(0,4) == [owner, drawing.Id, drawing.Revisions[0].HistoryId, mark.Seal]
        and gid(proof.get("Imprint")) == gid(decisions[0].Id) and gid(proof.Design) == gid(drawing.Id)
        and proof.Revision == 1 and proof.Field == field and proof.Band == ink and proof.Caption == title
        and job.Quantity == 3 and proof.Kind == 0 and job.Lots == [] and debit.Amount == -9
        and debit.Source == owner and debit.Id == job.Debit and debit.Category == "Workshop goods",
        "Ballot, approval, edition, production or single charge did not reconcile"): return false
    return true

func scale_proof() -> bool:
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for i in 5: await process_frame
        if not need(is_equal_approx(root.content_scale_factor,1.25),"Wrong workshop scale"): return false
    return true

func exercise() -> void:
    if not await activate(button("New campaign", "Новая кампания")): return
    if current_scene.find_child("nav-culture", true, false) == null: await scene_changed
    if not await scale_proof() or not await use("nav-culture"): return
    (named("workshop-tabs") as TabContainer).current_tab = 0
    for i in 4: await process_frame
    var art := named("design-name-input") as LineEdit
    art.text = local("River stripes", "Полосы над рекой")
    art.text_changed.emit(art.text)
    # Build by hand. A stock stripe stencil cannot be declared an original.
    var kind := named("design-element-kind") as OptionButton
    for i in kind.item_count:
        if kind.get_item_metadata(i)=="Flags":
            kind.select(i)
            kind.item_selected.emit(i)
            break
    if not await use("design-layer-add"): return
    var save := named("design-save") as Button
    if not need(not save.disabled,save.tooltip_text) or not await use("design-save"): return
    var base := await snapshot()
    if not need(base.StandDesigns.size() == 1 and base.StandDesigns[0].Revisions.size() == 1
        and base.get("GroupMarks", []) == [] and base.get("GoodsRuns", []) == [],
        "Expected one saved r1 before voting"): return
    var drawing: Dictionary = base.StandDesigns[0]
    if not await open_goods() or not await tap_good("identity"): return
    var source := goods("sign-source") as OptionButton
    var entry := goods("sign-name") as LineEdit
    var vote := goods("sign-vote") as Button
    var consent := goods("sign-rights") as CheckButton
    var ground := goods("sign-field") as OptionButton
    var dye := goods("sign-ink") as OptionButton
    if not need(source != null and source.item_count == 1 and drawing.Name in source.text and entry != null
        and consent != null and not consent.button_pressed and vote != null and ground != null and dye != null,
        "No eligible source, palette or fresh declaration"): return
    var field := ground.selected
    var ink := dye.selected
    var title := local("North landing", "Северный причал")
    if OS.get_cmdline_user_args().has("--long-name"):
        title=local("The North End Press Assembly","Общество северной типографии")
        if not need(title.length()==28,"Wrong title boundary"):return
    entry.text = title
    entry.text_changed.emit(title)
    for i in 3: await process_frame
    if not need(field in [0,1] and ink in [0,1] and field != ink and vote.disabled,
        "Expected red and white with the vote blocked before declaration"): return
    print("IMPRINT WINDOW ",root.size," viewport=",root.get_visible_rect()," scale=",root.content_scale_factor,
        " sheet=",desk.size," bounds=",desk.get_visible_rect().size," title=",title.length())
    if not await sheet_frame("01-ballot") or not await tap_good("sign-rights"): return
    if not need(not vote.disabled, "Valid original did not unlock the vote"): return
    if not await tap_good("sign-vote", true): return
    var outcome := goods("sign-outcome") as Label
    if not need(outcome != null and outcome.is_visible_in_tree() and not outcome.text.is_empty()
        and outcome.get_meta("accepted", false) and outcome.get_meta("version", 0) == 1,
        "The first group mark did not pass"): return
    if not await sheet_frame("02-approved") or not await tap_good("sign-apply"): return
    if not imprint_label(drawing, title): return
    if not need((goods("title") as LineEdit).text == title and (goods("field") as OptionButton).selected == field
        and (goods("band") as OptionButton).selected == ink and not (goods("private") as Button).button_pressed
        and (goods("review") as Button).disabled, "Approval changed the proof or bypassed private print consent"): return
    if not await sheet_frame("03-imprint") or not await tap_good("private") or not await tap_good("review"): return
    if not await sheet_frame("04-review") or not await tap_good("commit"): return
    if not await tap_good("close"): return
    var signed := await snapshot()
    if not imprint_record(signed, base, title, field, ink): return
    if not await use("campaign-advance-day"): return
    var stock := await snapshot()
    var job: Dictionary = stock.GoodsRuns[0]
    if not need(stock.GroupMarks == signed.GroupMarks and stock.Clubs == base.Clubs
        and job.Proof == signed.GoodsRuns[0].Proof and job.Lots.size() == 1 and job.Lots[0].Items.size() == 3,
        "The approved proof did not reach actual inventory"): return
    if not await restore() or not await scale_proof() or not await open_goods() or not await tap_good("orders"): return
    if not imprint_label(drawing, title): return
    if not await sheet_frame("05-stock") or not await tap_good("close"): return
    if not need(await snapshot() == stock, "Inspecting the reloaded imprint changed the campaign"): return
    print("GODOT GROUP IMPRINT PASS ", root.size, " ", local("EN", "RU"), " version=1 paid=9 delivered=3")
