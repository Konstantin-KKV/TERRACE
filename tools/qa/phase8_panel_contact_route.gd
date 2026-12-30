extends "phase8_away_run_route.gd"

# Same interactions and camera as the real Workshop route. Force only the
# already-visible stage to redraw. Keep instrumentation outside measured draws.
func frame(label:String) -> bool:
    if not await super.frame(label):return false
    var stage := named("run-stage")
    if not OS.get_cmdline_user_args().has("--quota"):return true
    var hands := 2 if label=="01-held" else 1
    var pieces := 20 if label=="01-held" else 10
    var evidence := {}
    for key in ["positioned_holders","rendered_people","visible_gripping_hands","background_marks",
            "cutout_count","deployed_cells","suspended_panels","panel_posts","panel_bystanders","panel_bays",
            "panel_lower_lines","panel_lower_cuts","panel_lower_grips","panel_contact_points","individual_panel_stands"]:
        evidence[key]=stage.get_meta(key,-1)
    print("PANEL CONTACT ",label," ",JSON.stringify(evidence))
    if not need(stage.get_meta("rendered_people")==hands and stage.get_meta("positioned_holders")==hands and
        stage.get_meta("visible_gripping_hands")==2*hands and stage.get_meta("deployed_cells")==pieces and
        stage.get_meta("suspended_panels")==pieces,"Wrong holders or exposed panel count"):return false
    if not OS.get_cmdline_user_args().has("--reference"):
        if not need(evidence.panel_contact_points==pieces,"Each exposed card requires an actual attachment"):return false
        if not need(evidence.individual_panel_stands==(1 if label=="01-held" else 0),"Detached card lacks a foot"):return false
        if not need(stage.get_meta("panel_posts",0)==2 and stage.get_meta("panel_bays",0)==1,"No anchored span"):return false
        if label=="03-centred" and not need(evidence.panel_lower_lines==1 and evidence.panel_lower_cuts==5 and
            evidence.panel_lower_grips==1,"Expected one centred span with a single real holder"):return false
        if label=="03-centred" and not need(stage.get_meta("panel_bystanders",0)>0 and stage.get_meta("panel_bystanders")<=4,"No spare spectators or duplicated flank"):return false
        # Phase 9 gangway exclusions. Measured on bdd8d28f, before the rigging changes.
        var public_count := 164 if label=="01-held" else 61
        if not need(stage.get_meta("background_marks")==public_count,"Changed the number of ordinary spectators"):return false
        var action := local("Try one fewer","Убрать одного") if hands==2 else local("Bring one back","Вернуть одного")
        if not need((named("run-sparse") as Button).text==action,"Toggle should state the next action"):return false
        if hands==1 and not need((named("run-source") as Label).text.contains(local("Crew 1 of 2","Состав 1 из 2")),"No attendance context"):return false
    if label!="03-centred" or OS.get_environment("TERRACE_TRACE_BENCH")!="1":return true
    var bank := []
    var stock := []
    var mem := []
    var last := -1
    for i in 106:
        stage.queue_redraw()
        await process_frame
        await present_frame()
        var t: PackedInt64Array = stage.get_meta("trace72")
        if not need(t[0]!=last,"Stale frame"):return false
        last=t[0]
        if i>=10:
            bank.append(t[1])
            stock.append(t[2])
            mem.append(t[3])
    for samples in [bank,stock,mem]:samples.sort()
    print("PANEL TIMING ",JSON.stringify({"window":str(root.size),"samples":bank.size(),
        "bank_us":[bank[48],bank[91]],"material_us":[stock[48],stock[91]],"bytes":[mem[48],mem[91]]}))
    return true
