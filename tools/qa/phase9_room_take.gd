extends "phase73_audio_route.gd"

# Record the normal navigation and the paid home fixture. Do not mix the
# engineering phase overrides or staged material into listening samples.
var heard:=[]
var first_match:=false

func run()->void:
    var args:=OS.get_cmdline_user_args()
    var folder:=OS.get_environment("TERRACE_CAPTURE_DIR")
    if not check(args.has("--procedural-audio") and not args.has("--music-probe") and not args.has("--layer-probe")
        and folder.is_absolute_path() and not FileAccess.file_exists(folder.path_join("native.wav")),
        "Expected an isolated native take"):return
    root.always_on_top=true
    await super.run()

func begin_capture()->void:
    if recorder==null:super.begin_capture()

func wait_for(context:String,layers:Dictionary={})->bool:
    if not await super.wait_for(context,layers):return false
    if context=="Headquarters":begin_capture()
    if recorder==null:return true
    if not context in heard:
        heard.append(context)
        await create_timer(2.3).timeout
    elif context=="Stadium" and not first_match:
        first_match=true
        await create_timer(2.3).timeout
    return true

func finish_capture()->bool:
    if not check(heard==["Headquarters","Council","Archive","Publications","Stadium","Workshop"] and first_match,
        "Expected six rooms and a return to the stand"):return false
    if not await super.finish_capture():return false
    print("GODOT ROOM TAKE PASS ",heard)
    return true
