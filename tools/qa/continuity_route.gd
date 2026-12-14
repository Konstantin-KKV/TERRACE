extends "terrace_display_chain_route.gd"

# Run twice in separate processes with --continuity=<new 24-hex token>.
# Pass --reopen=<digest printed by the first process> only to the second.
# The primary route uses normal game commands throughout. Optional separate
# --zero-attendance runs only in its own profile, with one synthetic roster change.
const FILE := "user://campaign-save.json"

func action(code: String) -> bool:
    var target := named(code) as Button
    if not need(target!=null and target.is_visible_in_tree() and not target.disabled, "Cannot use "+code+" "+(target.tooltip_text if target else "")):return false
    return await activate(target)

func checkpoint(title: String) -> Dictionary:
    var state := await snapshot()
    if not need(not state.is_empty(),"Missing save after "+title):return {}
    print("CONTINUITY ",title," date=",state.CurrentDate," payments=",state.Transactions.size()," records=",state.History.size())
    return state

func nominate() -> bool:
    if not await action("nav-group") or not await action("read-admissions"):return false
    var candidates := named("assembly-recruitment-list") as ItemList
    if not need(candidates!=null and candidates.item_count>0,"No actual applicants"):return false
    if not await action("assembly-nominate-candidate"):return false
    if not named("admissions-file").is_visible_in_tree() and not await action("read-admissions"):return false
    var admit := button("Admit","Принять в группу")
    if admit!=null and admit.disabled:
        # A waiver explicitly spends confidence. Never edit the roster.
        for item in named("admissions-file").find_children("*","Button",true,false):
            if item.text.begins_with(local("Waive the rule","Исключение из правил")) and not item.disabled:
                if not await activate(item):return false
                break
        if not named("admissions-file").is_visible_in_tree() and not await action("read-admissions"):return false
        admit = button("Admit","Принять в группу")
    if not await activate(admit):return false
    var state := await checkpoint("admission")
    var candidates_in_state: Array = state.get("MembershipCandidacies",[])
    if not need(candidates_in_state.size()==1,"No unique admission paper"):return false
    var bid: Dictionary = candidates_in_state[0]
    var team: Dictionary = state.Organizations.filter(func(g):return gid(g.Id)==gid(bid.OrganizationId))[0]
    if not need(team.Members.size()==3 and team.Members.get(bid.CharacterId,0)>0,"New supporter did not join"):return false
    print("CONTINUITY member=",bid.CharacterId," confidence=",team.get("LeadershipConfidence"))
    return await shot("04-admission")

func make_order() -> bool:
    var sector := named("design-sector") as OptionButton
    if not need(sector!=null and sector.is_visible_in_tree() and sector.item_count>=2,"Workshop missing"):return false
    sector.select(1)
    sector.item_selected.emit(1)
    var title := named("design-name-input") as LineEdit
    title.text = local("Railway end","Железнодорожный сектор")
    title.text_changed.emit(title.text)
    if not await action("design-cut-cards"):return false
    await move_cut(2)
    if not await action("design-save") or not await action("workshop-review-saved-design"):return false
    var before := await checkpoint("saved design")
    if not await action("matchday-choreography-commit"):return false
    var paid := await checkpoint("paid display")
    if not need(paid.StandDesigns.size()==1 and paid.Choreographies.size()==1 and paid.Transactions.size()==before.Transactions.size()+1,
        "Expected one workshop design and one debit"):return false
    var order: Dictionary = paid.Choreographies[0]
    if not need(gid(order.Design.DesignId)==gid(paid.StandDesigns[0].Id) and order.Design.Revision==1 and order.Cost>0
        and gid(order.TransactionId)==gid(paid.Transactions.back().Id) and -order.Cost==paid.Transactions.back().Amount,
        "Order did not purchase the saved revision"):return false
    print("CONTINUITY ordered ",order.Id," price=",order.Cost," minimum=",order.MinimumParticipants)
    return await shot("03-paid-home")

func raise_banner() -> bool:
    if not await action("nav-culture"):return false
    var tabs := named("workshop-tabs") as TabContainer
    tabs.current_tab = 1
    await process_frame
    var title := named("banner-name-input") as LineEdit
    var lettering := named("banner-lettering-input") as LineEdit
    title.text = local("Mill gate banner","Знамя у проходной")
    title.text_changed.emit(title.text)
    lettering.text = "NORTH END"
    lettering.text_changed.emit(lettering.text)
    if not await action("banner-make") or not await action("banner-open-booking"):return false
    if not await action("matchday-book-on-ticket-home-banner") or not await action("nav-culture"):return false
    tabs.current_tab = 1
    await process_frame
    if not await activate(button("Book banner for fixture","Назначить баннер на матч")):return false
    var booked := await checkpoint("banner")
    if not need(booked.Banners.size()==1 and booked.MatchdayPlans.size()==1,"Workshop booking missing"):return false
    return await shot("03b-banner")

