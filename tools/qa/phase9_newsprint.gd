extends "phase8_newsroom_route.gd"

func prepare_home_display()->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor=1.25
        for frame in 8:await process_frame
    return await super.prepare_home_display()

func proof(report:Dictionary, tag:String)->bool:
    var zoom:=1.25 if OS.get_cmdline_user_args().has("--large-ui") else 1.0
    if not check(is_equal_approx(root.content_scale_factor,zoom),"Newsroom scale lost after load"):return false
    if not await super.proof(report,tag):return false
    var page:=page_item("campaign-scroll") as ScrollContainer
    var scope:=page_item("wire-scope")
    var index:=page_item("wire-digest")
    var article:=page_item("wire-letter")
    var source:=page_item("wire-source")
    var clarification:=page_item("wire-clarification")
    if not check(page and scope and index and article and source and clarification,"The reprint is incomplete"):return false
    var discussion:=find_button("wire-discussion-",true,true)
    var headline:=page_item("wire-report") as Label
    var today:=page_item("wire-today")
    var credits:=page_item("wire-credits")
    if not check(discussion and headline and today and credits and
        (not russian or (" v " not in headline.text and "—" in headline.text)) and
        discussion.global_position.y>=credits.get_global_rect().end.y and
        discussion.global_position.y-credits.get_global_rect().end.y<=16 and
        discussion.get_global_rect().end.y<=source.global_position.y and source.get_global_rect().end.y<=today.global_position.y,
        "Discussion is outside its edition"):return false
    if not await capture_folio(tag+"-column.png",scope):return false
    for part in [scope,index,article,clarification,source,discussion]:
        if not check(page.get_global_rect().encloses(part.get_global_rect()),"Clipped "+part.name):return false
    if not await click_button(discussion):return false
    if not await capture_folio(tag+"-letters.png",discussion):return false
    if not await click_button(discussion):return false
    print("P9 REPRINT ",zoom," page ",page.get_global_rect()," issue ",scope.get_global_rect()," copy ",article.get_global_rect(),
        " clarification ",clarification.get_global_rect()," source ",source.get_global_rect()," digest ",index.get_global_rect())
    return true
