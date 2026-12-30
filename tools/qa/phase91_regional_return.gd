extends "phase9_routes.gd"

# The parent launches the actual menu on an isolated copy of TERRACE_QA_CAREER_SLOT.
# Restrict the league checks to this club. A pilot league also finishes in these worlds.
func contribution(before:Dictionary)->bool:
    var origin:Dictionary=before.CircuitOrigin
    var folder:=OS.get_environment("TERRACE_QA_CAREER_SLOT").get_base_dir().get_base_dir().get_file()
    if not check(origin.Key==folder and origin.Seed==99 and before.CurrentDate=="2027-07-01" and
            before.PersonalCareer.IsPersonalMode and origin.Group==before.SelectedOrganizationId,
            "Expected the personal one-year checkpoint for "+folder):return false
    var person:String=before.PersonalCareer.CharacterId.Value
    var groups:Array=before.Organizations.filter(func(g):return g.Id==origin.Group)
    if not check(groups.size()==1 and groups[0].ClubId==origin.Club and groups[0].Members.has(person),
            "Wrong person, organization or club"):return false
    var seasons:Array=before.Seasons.filter(func(s):return origin.Club in s.ParticipantClubIds)
    var closed:Array=seasons.filter(func(s):return s.get("CompletedOn")!=null)
    var current:Array=seasons.filter(func(s):return s.get("CompletedOn")==null)
    if not check(closed.size()==1 and current.size()==1,"Missing league transition"):return false
    var first:Dictionary=closed[0]
    var second:Dictionary=current[0]
    var records:Array=before.History.filter(func(r):return r.Id==first.CompletionHistoryId and r.Type=="SeasonCompleted" and r.Date==first.CompletedOn and first.Id in r.RelatedEntityIds)
    if not check(records.size()==1 and first.Id!=second.Id,"Missing local season record"):return false
    var fixtures:={}
    for match_row in before.Fixtures:
        if not check(not fixtures.has(match_row.Id),"Duplicate fixture"):return false
        fixtures[match_row.Id]=match_row
    var seen:={}
    var games:=[]
    for season in [first,second]:
        var played:=0
        var upcoming:=0
        for id in season.FixtureIds:
            if not check(fixtures.has(id) and not seen.has(id),"Missing or reused fixture"):return false
            seen[id]=true
            var game:Dictionary=fixtures[id]
            if season.Id==first.Id and not check(game.get("Result")!=null,"Missing result"):return false
            if origin.Club in [game.HomeClubId,game.AwayClubId]:
                if game.get("Result")!=null:played+=1
                elif game.Date>=before.CurrentDate:upcoming+=1
        games.append([played,upcoming])
    if not check(games[0][0]>0 and games[1][1]>0,"No past or upcoming club match"):return false
    for page in ["read-sport","read-membership","read-annual"]:
        if not await page9(page):return false
    if not await click("campaign-save-command",true):return false
    if not check(read_slot()==before,"Reading changed the year"):return false
    if not await reload_career() or not await click("campaign-advance-day",true):return false
    for frame in 8:await process_frame
    if not await click("campaign-save-command",true):return false
    var after:=read_slot()
    if not check(after.CurrentDate=="2027-07-02" and after.CircuitOrigin==origin and
            after.SelectedOrganizationId==origin.Group and after.PersonalCareer.CharacterId.Value==person and
            first in after.Seasons and records[0] in after.History,"Changed identity or season on return"):return false
    if not await reload_career() or not await page9("read-sport"):return false
    if not await click("campaign-save-command",true) or not check(after==read_slot(),"Reload drift"):return false
    print("P91 YEAR PASS ",origin.Key," ",first.CompletedOn," ",games[0][0]," ",games[1][0]," ",
        games[1][1]," ",before.History.size()," ",person," ",FileAccess.get_sha256(save_path))
    return true