func book_away() -> bool:
    if not await action("nav-matchday"):return false
    var matches := named("fixture-binding").find_children("*","Button",true,false).filter(func(b):return b.has_meta("fixture_id"))
    if not need(matches.size()>=2,"Missing next away fixture") or not await activate(matches[1]):return false
    if not await action("travel-preview-away-rail") or not await action("travel-focus-fare"):return false
    var preview := await checkpoint("away quote")
    if not await action("matchday-book-in-details-away-rail"):return false
    var paid := await checkpoint("away purchase")
    var trip: Dictionary = paid.MatchdayPlans.back()
    if not need(paid.MatchdayPlans.size()==preview.MatchdayPlans.size()+1 and paid.Transactions.size()==preview.Transactions.size()+1
        and trip.OptionId=="away-rail" and gid(trip.TransactionId)==gid(paid.Transactions.back().Id) and paid.Transactions.back().Amount==-trip.Cost,
        "Fare did not produce the agreed debit"):return false
    return await shot("05-paid-away")

func inspect_history(state: Dictionary) -> bool:
    var order: Dictionary = state.Choreographies[0]
    if not await open_filed_source(gid(order.Outcome.HistoryId)):return false
    var report := named("home-display-result")
    if not need(report!=null and report.is_visible_in_tree() and gid(report.get_meta("display_id"))==gid(order.Id),"Wrong display report"):return false
    if not await action("nav-museum") or not await action("read-visits"):return false
    var index := named("album-index") as ItemList
    if not need(index!=null and index.is_visible_in_tree() and index.item_count>=2,"Album lacks the home or away match: "+str(index.item_count if index else -1)):return false
    var ids := []
    for row in index.item_count:
        index.select(row)
        index.item_selected.emit(row)
        await process_frame
        var item := named("album-open-match")
        if not need(item!=null and item.is_visible_in_tree(),"Ticket has no source fixture"):return false
        ids.append(gid(item.get_meta("fixture_id","")))
    var trips: Array = state.MatchdayPlans.filter(func(plan):return gid(plan.OrganizationId)==gid(order.OrganizationId) and plan.OptionId=="away-rail")
    if not need(trips.size()==1 and gid(order.FixtureId) in ids and gid(trips[0].FixtureId) in ids,"Wrong matches in ticket album "+str(ids)):return false
    return await shot("06-museum")

func short_staffed() -> bool:
    if not await action("nav-overview"):return false
    var pattern := button("Card stripes","Полосы из карточек")
    if not await activate(pattern):return false
    if not await activate(button("Pay 140 and confirm Card stripes","Внести 140 и утвердить «Полосы из карточек»")):return false
    var quote := await checkpoint("short-handed order")
    if not need(quote.Choreographies.size()==2 and quote.Choreographies.back().MinimumParticipants==4,"Wrong large display order"):return false
    if not await action("campaign-advance-fixture"):return false
    var after := await checkpoint("short-handed result")
    var incomplete: Dictionary = after.Choreographies.back()
    print("CONTINUITY incomplete=",incomplete.Outcome)
    if not need(incomplete.Outcome!=null and int(incomplete.Outcome.Result)==1 and incomplete.Outcome.OrganizerParticipantIds.size()<4
        and after.Choreographies.front().Outcome.Result==2,"A short-handed display did not preserve the first complete result"):return false
    if not await open_filed_source(gid(incomplete.Outcome.HistoryId)):return false
    return await shot("07-shortfall",named("home-display-result"))

