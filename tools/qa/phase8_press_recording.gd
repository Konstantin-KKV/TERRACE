extends "phase8_press_route.gd"

# Keep the real byline, correction, advance and load commands. Only slow the inspection points for playback.
func capture(filename: String) -> bool:
    var recorded := await super.capture(filename)
    if recorded:
        for tick in 60: await process_frame
    return recorded

func click(label: String, by_name := false, prefix := false) -> bool:
    if label.begins_with("read-"):
        for tick in 360:
            if current_scene.find_child("campaign-loading",true,false) == null: break
            await process_frame
    for tick in 16: await process_frame
    return await super.click(label,by_name,prefix)
