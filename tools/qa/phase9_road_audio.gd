extends "phase73_balance_route.gd"

# Fresh, restored forks of one match. Wait out any crossfade, then inspect
# only the normal ambience players. Dummy driver checks signals, not hearing.
var sampled:={}
func settled(expected:String,export_name:String="")->bool:
    var host:=root.get_node_or_null("presentation-audio")
    if not check(host!=null,"Missing mixer"):return false
    var started:=Time.get_ticks_msec()
    var seen:=[]
    while Time.get_ticks_msec()-started<9200:
        await process_frame
        var live:=[]
        seen=[]
        for player in host.find_children("PresentationAmbience*","AudioStreamPlayer",true,false):
            if not player.playing or player.stream==null:continue
            live.append(player)
            seen.append(player.stream.get_meta("context","?"))
        if Time.get_ticks_msec()-started<570:continue
        if expected=="Silence" and live.is_empty():return true
        if seen!=[expected] or live[0].volume_db < -48:continue
        var player:=live[0] as AudioStreamPlayer
        var bus:="Travel" if expected in ["Road","Travel"] else ("Stadium" if expected=="Stadium" else "Environment")
        var stream:=player.stream as AudioStreamWAV
        if not check(player.bus==bus and stream!=null and stream.loop_mode==AudioStreamWAV.LOOP_FORWARD and
            stream.loop_begin==0 and stream.loop_end>stream.mix_rate and stream.format==AudioStreamWAV.FORMAT_16_BITS,
            "Wrong loop, format or bus for "+expected):return false
        var raw:=stream.data
        var sumsq:=0.0
        var peak:=0
        for i in range(0,raw.size(),2):
            var x:=raw.decode_s16(i)
            peak=maxi(peak,absi(x))
            sumsq+=float(x*x)
        var rms:=linear_to_db(sqrt(sumsq*2/raw.size())/32768)
        var source:=str(stream.get_meta("source"))
        print("BED ",expected," ",bus," ",source," ",stream.mix_rate,"Hz peak=",peak," RMS=",rms)
        if not check(peak>100 and peak<32767 and rms > -32 and rms < -9,"Silent or clipped loop"):return false
        if expected=="Road" and not check(source=="procedural","Coach used train recording"):return false
        if sampled.has(expected):
            if not check(sampled[expected]==raw,"Loop changed after scene return"):return false
        else:sampled[expected]=raw
        if not export_name.is_empty() and source=="procedural":
            var folder:=OS.get_environment("TERRACE_CAPTURE_DIR")
            var path:=folder.path_join(export_name+".wav")
            if not check(folder.is_absolute_path() and not FileAccess.file_exists(path) and
                stream.save_to_wav(path)==OK,"Private loop capture failed"):return false
        return true
    return check(false,"Expected "+expected+", heard players "+str(seen))

func capacity(before:Dictionary)->bool:
    var prior:=OS.get_cmdline_user_args().has("--prior")
    var selected:Variant=before.SelectedOrganizationId
    var booked:Array=before.MatchdayPlans.filter(func(p):return p.OrganizationId==selected and p.get("Cancellation")==null and p.Outcome==null)
    var option:="" if booked.is_empty() else str(booked[0].OptionId)
    if not check(booked.size()<=1 and option in ["","away-rail","away-charter"],"Unexpected booking"):return false
    print("OFFER ",option," commitments=",before.MatchdayPlans.size())
    var expected:="Stadium"
    if option=="away-rail":expected="Travel"
    if option=="away-charter" and not prior:expected="Road"
    if not await settled("Headquarters"):return false
    for lap in 2:
        if not await click("nav-matchday",true):return false
        if not await click("match-programme",true):return false
        if not await settled(expected,expected if lap==0 else ""):return false
        if lap==0 and not await capture_folio("01-programme.png",node("programme-issue")):return false
        if not await click("match-programme",true) or not await settled("Stadium"):return false
        if not await click("nav-world",true):return false
        if lap==0 and option=="":
            var linked:=false
            for city in node("world-atlas-map").find_children("world-atlas-city-*","Button",true,false):
                if not city.is_visible_in_tree() or city.disabled:continue
                if not await click(str(city.name),true):return false
                for i in 4:await process_frame
                if node("world-atlas-own-trip").is_visible_in_tree():
                    linked=true
                    print("ATLAS LINK ",city.name)
                    break
            if not check(linked,"Need a second match link in a city"):return false
            if not await settled("Travel" if prior else "Archive"):return false
            if not await capture_folio("02-atlas.png",node("world-atlas-own-trip")):return false
        elif not prior and not await settled("Archive"):return false
        if not await click("nav-overview",true) or not await settled("Headquarters"):return false
        if not await click("campaign-save-command",true):return false
        var state:=read_slot()
        if not check(state.MatchdayPlans==before.MatchdayPlans and state.Transactions==before.Transactions and
            state.CurrentDate==before.CurrentDate,"Navigation changed the trip or ledger"):return false
        if lap==0 and not await reload_career():return false
    print("GODOT PROGRAMME BED PASS prior=",prior," ",option," => ",expected)
    return true
