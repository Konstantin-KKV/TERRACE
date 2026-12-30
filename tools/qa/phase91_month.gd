extends "phase9_month.gd"

# Use the game's own master mix in the private QA profile. Do not inspect
# the desktop, change player settings, or open a microphone or system input.
var meter:=AudioEffectCapture.new()
var clock_log:FileAccess
var clock_origin:=0

func clock_sample()->void:
    var cursor:=meter.get_pushed_frames()
    clock_log.store_line("%d,%d"%[Time.get_ticks_usec()-clock_origin,cursor])
    if meter.get_frames_available()>meter.get_buffer_length_frames()/2.0:
        meter.clear_buffer()

# Keep the original away-day proof intact, then cross the calendar boundary
# with the regular time controls. The next month's autosave is not a fixture.
func rest_of_month()->bool:
    if not await super.rest_of_month():return false
    if "--through-away" in OS.get_cmdline_user_args():return true
    await mark("monthend")
    if not await use("campaign-advance-week",3.0):return false
    var closing:=await saved()
    if not need(closing.get("CurrentDate","")=="2026-07-31","Week stopped on "+str(closing.get("CurrentDate"))):return false
    await mark("august")
    if not await use("campaign-advance-day",3.0):return false
    var opening:=await saved()
    if not need(opening.get("CurrentDate","")=="2026-08-01","Did not reach August"):return false
    if not need(opening.PersonalCareer.CharacterId==closing.PersonalCareer.CharacterId and
        opening.PersonalCareer.AwayDays[0]==closing.PersonalCareer.AwayDays[0] and
        opening.Choreographies[0].Outcome==closing.Choreographies[0].Outcome,
        "July history changed across August"):return false
    if not await use("campaign-load-command",2.5):return false
    var status:=view("campaign-status") as Label
    if not need(status!=null and status.text=="Кампания загружена.","August reload did not finish"):return false
    if not need(opening==await saved(),"August save drift"):return false
    await wait_for_reader(3.0)
    print("CALENDAR PASS ",closing.CurrentDate," ",opening.CurrentDate," ",total_inputs)
    return true

func exercise()->void:
    var wav:=folder.path_join("native.wav")
    if not need(not FileAccess.file_exists(wav),"Refusing to overwrite an existing master"):return
    var master:=AudioServer.get_bus_index("Master")
    if not need(master==0 and not AudioServer.is_bus_mute(master),"Master bus unavailable"):return
    var recording:=AudioEffectRecord.new()
    recording.format=AudioStreamWAV.FORMAT_16_BITS
    AudioServer.add_bus_effect(master,recording)
    clock_log=FileAccess.open(folder.path_join("mix-clock.csv"),FileAccess.WRITE)
    if not need(clock_log!=null,"Cannot write the mix clock"):return
    clock_log.store_line("us,samples")
    meter.buffer_length=12.0
    AudioServer.add_bus_effect(master,meter)
    clock_origin=Time.get_ticks_usec()
    var start:=clock_origin
    recording.set_recording_active(true)
    clock_sample()
    process_frame.connect(clock_sample)
    await super.exercise()
    var end:=Time.get_ticks_usec()
    recording.set_recording_active(false)
    process_frame.disconnect(clock_sample)
    clock_sample()
    clock_log.close()
    # Changing the bus rebuilds its effect instances. Read the recording first.
    var sample:=recording.get_recording()
    var dropped:=meter.get_discarded_frames()
    for i in AudioServer.get_bus_effect_count(master):
        if AudioServer.get_bus_effect(master,i)==meter:
            AudioServer.remove_bus_effect(master,i)
            break
    if not need(dropped==0,"Capture clock overrun"):return
    for i in AudioServer.get_bus_effect_count(master):
        if AudioServer.get_bus_effect(master,i)==recording:
            AudioServer.remove_bus_effect(master,i)
            break
    if not need(sample!=null and sample.stereo and sample.get_length()>1.0,"Missing game mix"):return
    if not need(sample.save_to_wav(wav)==OK,"Cannot preserve gameplay audio"):return
    print("MATCH AUDIO ",JSON.stringify({"rate":sample.mix_rate,"duration":sample.get_length(),"wall_us":end-start,
        "lead_us":origin-start if not dry else 0,"last_frame_us":last}))
