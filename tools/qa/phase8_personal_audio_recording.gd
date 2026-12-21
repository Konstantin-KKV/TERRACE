extends "phase8_personal_audio_route.gd"

# Native Movie Maker route. Read the actual ticket, journal and saved lineup.
# Hold the two live passages long enough to hear the exchange in the stand.
func click(label: String, by_name := false, prefix := false) -> bool:
    for i in 7: await process_frame
    return await super.click(label,by_name,prefix)

func capture(filename: String) -> bool:
    if not await super.capture(filename): return false
    for i in 61: await process_frame
    return true

func check_live_song(host: Node, window: Window, expected: String) -> bool:
    if not await super.check_live_song(host,window,expected): return false
    for i in 84: await process_frame
    return check(window.visible and window.get_meta("playing",false), "Historical sound ended too soon")
