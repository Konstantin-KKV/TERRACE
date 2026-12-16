extends "phase8_section_friend_route.gd"

# Keep the real pointer path. Hold the eligibility, choice and settlement
# screens at a fixed frame rate so both sides of the spread are readable.
func click(label: String, by_name := false, prefix := false) -> bool:
    var pause := 8
    if label.begins_with("society-buy"): pause=52
    if label.begins_with("society-date-"): pause=23
    if label.begins_with("campaign-advance-"): pause=16
    if label=="campaign-save-command": pause=30
    for i in pause:await process_frame
    return await super.click(label,by_name,prefix)

func capture(filename: String) -> bool:
    if not await super.capture(filename):return false
    for i in 82:await process_frame
    return true
