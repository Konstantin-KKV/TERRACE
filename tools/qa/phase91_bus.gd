extends RefCounted

var recording:=AudioEffectRecord.new()
var tree:SceneTree
var wav:String
const MASTER:=0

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

func start(scene:SceneTree,folder:String)->bool:
    tree=scene
    wav=folder.path_join("native.wav")
    var timing:=folder.path_join("mix-clock.csv")
    if folder.is_empty() or FileAccess.file_exists(wav) or FileAccess.file_exists(timing):return false
    if AudioServer.get_bus_index("Master")!=MASTER or AudioServer.is_bus_mute(MASTER):return false
    clock_log=FileAccess.open(timing,FileAccess.WRITE)
    if clock_log==null:return false
    clock_log.store_line("us,samples")
    recording.format=AudioStreamWAV.FORMAT_16_BITS
    meter.buffer_length=12.0
    AudioServer.add_bus_effect(MASTER,recording)
    AudioServer.add_bus_effect(MASTER,meter)
    clock_origin=Time.get_ticks_usec()
    recording.set_recording_active(true)
    clock_sample()
    tree.process_frame.connect(clock_sample)
    return true

func stop(origin:int,last:int)->bool:
    var end:=Time.get_ticks_usec()
    recording.set_recording_active(false)
    tree.process_frame.disconnect(clock_sample)
    clock_sample()
    clock_log.close()
    # Read before disconnecting. Removing a bus effect rebuilds its instances.
    var sample:=recording.get_recording()
    var dropped:=meter.get_discarded_frames()
    for i in range(AudioServer.get_bus_effect_count(MASTER)-1,-1,-1):
        var effect:=AudioServer.get_bus_effect(MASTER,i)
        if effect==meter or effect==recording:
            AudioServer.remove_bus_effect(MASTER,i)
    if dropped!=0 or sample==null or not sample.stereo or sample.get_length()<=1.0:return false
    if sample.save_to_wav(wav)!=OK:return false
    print("MATCH AUDIO ",JSON.stringify({"rate":sample.mix_rate,"duration":sample.get_length(),"wall_us":end-clock_origin,
        "lead_us":origin-clock_origin if origin>0 else 0,"last_frame_us":last}))
    return true
