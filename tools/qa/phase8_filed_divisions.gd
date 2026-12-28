extends "phase8_season_album.gd"

func choose_filed(key:String,expected:String)->bool:
    var picker:=node(key) as OptionButton
    if not check(picker!=null and picker.is_visible_in_tree(),"Missing "+key):return false
    for i in picker.item_count:
        if str(picker.get_item_metadata(i))==expected:
            picker.select(i)
            picker.item_selected.emit(i)
            for frame in 5:await process_frame
            return true
    return check(false,"Lost filing for "+expected)

func capacity(before:Dictionary)->bool:
    var group:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0]
    var team:String=group.ClubId
    var notice:Dictionary=before.History.filter(func(h):return h.Type in ["DivisionPlacesDecided","LeagueDivisionChanges"])[0]
    var ids:Array=notice.RelatedEntityIds
    var pair:Array=before.Seasons.filter(func(s):return s.Id in [ids[0],ids[1]])
    var prior:Dictionary=pair.filter(func(s):return team in s.ParticipantClubIds)[0]
    var divisions:Array=[pair[0].CompetitionId,pair[1].CompetitionId]
    var next:Dictionary=before.Seasons.filter(func(s):return s.CompetitionId in divisions and not s.Id in [ids[0],ids[1]] and team in s.ParticipantClubIds)[0]
    if not await click("nav-world",true) or not await click("world-open-table",true):return false
    if not await choose_filed("table-competition",prior.CompetitionId) or not await choose_filed("table-season",prior.Id):return false
    var link:=node("division-destination") as Button
    var report:=node("table-season-report") as Label
    if not check(link!=null and link.is_visible_in_tree() and link.get_meta("decision","")==notice.Id and
        link.get_meta("season","")==next.Id and next.CompetitionName in link.text and next.Name in link.text and
        prior.CompetitionName in report.text and prior.Name in report.text,"Wrong prior table or club destination"):return false
    if not await capture_folio("01-filed.png",node("table-season")):return false
    var played:bool=next.get("CompletedOn")!=null
    if not check((node("division-opening")==null)==played,"Opening link outlived its match"):return false
    if not await click("division-destination",true):return false
    var current:=node("table-season") as OptionButton
    if not check(current!=null and str(current.get_item_metadata(current.selected))==next.Id,
        "Wrong eligibility after switch"):return false
    if not await capture_folio("02-roster.png",current):return false
    if not played:
        if not check(node("division-destination")==null,"An incoming document leaked into the next season"):return false
        if not await choose_filed("table-competition",prior.CompetitionId) or not await choose_filed("table-season",prior.Id):return false
        var games:Array=before.Fixtures.filter(func(f):return f.Id in next.FixtureIds and team in [f.HomeClubId,f.AwayClubId])
        games.sort_custom(func(a,b):return a.Date<b.Date)
        var first:String=games[0].Id
        if not check(node("division-opening").get_meta("fixture","")==first,"The wrong opener was offered"):return false
        if not await click("division-opening",true):return false
        var effect:=node("matchday-division") as Button
        var promoted:bool=prior.Id==ids[1]
        if not check(effect!=null and effect.get_meta("source","")==notice.Id.replace("-","") and
            effect.get_meta("fixture","")==first.replace("-","") and
            (effect.get_meta("support",0)>0)==promoted,"Wrong result, reaction or match"):return false
        if not await capture_folio("03-effect.png",effect):return false
        if not await click("matchday-division",true):return false
        if not check(node("archive-open-document").get_meta("history_id","")==notice.Id.replace("-",""),
            "The original filing was not available"):return false
    print("GODOT FILED DIVISION PASS ",prior.CompetitionName," ",notice.Date," ",next.CompetitionName," ",next.Name)
    return true
