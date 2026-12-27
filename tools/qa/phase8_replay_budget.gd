extends "phase8_stand_profile.gd"

# Inherits paid deployment, stadium entry, historical re-entry, save equality,
# unmodified frame arrays and the full crowd, contact and material trace.
func measure(stage: Control, people: int, extent: float, label: String, viewport: RID) -> bool:
    var host := root.get_node_or_null("presentation-audio")
    if not need(host!=null and host.has_meta("stand_mix_us"), "Mix trace unavailable"): return false
    var series: Array = []
    var sample := func():
        if stage.get_meta("playing",false):
            series.append([int(stage.get_meta("trace_replay_hz")),int(stage.get_meta("trace_effects")),
                int(host.get_meta("stand_mix_us")),int(host.get_meta("stand_sources")),
                int(host.get_meta("stand_pcm_bytes")),int(stage.get_meta("rendered_people")),
                int(stage.get_meta("positioned_holders")),int(stage.get_meta("atmosphere_cues")),
                int(stage.get_meta("trace_atmosphere_us")),int(stage.get_meta("trace72")[0])])
    RenderingServer.frame_post_draw.connect(sample)
    var ok := await super.measure(stage,people,extent,label,viewport)
    RenderingServer.frame_post_draw.disconnect(sample)
    if not ok or not need(series.size()>20, "No live replay samples"):return false
    var rates := {}
    var levels := {}
    var active := 0
    var peak := 0
    var mix := []
    for row in series:
        rates[row[0]]=true
        levels[row[1]]=true
        active=maxi(active,row[3])
        peak=maxi(peak,row[4])
        mix.append(row[2])
        if not need(row[5]==people and row[6]==mini(people,7) and row[7]==255,
                "Adaptive redraw changed the audience, holders or purchased cues"):return false
    mix.sort()
    var file:=FileAccess.open(folder.path_join("mix-%04d-%s.json" % [people,label]),FileAccess.WRITE)
    if not need(file!=null,"Missing mix trace"):return false
    file.store_string(JSON.stringify(series))
    file.close()
    print("LIVE STAND ",people," ",label," Hz=",rates.keys()," effects=",levels.keys(),
        " active=",active," bytes=",peak," mix p95 us=",percentile(mix,0.95))
    if not need(peak>0 and active>0 and not levels.has(0),"Stand audio or animated cues dropped"):return false
    if OS.get_environment("TERRACE_TRACE_REPLAY_US")=="1":
        if not need(rates.has(30) and rates.has(20) and levels.has(1),"Forced deadline did not lower redraw cost"):return false
    return need(stage.get_meta("trace_effects")==2 and stage.get_meta("trace_replay_hz")==60,
        "Replay budget leaked into the historical still")
