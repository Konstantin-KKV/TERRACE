extends "phase8_platform_route.gd"

func pick_desk(id:String, index:int, expected:int)->bool:
    var picker:=platform_control(id) as OptionButton
    if not check(picker!=null and picker.item_count==expected and index>=0,"Missing edition "+id):return false
    if picker.selected==index:return true
    picker.grab_focus()
    for i in 3:await process_frame
    await step(KEY_SPACE)
    var menu:=picker.get_popup()
    for i in expected+2:
        if menu.get_focused_item()==index:break
        await step(KEY_DOWN if menu.get_focused_item()<index else KEY_UP)
    if not check(menu.visible and menu.get_focused_item()==index,"Wrong picker position"):return false
    await step(KEY_ENTER)
    for i in 7:await process_frame
    return check(picker.selected==index,"Wrong issue")

func capacity(before:Dictionary)->bool:
    var reports:Array=before.PersonalCareer.Press.Reports
    var first:Dictionary=reports[0]
    var feed:Array=before.Wire.Issues.filter(func(i):return i.Scope==4)
    feed.reverse()
    var old:=-1
    for i in feed.size():
        if feed[i].Source==first.Result:old=i
    if not check(old>0 and reports.size()==7,"Need an older edition"):return false
    var toggle:="wire-discussion-"+str(first.Post.Id.Value).replace("-","")
    var score:=str(first.Result.Value).replace("-","")
    for turn in 2:
        if turn==1 and not await reload_career():return false
        if not await click("nav-records",true) or not await click("read-newspaper",true):return false
        if not await pick_desk("wire-scope",4,5):return false
        if not check(platform_control(toggle)==null,"Stale link on current edition"):return false
        if not await pick_desk("wire-issue",old,feed.size()):return false
        var control:=platform_control(toggle)
        var credits:=platform_control("wire-credits")
        var headline:=platform_control("wire-report") as Label
        var page:=platform_control("campaign-scroll")
        if not check(control and credits and headline and page and headline.get_meta("source")==score and
            (not russian or (" v " not in headline.text and "—" in headline.text)) and
            control.global_position.y>=credits.get_global_rect().end.y and
            control.global_position.y-credits.get_global_rect().end.y<=16 and
            (platform_control("wire-letter") as Label).text==first.Copy and
            (platform_control("wire-clarification") as Label).text==first.Correction.Copy and
            not text_visible(reports[6].Copy) and not text_visible(reports[5].Copy),"Incorrect copy or wrong reader access"):return false
        if not await capture_folio("0"+str(1+turn*2)+"-issue.png",platform_control("wire-letter")):return false
        if not check(page.get_global_rect().encloses(control.get_global_rect()),"Discussion fell outside issue"):return false
        if not await click(toggle,true):return false
        var link:="paper-source-"+score
        var source:=platform_control(link) as Button
        var note:=platform_control("press-clarification") as Label
        if not check(source and note and first.Ground in source.text and first.Correction.Copy in note.text and
            text_visible(first.Post.Reply.Byline) and not text_visible(reports[6].Copy) and not text_visible(reports[5].Copy),
            "Wrong thread or author"):return false
        if not await capture_folio("0"+str(2+turn*2)+"-thread.png",control):return false
        if not check(page.get_global_rect().encloses(source.get_global_rect()) and
            page.get_global_rect().encloses(note.get_global_rect()),"Incomplete correspondence"):return false
        if turn==0:
            if not await pick_desk("wire-issue",0,feed.size()):return false
            if not check(platform_control(toggle)==null and platform_control(link)==null,"Stale original on next edition"):return false
            if not await pick_desk("wire-issue",old,feed.size()):return false
            if not check(platform_control(toggle)!=null and platform_control(link)==null,"Reopening attached an old expansion"):return false
        else:
            if not await click(link,true):return false
            var opened:=platform_control("archive-open-document")
            if not check(opened and opened.get_meta("history_id")==score,"Wrong source in archive"):return false
            if not await capture_folio("05-match.png",opened):return false
    if not check(before==await read_pointer_save(),"Reading the paper changed the campaign"):return false
    print("P9 ARCHIVED LETTER ",first.Byline," issue ",old," of ",feed.size()," original ",score)
    return true
