extends "terrace_display_chain_route.gd"

func use(key: String) -> bool:
    if not await activate(named(key) as Button):return false
    for i in 4:await process_frame
    return true

func impression() -> Array:
    var list := named("design-layers") as ItemList
    var view: Array = [(named("design-name-input") as LineEdit).text, (named("design-sector") as OptionButton).selected,
        list.get_selected_items(), (named("design-layer-remove") as Button).disabled, (named("workshop-cut-price") as Label).text]
    for i in list.item_count:
        var texture := list.get_item_icon(i)
        view.append([list.get_item_text(i),texture.get_image().get_data().hex_encode().sha256_text() if texture else ""])
    return view

func restore() -> bool:
    if not await activate(button("Load","Загрузить")):return false
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    return need((named("campaign-status") as Label).text==local("Campaign loaded.","Кампания загружена."),"Load failed") and await use("nav-culture")

func select_revision(title: String) -> bool:
    for node in current_scene.find_children("*","OptionButton",true,false):
        var picker := node as OptionButton
        if not picker.is_visible_in_tree() or picker.item_count!=2 or picker.get_item_text(1)!=title:continue
        picker.grab_focus()
        for key in [KEY_SPACE,KEY_DOWN,KEY_ENTER]:
            for down in [true,false]:
                var event := InputEventKey.new()
                event.keycode = key
                event.pressed = down
                root.push_input(event)
                await process_frame
        for i in 4:await process_frame
        return need(picker.selected==1,"Revision did not open")
    return need(false,"Saved artwork absent")

func exercise() -> void:
    if not await activate(button("New campaign","Новая кампания")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    var baseline := await snapshot()
    if not need(not baseline.is_empty(),"No baseline") or not await use("nav-culture"):return
    if not need(not named("design-recover").visible,"Unexpected recovery in fresh campaign"):return
    var signer := named("design-author") as OptionButton
    if not need(signer.is_visible_in_tree() and signer.item_count>1 and signer.selected==0,
        "Expected an unsigned drawing and at least one active member"):return
    signer.select(1)
    signer.item_selected.emit(1)
    var artist := gid(signer.get_item_metadata(1))
    if not need(not artist.is_empty(),"Missing draft author"):return
    var title := local("Visitors from the North","Гости с северной трибуны")
    var input := named("design-name-input") as LineEdit
    input.text = title
    input.text_changed.emit(title)
    if not await use("design-cut-cards"):return
    await move_cut(2)
    if not await use("design-link") or not await use("design-lock"):return
    if not need((named("design-layer-remove") as Button).disabled,"Layer was not locked"):return
    var draft := impression()
    if not need(draft.size()==6 and not draft[5][1].is_empty(),"No visual thumbnail") or not await shot("01-unsaved"):return
    if not need(reload_current_scene()==OK,"Could not reload"):return
    await scene_changed
    for i in 4:await process_frame
    if not await use("nav-culture"):return
    var offer := named("design-recover") as Button
    if not need(offer.visible and offer.tooltip_text.contains(title) and (named("design-layers") as ItemList).item_count==0,
        "Expected an offer with a blank studio"):return
    if not await shot("02-offer") or not await pointer_action(offer):return
    for i in 3:await process_frame
    signer = named("design-author") as OptionButton
    if not need(gid(signer.get_item_metadata(signer.selected))==artist,"Restored drawing lost its signature"):return
    if not need(impression()==draft and not offer.visible,"Recovered cuts, marks, title or quote changed"):return
    if not need(await snapshot()==baseline,"Draft recovery mutated the campaign") or not await shot("03-recovered"):return
    for index in [0 if ru else 1,1 if ru else 0]:
        if not await use("campaign-tools"):return
        var language := named("interface-language") as OptionButton
        language.select(index)
        language.item_selected.emit(index)
        for i in 6:await process_frame
        signer = named("design-author") as OptionButton
        if not need(gid(signer.get_item_metadata(signer.selected))==artist,"Language change reassigned the original"):return
        if not need((named("design-name-input") as LineEdit).text==title and (named("design-layer-remove") as Button).disabled,
            "Live language change lost the draft"):return
    if not need(impression()==draft,"Workshop state drifted after changing language"):return
    if not await use("design-lock") or not await use("design-save"):return
    if not await use("workshop-review-saved-design") or not await use("matchday-choreography-commit"):return
    var paid := await snapshot()
    if not need(paid.StandDesigns.size()==1 and gid(paid.StandDesigns[0].DesignerId)==artist and paid.Choreographies.size()==1 and paid.Transactions.size()==baseline.Transactions.size()+1,
        "Original revision or payment missing"):return
    if not await use("nav-culture") or not await use("design-cut-disc"):return
    await move_cut(3)
    if not await use("design-layer-rotate"):return
    var revision := impression()
    if not await use("design-layer-undo") or not need(await snapshot()==paid,"Undo changed a paid order"):return
    if not await use("design-layer-redo") or not need(await snapshot()==paid and impression()==revision,
        "Redo changed a receipt or failed to restore the edit"):return
    if not need(revision.size()==7,"Expected a second layer"):return
    if not await restore() or not need(not named("design-recover").visible,"Old new-work draft was not retired"):return
    if not await select_revision(title) or not need(named("design-recover").visible and impression().size()==6,
        "Expected an explicit offer on the saved parent"):return
    if not await shot("04-parent") or not await use("design-recover"):return
    if not need(impression()==revision,"Revision preview changed") or not need(await snapshot()==paid,"Revision recovery changed a paid order"):return
    if not await use("design-save"):return
    var saved := await snapshot()
    if not need(gid(saved.StandDesigns[0].DesignerId)==artist and not named("design-author").is_visible_in_tree() and
        saved.StandDesigns[0].Revisions.size()==2 and saved.StandDesigns[0].Revisions[0]==paid.StandDesigns[0].Revisions[0] and
        saved.Choreographies==paid.Choreographies and saved.Transactions==paid.Transactions,
        "Recovery replaced the first revision or changed a settled order"):return
    if not await shot("05-new-revision") or not await restore() or not await select_revision(title):return
    if not need(not named("design-recover").visible and impression().size()==7,"Stale recovery after saving revision 2"):return
    print("GODOT DRAFT PASS ",root.size," ",local("EN","RU")," date=",saved.CurrentDate," design=",saved.StandDesigns[0].Id)