func first_session() -> bool:
    if not await action("hq-rent-room") or not await action("hq-fit-out-room"):return false
    var leased := await checkpoint("rent and fit-out")
    if not need(leased.HeadquartersImprovements.size()==1 and leased.HeadquartersDecisions.size()==1,"Missing premises work"):return false
    if not await council_to_order() or not await make_order() or not await raise_banner():return false
    if not await action("campaign-advance-fixture"):return false
    var home := await checkpoint("home result")
    if not need(home.Choreographies[0].Outcome!=null and home.Choreographies[0].Outcome.Result==2
        and home.HeadquartersImprovements[0].ReadyOn<=home.CurrentDate and home.HeadquartersCharges.size()>=4,
        "Expected the completed display, fitted room and first weekly payment"):return false
    print("CONTINUITY home=",home.Choreographies[0].Outcome)
    if not await nominate() or not await book_away() or not await action("campaign-advance-fixture"):return false
    var played := await checkpoint("away result")
    if not need(played.MatchdayPlans.back().Outcome!=null and played.MatchdayPlans.back().Outcome.AttendeeIds.size()>0,"Away travel not recorded"):return false
    if not await inspect_history(played):return false
    if not await short_staffed():return false
    if (await checkpoint("exit")).is_empty():return false
    print("CONTINUITY EXIT sha256=",FileAccess.get_sha256(FILE))
    return true

func second_session(before: Dictionary) -> bool:
    for frame in 900:
        await process_frame
        if named("campaign-loading")==null:break
    var current := await checkpoint("restarted")
    for field in ["CurrentDate","PassportStamps","Banners","Organizations","Transactions","History","HeadquartersDecisions","HeadquartersImprovements","HeadquartersCharges","MembershipCandidacies","PolicyDisputes","StandDesigns","Choreographies","MatchdayPlans","Fixtures"]:
        if not need(before.has(field) and current.get(field)==before[field],"Campaign changed on restart: "+field):return false
    if not need(current.Choreographies.size()==2 and current.Choreographies[0].Outcome.Result==2
        and current.Choreographies[1].Outcome.Result==1 and current.PolicyDisputes.front().SettledHistoryId!=null,
        "Reload lost full or partial display or council decision"):return false
    if not await inspect_history(current):return false
    if not await action("campaign-advance-day"):return false
    var next := await checkpoint("continued")
    if not need(next.CurrentDate!=current.CurrentDate and next.Choreographies==current.Choreographies,"Campaign not playable after reload"):return false
    print("GODOT CONTINUITY PASS ",next.CurrentDate)
    return true

func make_inactive(paid: Dictionary) -> bool:
    # No player action marks the entire roster inactive. Change only membership
    # in this isolated save; the real engine must compute everything after that.
    var expected := paid.duplicate(true)
    var teams: Array = expected.Organizations.filter(func(g):return gid(g.Id)==gid(paid.Choreographies.front().OrganizationId))
    if not need(teams.size()==1 and teams[0].Members.size()==2,"Unexpected initial roster"):return false
    var data := FileAccess.get_file_as_string(FILE)
    var members: Dictionary = teams[0].Members
    for member in members:
        var regex := RegEx.new()
        var prefix := '"'+str(member)+'"'
        if regex.compile(prefix+'\\s*:\\s*'+str(int(members[member]))+'(?=\\s*[,}])')!=OK:return false
        var occurrences := regex.search_all(data)
        if not need(occurrences.size()==1,"Ambiguous membership record for "+str(member)):return false
        var match_token := occurrences[0]
        members[member] = 6.0 # MembershipStatus.InactiveMember
        data = data.left(match_token.get_start())+prefix+':6'+data.substr(match_token.get_end())
    if not need(JSON.parse_string(data)==expected,"Synthetic setup changed unrelated fields"):return false
    var file := FileAccess.open(FILE,FileAccess.WRITE)
    if not need(file!=null,"Cannot write test roster"):return false
    file.store_string(data)
    file.close()
    print("CONTINUITY SYNTHETIC SETUP two inactive members after payment")
    if not await activate(button("Load","Загрузить")):return false
    for frame in 900:
        await process_frame
        if named("campaign-loading")==null:break
    if not need(named("campaign-status").text==local("Campaign loaded.","Кампания загружена."),"Inactive profile did not load"):return false
    var ready := await checkpoint("inactive before fixture")
    return need(ready.Organizations==expected.Organizations and ready.Transactions==paid.Transactions and ready.MatchdayPlans==paid.MatchdayPlans
        and ready.Choreographies==paid.Choreographies and ready.Choreographies[0].Outcome==null,"Roster or paid order not restored")

