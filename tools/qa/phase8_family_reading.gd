extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    if not await click("loan-career",true):return false
    var person:=node("career-candidate") as OptionButton
    if not check(person!=null and "Liv Halm" in person.text,"Application did not select the actual pupil"):return false
    if not await capture_folio("01-application.png",person):return false
    if not await click("application-start",true):return false
    var selected:=await read_pointer_save()
    if not check(selected.ArchiveRequest==before.ArchiveRequest and selected.PersonalCareer!=null,
        "Entering personal mode lost the reading room"):return false
    return await contribution(selected)

func contribution(before:Dictionary)->bool:
    var mixed:=not OS.get_cmdline_user_args().has("--local")
    if not await click("read-personal-profile",true) or not await click("profile-tab-1",true):return false
    if not check(node("family-roots")!=null and (node("family-ferrybank") as Button).disabled,
        "Missing family edition or a background was preselected"):return false
    if not await capture_folio("02-choice.png",node("family-programme")):return false
    if not await option_key("family-roots",3 if mixed else 2):return false
    if not await click("family-ferrybank" if mixed else "family-northport",true):return false
    var saved:=await read_pointer_save()
    var c:Dictionary=saved.PersonalCareer
    var page:Dictionary=c.Descriptions.back()
    if not check(saved.FormatVersion==234 and c.Activities.size()==1 and c.Activities[0].Hours==3 and
        c.FamilySupport==before.PersonalCareer.FamilySupport+15 and saved.Transactions.size()==before.Transactions.size()+1 and
        saved.Transactions.back().Amount==-5 and saved.Transactions.back().Id==c.Activities[0].TransactionId and
        page.Family.Roots==(2 if mixed else 1) and not page.Description.ShareCultures and
        page.Description.Cultures==(["Northport","Millhaven"] if mixed else ["Millhaven"]) and
        saved.Organizations==before.Organizations and saved.History.back().RestrictedTo==[],
        "Family entry, privacy, time or personal charge mismatch"):return false
    if not await reload_career():return false
    if not check(saved==await read_pointer_save(),"Family account changed after load"):return false
    if not await click("read-personal-profile",true) or not await click("profile-tab-1",true):return false
    var kept:=node("family-reading-saved") as Label
    if not check(kept!=null and node("family-roots")==null and
        ("Ferrybank Town" if mixed else "Northport Athletic") in kept.text.split("\n")[1],
        "Lost prior report or offered a duplicate"):return false
    return await capture_folio("03-album.png",node("family-programme"))

func option_key(key: String, delta: int) -> bool:
    var field := node(key) as OptionButton
    if not check(field!=null and field.is_visible_in_tree() and not field.disabled,"Missing choice "+key):return false
    var expected := field.selected + delta
    field.grab_focus()
    for i in 3:await process_frame
    await step(KEY_SPACE)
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
    var changed := node(key) as OptionButton
    return check(changed!=null and changed.selected==expected,"Value lost "+key)

# Keep navigation and confirmation in the same window input batch so
# a desktop hover cannot move the selection after checking the focused row.
func row_key(code:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=code
        root.push_input(event,true)
