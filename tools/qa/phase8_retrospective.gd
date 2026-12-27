extends "phase8_timeline.gd"

func follow_proof(key:String,expected:String)->bool:
    var link:=node(key) as Button
    if not check(link!=null and link.is_visible_in_tree() and link.get_meta("source","")==expected,"Wrong source "+key):return false
    if not await capture_folio(key+".png",link) or not await click(key,true):return false
    for frame in 7:await process_frame
    var read:=node("archive-open-document") as Control
    return check(read!=null and read.is_visible_in_tree() and read.get_meta("history_id","")==expected,"Wrong document from "+key)

func capacity(before:Dictionary)->bool:
    var old:Dictionary=before.OldEnd
    var public_id:String=old.First.Report.Value.replace("-","")
    var held:String=old.Refit.Reopened.Value.replace("-","")
    if not await click("nav-overview",true) or not await follow_proof("hq-keeper",held):return false
    if not await click("nav-world",true) or not await click("world-atlas-city-Moscow",true):return false
    if not await follow_proof("atlas-former-ground",held):return false
    if not await click("nav-records",true) or not await click("read-newspaper",true):return false
    var article:=node("news-old-ground") as Button
    if not check(article!=null and article.text.contains("North Bank Ground") and not article.text.contains("Wharf Park"),"Future venue in old dispatch"):return false
    if not await follow_proof("news-old-ground",public_id):return false
    if not await click("archive-open-news-desk",true):return false
    if not check(node("news-old-ground")==null,"Current retrospective leaked into a past article"):return false
    if not await capture_folio("04-clipping.png",node("news-masthead")):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var after:=read_slot()
    if not check(after.OldEnd==old and after.History==before.History,"Source changed after reading"):return false
    print("GODOT ARCHIVE RETROSPECTIVE PASS ",public_id," ",held)
    return true