func inspect_zero(state: Dictionary) -> bool:
    var order: Dictionary = state.Choreographies.front()
    if not need(order.Outcome!=null and order.get("Cancellation")==null,"Display never resolved"):return false
    var result: Dictionary = order.Outcome
    print("CONTINUITY zero=",result)
    var booked: Array = state.MatchdayPlans.filter(func(p):return gid(p.FixtureId)==gid(order.FixtureId) and gid(p.OrganizationId)==gid(order.OrganizationId))
    if not need(booked.size()==1 and booked[0].Outcome!=null and booked[0].Outcome.AttendeeIds.is_empty(),"No confirmed zero attendance for the group"):return false
    if not need(result.Result==0 and result.Quality==0 and result.OrganizerParticipantIds.is_empty()
        and result.PartnerParticipantIds.is_empty() and result.RelationshipHistoryId==null,
        "Expected NotDisplayed without participants or quality"):return false
    var debits: Array = state.Transactions.filter(func(t):return gid(t.Id)==gid(order.TransactionId))
    if not need(debits.size()==1 and debits[0].Amount==-order.Cost,"Lost original charge"):return false
    if not await open_filed_source(gid(result.HistoryId)):return false
    var receipt := named("home-display-result")
    var figure := named("home-display-attendance")
    if not need(receipt!=null and gid(receipt.get_meta("display_id"))==gid(order.Id) and figure!=null
        and figure.get_meta("participants")==0 and figure.get_meta("quality")==0,"Receipt disagrees with saved failure"):return false
    if not await shot("zero-receipt",receipt):return false
    var stamp := named("display-approval-stamp") as Label
    if not need(stamp!=null and stamp.is_visible_in_tree(),"Missing approved design caption"):return false
    print("CONTINUITY approved design width=",stamp.size.x," lines=",stamp.get_line_count())
    if not need(stamp.size.x>=180 and stamp.get_line_count() in [1,2],"Approved artwork caption collapsed"):return false
    var stage := named("matchday-stand-stage")
    if not need(stage!=null and stage.is_visible_in_tree(),"Stand missing after failed display"):return false
    if not await shot("zero-attendance", stage, 0.04):return false
    var observation := {}
    for field in ["coverage","visible_extent","deployed_cells","rendered_people","positioned_holders"]:
        observation[field] = stage.get_meta(field,-1)
    print("CONTINUITY rendered=",observation," result=",named("home-display-outcome").text)
    return need(observation.values().all(func(v):return v==0) and not stage.get_meta("display_withdrawn",true)
        and not stage.get_meta("playing",false) and not stage.get_meta("group_banner",true)
        and named("matchday-replay")==null,"Incorrect deployment, replay or attendance in failed display")

func zero_session(before: Dictionary) -> bool:
    if before.is_empty():
        if not await action("hq-workshop-order") or not await make_order():return false
        if not await action("matchday-book-on-ticket-home-banner"):return false
        if not await make_inactive(await checkpoint("real paid order")):return false
        if not await action("campaign-advance-fixture"):return false
        if not await inspect_zero(await checkpoint("no show")):return false
        print("CONTINUITY EXIT sha256=",FileAccess.get_sha256(FILE))
        return true
    for frame in 900:
        await process_frame
        if named("campaign-loading")==null:break
    var current := await checkpoint("no show restarted")
    for field in ["CurrentDate","Organizations","Transactions","History","StandDesigns","Choreographies","MatchdayPlans","Fixtures"]:
        if not need(before.has(field) and current.get(field)==before[field],"No-show campaign changed: "+field):return false
    if not await inspect_zero(current):return false
    print("GODOT NOT DISPLAYED PASS ",current.CurrentDate)
    return true

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    folder = OS.get_environment("TERRACE_CAPTURE_DIR")
    var token := ""
    var digest := ""
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--continuity="): token = arg.trim_prefix("--continuity=")
        if arg.begins_with("--reopen="): digest = arg.trim_prefix("--reopen=")
    if not need(token.length()==24 and token.is_valid_hex_number(false),"Use a fresh 24-hex continuity token"):
        quit(1)
        return
    var zero := OS.get_cmdline_user_args().has("--zero-attendance")
    var profile := ("terrace-no-show-" if zero else "terrace-continuity-")+token
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    var reopen := not digest.is_empty()
    if not need(ProjectSettings.globalize_path(FILE).get_base_dir().get_file()==profile and FileAccess.file_exists(FILE)==reopen
        and (not reopen or FileAccess.get_sha256(FILE)==digest),"Unsafe or changed isolated profile"):
        quit(1)
        return
    var before: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(FILE)) if reopen else {}
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    var launch := named("start-continue" if reopen else "start-new") as Button
    if not need(launch!=null and launch.is_visible_in_tree() and not launch.disabled,"Start menu unavailable"):
        quit(1)
        return
    launch.pressed.emit()
    await scene_changed
    var completed: bool
    if zero:completed = await zero_session(before)
    else:completed = await second_session(before) if reopen else await first_session()
    if failed or not completed:quit(1)
    else:root.close_requested.emit()
