extends "phase8_season_album.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-records",true) or not await click("read-newspaper",true):return false
    var title:=node("league-paper-title") as Label
    var byline:=node("league-paper-editor") as Label
    var country:Dictionary=before.Sandbox.Countries[0]
    var desk:Dictionary=country.Publication
    var first:Dictionary=country.Ends.filter(func(e):return e.Number==desk.EditorEnd)[0]
    if not check(title!=null and title.text==choose(desk.English,desk.Russian) and byline.text.contains(first.Partner),
        "Lost localized paper or editor"):return false
    var picker:=node("league-paper-issues") as OptionButton
    if not check(picker!=null and picker.item_count==18,"Missing league round"):return false
    var origin:String=node("league-paper-lead").get_meta("source")
    if not await capture_folio("01-latest.png",title):return false
    picker.select(17)
    picker.item_selected.emit(17)
    for frame in 6:await process_frame
    var lead:=node("league-paper-lead") as Button
    var other:=node("league-paper-other") as Button
    var event:String=lead.get_meta("source")
    if not check(event!=origin and lead.text.contains(first.Club) and not other.text.contains(first.Club) and
        other.get_meta("source")!=event,"League source crossed rounds or districts"):return false
    if not await capture_folio("02-first.png",title):return false
    if not await click("league-paper-lead",true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==event,"Article detached from result"):return false
    if not await capture_folio("03-score.png",node("archive-desk")):return false
    var key:=event.replace("-","")
    var score:Dictionary=before.History.filter(func(h):return h.Id.replace("-","")==key)[0]
    var season:Dictionary=before.Seasons.filter(func(s):return score.RelatedEntityIds[0] in s.FixtureIds)[0]
    if not await click("archive-open-news-desk",true):return false
    var article:=node("news-record-"+key) as Button
    var table:=node("news-score-season") as Button
    if not await capture_folio("04-clipping.png",node("news-masthead")):return false
    if not check(article!=null and score.Description==article.text.trim_suffix("  →") and table!=null and
        season.CompetitionName in table.text and "2026" in table.text and
        table.get_meta("season","")==season.Id.replace("-",""),"Wrong clipping, score or competition"):return false
    if not await click("news-record-"+key,true):return false
    if not check(node("archive-open-document").get_meta("history_id","")==event,"Clipping did not return to the original score"):return false
    if not await click("archive-open-news-desk",true) or not await click("news-score-season",true):return false
    var old:=node("table-season") as OptionButton
    if not check(old!=null and old.is_visible_in_tree() and str(old.get_item_metadata(old.selected))==season.Id,
        "Old score opened a different league or season"):return false
    if not await capture_folio("05-table.png",node("season-generic-return-week")):return false
    if not await click("season-generic-return-week",true):return false
    print("GODOT LOCAL PAPER PASS ",desk.English," ",first.Club," ",event)
    return true
