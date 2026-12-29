extends "phase9_chorus.gd"

# Compare the review player with the first rendered Play frame. The audio
# stream is read from the normal mixer. Never inject a chant or a goal.
var recording:AudioEffectRecord
var passage:Window
var lead:AudioStreamPlayer
var drums:AudioStreamPlayer
var no_voices:=false
var started:=0
var paused_at:=0.0
var take:="first"
var traces:=[]
var index:=0
var root_dir:=""
var was:=""

func sample()->void:
    var moment:String=passage.get_meta("moment")
    var stamp:=Time.get_ticks_usec()
    if moment!=was:
        if moment=="Play":started=stamp
        print("CLOCK MARK ",moment," elapsed=",stamp," playing=",passage.get_meta("playing"))
        was=moment
    if moment!="Play" or not passage.get_meta("playing"):return
    if take=="first" and started<=0:return
    var seconds:=paused_at+(stamp-started)/1000000.0
    var progress:float=passage.get_meta("review_seconds",-1.0)
    traces.append([take,seconds,progress,lead.get_playback_position() if lead.playing else -1.0,
        lead.pitch_scale,drums.get_playback_position() if drums.playing else -1.0,
        AudioServer.get_time_since_last_mix(),AudioServer.get_time_to_next_mix()])

func quiet()->bool:
    var until:=Time.get_ticks_msec()+3600
    while Time.get_ticks_msec()<until:
        await process_frame
        if not lead.playing and not drums.playing:return true
    return check(false,"Music continued on pause")

func gate_button(window:Window,key:String)->bool:
    if key=="review-play" and recording==null:
        passage=window
        recording=AudioEffectRecord.new()
        recording.format=AudioStreamWAV.FORMAT_16_BITS
        index=AudioServer.get_bus_effect_count(0)
        AudioServer.add_bus_effect(0,recording)
        recording.set_recording_active(true)
        RenderingServer.frame_post_draw.connect(sample)
    if key=="review-close":
        if not check(passage.get_meta("moment")=="Play" and not passage.get_meta("playing"),"Need paused play"):return false
        if not await quiet():return false
        paused_at=3.2*.48
        for pass_name in ["seek","resume"]:
            take=pass_name
            started=Time.get_ticks_usec()
            if not await super.gate_button(window,"review-play"):return false
            await create_timer(.61).timeout
            if not await super.gate_button(window,"review-play"):return false
            paused_at+=(Time.get_ticks_usec()-started)/1000000.0
            if not check(not passage.get_meta("playing") and passage.get_meta("moment")=="Play","Unexpected seek"):return false
            if not await quiet():return false
        RenderingServer.frame_post_draw.disconnect(sample)
        recording.set_recording_active(false)
        var pcm:=recording.get_recording()
        AudioServer.remove_bus_effect(0,index)
        if not check(pcm!=null and pcm.get_length()>4 and pcm.save_to_wav(root_dir.path_join("review.wav"))==OK,
            "No recorded play"):return false
    return await super.gate_button(window,key)

func capacity(before:Dictionary)->bool:
    root.always_on_top=true
    root_dir=OS.get_environment("TERRACE_CAPTURE_DIR")
    if not check(root_dir.is_absolute_path() and not FileAccess.file_exists(root_dir.path_join("review.wav")) and
        OS.get_cmdline_user_args().has("--procedural-audio"),"Need new isolated generated audio review"):return false
    var plans:Array=before.ChantPlans.filter(func(p):return p.FixtureId==before.Fixtures[0].Id and p.OrganizationId==before.SelectedOrganizationId)
    no_voices=plans.is_empty()
    var echo:bool=not no_voices and plans.front().MotifId=="two-ends-echo"
    var mix:=root.get_node("presentation-audio")
    lead=mix.get_node("StandSoundEcho" if echo else "StandSoundPulse")
    drums=mix.get_node("StandSoundDrums")
    if not await super.capacity(before):return false
    var log:=FileAccess.open(root_dir.path_join("timing.json"),FileAccess.WRITE)
    if not check(log!=null,"Missing timing log"):return false
    log.store_string(JSON.stringify(traces))
    log.close()
    for part in ["first","seek","resume"]:
        var rows:=traces.filter(func(r):return r[0]==part)
        var heard:=rows.filter(func(r):return r[3]>=0)
        if not check(rows.size()>=4 and (heard.is_empty()==no_voices),"Unexpected voice during "+part):return false
        var mid:Array=rows[rows.size()/2]
        print("CLOCK ",part," ",rows.size()," audible=",heard.size()," middle=",mid)
    print("GODOT REVIEW CLOCK PASS ",lead.name," ",before.Fixtures[0].Id)
    return true
