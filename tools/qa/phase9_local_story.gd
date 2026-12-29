extends "phase9_shortlist.gd"

func open_reading()->bool:
    if not await click("nav-group",true) or not await click("read-constitution",true):return false
    var folder:=named_control("council-stand-book") as FoldableContainer
    if not check(folder!=null and folder.is_visible_in_tree(),"Stand register unavailable"):return false
    if folder.folded:
        folder.grab_focus()
        for i in 4:await process_frame
        await key_in(root,KEY_SPACE)
        for i in 6:await process_frame
    return check(not folder.folded and named_control("stand-example")!=null,"Stand register did not open")

func run()->void:
    var profile:="terrace-paper-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private slot"):return
    var flags:=OS.get_cmdline_user_args()
    var archive:=flags.has("--rhine")
    russian=flags.has("--language=ru")
    var menu:=str(ProjectSettings.get_setting("application/run/main_scene"))
    change_scene_to_file(menu)
    await scene_changed
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    (named_control("start-setup") as FoldableContainer).folded=false
    var format:=named_control("start-format") as OptionButton
    format.select(format.get_item_index(8))
    format.item_selected.emit(format.selected)
    var seed_field:=named_control("start-seed") as LineEdit
    seed_field.text="99"
    for i in 6:await process_frame
    if not await click("start-home-end",true):return
    for i in 6:await process_frame
    var panel:=named_control("start-directory") as Window
    var story:=named_control("directory-topic") as Label
    var toggle:=named_control("directory-stories") as Button
    var search:=named_control("directory-filter") as LineEdit
    var listing:=named_control("directory-list") as ItemList
    var confirm:=named_control("directory-choose") as Button
    if not check(listing.item_count==67 and not story.visible,"Borrowed an example"):return
    if not await press_choice(panel,toggle,russian):return
    if not check(listing.item_count==4 and story.visible,"Wrong number of linked stories"):return
    search.grab_focus()
    await type_query(panel,"Augsburg" if archive else "zzzz")
    if not check(not story.visible and story.text.is_empty() and story.tooltip_text.is_empty() and confirm.disabled,"Stale topic"):return
    search.select_all()
    await type_query(panel,"Hausanteil" if archive else choose("tram","трамвае"))
    for i in 6:await process_frame
    var group:=(named_control("directory-group") as Label).text
    var subject:=story.text
    var hint:=story.tooltip_text
    print("SOURCE ",subject," ",group," ",listing.item_count)
    if not check(listing.item_count==1 and story.visible and not hint.is_empty() and
        (choose("Historical sources","Источники по истории") if archive else choose("handwriting","Почерк")) in subject,
        "Expected an exact editorial group"):return
    if not await capture("01-origin.png") or not await press_choice(panel,confirm,not russian):return
    if not check(seed_field.text=="99" and not FileAccess.file_exists(save_path),"Preview altered the campaign"):return
    if not await click("start-new",true):return
    for i in 14:await process_frame
    var before:=await read_pointer_save()
    if not check(not before.is_empty() and before.SelectedOrganizationId==before.CircuitOrigin.Group and
        before.CircuitOrigin.Key==("terrace-rhine" if archive else "terrace-danube") and before.CircuitOrigin.Seed==99,
        "Wrong campaign"):return
    var owner:String=before.SelectedOrganizationId
    if not await open_reading():return
    var example:=named_control("stand-example") as Label
    var question:=named_control("stand-question") as Label
    if not check(group in example.text and (question==null if archive else question!=null and question.text in hint),
        "Source changed after campaign opened"):return
    if not await capture_folio("02-reading.png",example):return
    if not await click("stand-plan-Local",true):return
    if not await capture_folio("03-terms.png",named_control("community-forecast")):return
    var draft:=await read_pointer_save()
    if not check(draft.Transactions==before.Transactions and draft.CommunityEvents==before.CommunityEvents,
        "Draft changed the ledger"):return
    if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return
    var saved:=await read_pointer_save()
    var records:Array=saved.CommunityEvents.filter(func(e):return e.OrganizationId==owner and e.Kind==0)
    if not check(records.size()==1 and records[0].Outcome!=null and records[0].Cost==35,"Unsettled meeting"):return
    var paid:Array=saved.Transactions.filter(func(t):return t.Id==records[0].TransactionId)
    if not check(paid.size()==1 and paid[0].Source==owner and paid[0].Amount==-35,"Meeting receipt mismatch"):return
    change_scene_to_file(menu)
    await scene_changed
    for i in 5:await process_frame
    if not await click(choose("Continue campaign","Продолжить кампанию")):return
    var limit:=Time.get_ticks_msec()+60000
    while find_button("nav-group",true)==null and Time.get_ticks_msec()<limit:await process_frame
    if not check(await read_pointer_save()==saved,"Reload changed campaign"):return
    if not await open_reading():return
    if not await capture_folio("04-result.png",named_control("stand-last")):return
    print("GODOT LOCAL STORY PASS ",choose("EN","RU")," ",owner," fee=",paid[0].Amount," reload=1")
    root.close_requested.emit()
