extends "phase73_matchday_route.gd"

func before_fixture()->bool:
    if not await super.before_fixture():return false
    if not OS.get_cmdline_user_args().has("--check-preview"):return true
    if not await activate(named("stand-open-review") as Button):return false
    for i in 4:await process_frame
    var replay:=current_scene.find_child("stand-review",true,false) as Window
    if not need(replay and replay.visible,"Missing preview"):return false
    if not await press_review(replay,"review-next") or not await press_review(replay,"review-next"):return false
    var seconds:=named("review-position") as Label
    var score:=named("review-score") as Label
    if not need(seconds and seconds.text==local("PREVIEW","ПРОБА")+"  00:08 / 00:12" and
        score and local("FT","ИТОГ") not in score.text and replay.get_meta("moment")=="Display",
        "Preview included final result or wrong position"):return false
    if not await shot("03c-preview"):return false
    if not await press_review(replay,"review-play"):return false
    for i in 5:await process_frame
    if not need(replay.get_meta("moment")=="Display" and replay.get_meta("playing"),"Restarted the rehearsal"):return false
    if not await press_review(replay,"review-close"):return false
    for i in 3:await process_frame
    print("RESUMED Preview")
    return true

# A seek to the final scene is not the same operation as finishing playback.
func after_fixture(state:Dictionary,loaded:bool)->bool:
    if loaded:return await super.after_fixture(state,true)
    var baseline:=OS.get_cmdline_user_args().has("--prior")
    if not await activate(named("stand-open-review") as Button):return false
    for i in 4:await process_frame
    var replay:=current_scene.find_child("stand-review",true,false) as Window
    if not need(replay and replay.visible,"Missing replay"):return false
    var play:=named("review-play") as Button
    var selector:=named("review-moment") as OptionButton
    if not need(selector.item_count==9,"Unexpected number of scenes"):return false
    if replay.get_meta("playing") and not await press_review(replay,"review-play"):return false
    for i in 8:
        if not await press_review(replay,"review-next"):return false
    if not need(replay.get_meta("moment")=="Response" and not replay.get_meta("playing"),"Final seek failed"):return false
    var seconds:=named("review-position") as Label
    var title:=named("review-score") as Label
    if not baseline:
        if not need(seconds and seconds.text.ends_with("00:27 / 00:30") and title and
            local("FT","ИТОГ") in title.text and "4–0" in title.text,"Score and time after seek"):return false
        var bounds:=Rect2(Vector2.ZERO,replay.size)
        for id in ["review-light","review-score","review-position","review-play","review-moment","review-close"]:
            if not need(bounds.encloses(named(id).get_global_rect()),"Off-screen "+id):return false
        if not need(seconds.get_line_count()==1 and not seconds.get_global_rect().intersects(title.get_global_rect()),
            "Clock overlaps team names"):return false
    if not await shot("05-last-seek"):return false
    if not await press_review(replay,"review-play"):return false
    for i in 5:await process_frame
    print("RESUMED ",replay.get_meta("moment")," ",play.text)
    if baseline:
        if not need(replay.get_meta("moment")=="Arrival","Old client already resumed correctly"):return false
        if not await shot("05b-restart"):return false
    else:
        if not need(replay.get_meta("moment")=="Response" and replay.get_meta("playing"),"Lost last scene on resume"):return false
        if not await press_review(replay,"review-play"):return false
        var frozen:=seconds.text
        await create_timer(1.09).timeout
        if not need(not replay.get_meta("playing") and seconds.text==frozen and
            play.text==local("Play","Смотреть"),"Pause restarted last scene"):return false
        if not await press_review(replay,"review-play"):return false
        var start:=Time.get_ticks_msec()
        while replay.get_meta("playing") and Time.get_ticks_msec()-start<6000:await process_frame
        if not need(play.text==local("Replay","Сначала") and seconds.text.ends_with("00:30 / 00:30"),"Incomplete end"):return false
        if not await shot("05b-end"):return false
        if not await press_review(replay,"review-play"):return false
        if not need(replay.get_meta("moment")=="Arrival" and seconds.text.ends_with("00:00 / 00:30"),"Cannot replay"):return false
        if not await press_review(replay,"review-next"):return false
        if not need(seconds.text.ends_with("00:04 / 00:30") and not replay.get_meta("playing"),"Step from start"):return false
    if not await press_review(replay,"review-close"):return false
    for i in 4:await process_frame
    return need(await snapshot()==state,"Playback modified campaign")
