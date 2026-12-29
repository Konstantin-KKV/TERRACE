extends "phase9_story.gd"

func select_line(picker:OptionButton,index:int)->bool:
    if not check(picker!=null and picker.visible and not picker.disabled,"Missing choice"):return false
    var previous:=picker.selected
    picker.grab_focus()
    for i in 4:await process_frame
    await step(KEY_SPACE)
    var menu:=picker.get_popup()
    for i in 20:
        if menu.visible and menu.has_focus():break
        await process_frame
    if not check(menu.visible and menu.has_focus(),"No popup "+str(picker.name)):return false
    var started:=menu.get_focused_item()
    for i in picker.item_count+2:
        if menu.get_focused_item()==index:break
        await step(KEY_DOWN if menu.get_focused_item()<index else KEY_UP)
    if not check(menu.get_focused_item()==index,"Unable to focus "+str(index)):return false
    await step(KEY_ENTER)
    for i in 6:await process_frame
    print("CREDIT PICK ",picker.name," old=",previous," focus=",started," wanted=",index," actual=",picker.selected)
    return check(picker.selected==index,"Wrong selection in "+str(picker.name)+" -> "+str(index))

func enter_words(control:Control,words:String)->bool:
    control.grab_focus()
    for i in 4:await process_frame
    if control is LineEdit and not control.is_editing():await step(KEY_ENTER)
    control.select_all()
    for ch in words:
        for down in [true,false]:
            var event:=InputEventKey.new()
            event.unicode=ch.unicode_at(0)
            event.keycode=event.unicode
            event.pressed=down
            root.push_input(event,true)
            await process_frame
    return check(control.text==words,"Wrong text "+control.text)

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var own:="--own-name" in flags
    var hidden:="--private" in flags
    if not await click("read-duties",true):return false
    if not await select_line(node("career-duty-kind") as OptionButton,1):return false
    var box:=node("career-duty-byline") as OptionButton
    if hidden:
        if not check(box==null,"A private pen name was offered"):return false
    else:
        if not check(box and box.selected==0 and box.get_item_text(1)=="Platform Seven","Implicit or unavailable pen name"):return false
        if not own and not await select_line(box,1):return false
    if not await enter_words(node("career-duty-title"),choose("Night","Ночь")):return false
    if not await enter_words(node("career-duty-copy"),choose("Last train","Последний поезд")):return false
    if not await capture_folio("01-copy.png",node("career-duty-title")):return false
    if not check(before==await read_pointer_save(),"Unprinted draft changed play"):return false
    if not await click("career-duty-print",true):return false
    var after:=await read_pointer_save()
    if not check(after.FanzineIssues.size()==1 and after.Transactions.size()==before.Transactions.size()+1,
        "An issue should be paid once"):return false
    var paper:Dictionary=after.FanzineIssues[0]
    var duty:Dictionary=after.PersonalCareer.Duties.back()
    if not check(paper.Id.Value==duty.Subject and paper.EditorId.Value==after.PersonalCareer.CharacterId.Value and
        after.PersonalCareer.Names==before.PersonalCareer.Names and after.PersonalCareer.IsPersonalMode,
        "Publishing changed the author or their name register"):return false
    var alias:=not (hidden or own)
    if not check((paper.get("Byline")!=null)==alias and (not alias or
        (paper.Byline.Name=="Platform Seven" and after.FormatVersion==320)),"Missing consent or an invented credit"):return false
    if not await reload_career() or not check(after==await read_pointer_save(),"Lost credit after reload"):return false
    if not await click("read-career-path",true):return false
    var entries:=node("career-path-events") as ItemList
    entries.grab_focus()
    await turn_story(KEY_HOME)
    for i in mini(9,entries.item_count):
        if current_story()==duty.Record.Value:break
        await turn_story(KEY_DOWN)
    if not check(current_story()==duty.Record.Value,"Cannot reach issue from the diary"):return false
    if not await click("career-read-issue",true):return false
    var nameplate:=node("career-issue-signature") as Label
    if not check(nameplate and ("Platform Seven" in nameplate.text)==alias,"Wrong signature on the archived sheet"):return false
    if not await capture_folio("02-print.png",node("career-issue-sheet")):return false
    print("GODOT MY BYLINE PASS ",root.size," ",nameplate.text," cost=",paper.Cost)
    return true

func capacity(before:Dictionary)->bool:
    if not await click("nav-museum",true) or not await click("museum-tab-editions",true):return false
    for i in 8:await process_frame
    var menu:=node("museum-edition-signer") as OptionButton
    var search:=node("museum-edition-search") as LineEdit
    var list:=node("museum-edition-list") as ItemList
    if not check(menu and menu.item_count==3 and menu.visible and list and list.item_count==2,
        "Published names were merged or missing"):return false
    for index in [1,2]:
        if not await select_line(menu,index):return false
        var issue:Dictionary=before.FanzineIssues.filter(func(row):return row.Byline.Name in menu.get_item_text(index)).front()
        if not check(list.item_count==1 and list.get_item_metadata(0)==issue.Id.Value and
            issue.Byline.Name in (node("museum-edition-signature") as Label).text,
            "The credit filter found the author's other signature"):return false
    if not await select_line(menu,0) or not check(list.item_count==2,"Filter did not reset"):return false
    for step_index in 2:
        var issue:Dictionary=before.FanzineIssues[step_index]
        var written:String=issue.Byline.Name
        if not await enter_words(search,written):return false
        for i in 9:await process_frame
        var signed:=node("museum-edition-signature") as Label
        if not check(signed and written in signed.text and "Private label" not in signed.text and list.item_count==1 and
            list.get_item_metadata(0)==issue.Id.Value,"Wrong print in name search"):return false
        if not await capture_folio("0"+str(step_index+1)+"-archive.png",node("museum-edition-sheet")):return false
    if not await enter_words(search,"Private label"):return false
    for i in 7:await process_frame
    if not check(list.item_count==0 and not node("museum-edition-sheet").is_visible_in_tree(),"Private name found in public credits"):return false
    if not check(before==await read_pointer_save(),"Reading billed another issue"):return false
    if not await reload_career() or not check(before==await read_pointer_save(),"Public shelf changed on reload"):return false
    print("GODOT ARCHIVED BYLINE PASS ",root.size," two printed names, one editor")
    return true
