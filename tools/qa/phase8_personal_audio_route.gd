extends "phase8_personal_stand_route.gd"

# Run the paid v16 home route with NorthBankPulse, TwoEndsEcho (pair practice)
# or the original no-song slot (--silent). The inherited route loads again
# after settlement, so the group planner now defaults to a different match.
func personal_review(separate: bool, volunteer: bool) -> bool:
    if not await super.personal_review(separate, volunteer): return false
    var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path))
    var ticket: Dictionary = saved.PersonalCareer.Trips[0]
    var game: String = ticket.FixtureId.Value
    var group: String = ticket.Interval.Group.Value
    var silent := OS.get_cmdline_user_args().has("--silent")
    var songs: Array = saved.get("ChantPlans", []).filter(func(c): return c.OrganizationId == group)
    if not check(songs.size() == (0 if silent else 1), "Unexpected group chant count"): return false
    var expected := ""
    if not silent:
        var song: Dictionary = songs[0]
        if not check(song.FixtureId == game and song.Outcome != null and song.Outcome.CrowdIntensity > 0
            and not song.Outcome.Voices.is_empty() and song.MotifId in ["north-bank-pulse", "two-ends-echo"],
            "The reviewed match has no recorded performance"): return false
        expected = "Pulse" if song.MotifId == "north-bank-pulse" else "Echo"
    var played: Array = saved.Fixtures.filter(func(f): return f.Id == game and f.Result != null)
    if not check(played.size() == 1 and saved.Fixtures.any(func(f): return f.Result == null and f.Date > saved.CurrentDate and played[0].HomeClubId in [f.HomeClubId, f.AwayClubId]),
        "Missing distinct upcoming fixture without a song"): return false
    var entry := current_record()
    await step(KEY_SPACE)
    for i in 4: await process_frame
    var window := current_scene.find_child("stand-review", true, false) as Window
    if not check(window != null and window.visible and window.get_meta("personal_ticket", "") ==
        str(ticket.Id.Value).replace("-", ""), "Wrong journal ticket"): return false
    if window.get_meta("playing", false): await review_key(window, KEY_SPACE)
    if not await review_action(window, "review-next"): return false
    if not check(window.get_meta("moment") == "Entrance", "Wrong episode for chant"): return false
    var host := root.get_node("presentation-audio")
    if not await stand_stopped(host): return false
    for pause in [true, false]:
        if not await review_action(window, "review-play"): return false
        if not await check_live_song(host, window, expected): return false
        await review_key(window, KEY_SPACE if pause else KEY_ESCAPE)
        if pause and not check(not window.get_meta("playing"), "Replay did not pause"): return false
        if not await stand_stopped(host): return false
    if not check((not is_instance_valid(window) or not window.visible) and current_record() == entry,
        "Escape failed to return to the same entry"): return false
    print("GODOT PERSONAL AUDIO PASS ", choose("EN", "RU"), " song=", expected if not silent else "none",
        " pause=1 resume=1 escape=1")
    return true

func check_live_song(host: Node, window: Window, expected: String) -> bool:
    var bus := AudioServer.get_bus_index("Chants")
    if not check(bus > 0 and not AudioServer.is_bus_mute(bus), "Missing or muted Chants bus"): return false
    var home := host.get_node("StandSoundHome") as AudioStreamPlayer
    var start := Time.get_ticks_msec()
    var peak := -200.0
    while Time.get_ticks_msec() - start < 3800 and window.get_meta("playing"):
        await process_frame
        var active := false
        for stem in ["Pulse", "Echo"]:
            var player := host.get_node("StandSound" + stem) as AudioStreamPlayer
            if not player.playing: continue
            if not check(stem == expected and player.bus == "Chants" and player.stream is AudioStreamWAV,
                "Unexpected chant layer " + stem + " for " + expected): return false
            active = player.volume_db > -60 and player.get_playback_position() > 0
        peak = maxf(peak, maxf(AudioServer.get_bus_peak_volume_left_db(bus, 0),
            AudioServer.get_bus_peak_volume_right_db(bus, 0)))
        if home.playing and home.volume_db > -60 and Time.get_ticks_msec() - start >= 640:
            if expected.is_empty(): return check(peak < -75, "Chant leaked into a quiet match")
            if active and peak > -75:
                print("PERSONAL AUDIO ", expected, " Chants peak dB=", peak)
                return true
    return check(false, "Missing crowd or live " + expected + " chant, peak dB=" + str(peak))

func stand_stopped(host: Node) -> bool:
    var deadline := Time.get_ticks_msec() + 4500
    var layers := host.find_children("StandSound*", "AudioStreamPlayer", true, false)
    while Time.get_ticks_msec() < deadline:
        await process_frame
        if not layers.is_empty() and not layers.any(func(p): return p.playing): return true
    return check(false, "Stadium audio persisted after pause or Escape")
