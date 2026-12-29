extends "phase8_supporter_start.gd"

func inspect_opening(data:Dictionary)->bool:
    for frame in 5:await process_frame
    var strip:=node("campaign-fixture-strip") as Control
    if not check(strip!=null,"Missing fixture strip"):return false
    var overview:=find_button("clock-personal-summary",true)
    print("CLOCK width=",strip.size.x," window=",root.size)
    for label in strip.find_children("*","Label",true,false):
        if label.is_visible_in_tree():
            var width:float=label.get_theme_font("font").get_string_size(label.text.to_upper() if label.uppercase else label.text,HORIZONTAL_ALIGNMENT_LEFT,-1,label.get_theme_font_size("font_size")).x
            print("CLOCK label=",label.text," required=",width," allocated=",label.size.x)
    if not check(overview!=null,"No accessible personal fixture summary"):return false
    var summary:=node("clock-personal-detail") as Label
    if not check(summary!=null and not summary.visible and overview.accessibility_description.contains("White Borough") and
        overview.text.contains("White Borough") and overview.text.contains("10"),"No opponent, date or full description"):return false
    for line in overview.text.split("\n"):
        var wanted:=overview.get_theme_font("font").get_string_size(line,HORIZONTAL_ALIGNMENT_LEFT,-1,overview.get_theme_font_size("font_size")).x
        if not check(wanted<=overview.size.x-overview.get_theme_stylebox("normal").get_minimum_size().x+1,"Summary cut off "+line):return false
    if not await click("clock-personal-summary",true):return false
    for frame in 5:await process_frame
    if not check(summary.is_visible_in_tree() and summary.text.contains("White Borough") and summary.text.contains("Red Stars")
        and summary.text.contains(choose("Moscow","Москва")) and summary.text.contains("10")
        and summary.get_global_rect().end.x<=root.get_visible_rect().end.x+1,"Incomplete or clipped details"):return false
    if not await capture("03-expanded.png"):return false
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_ESCAPE
        event.pressed=down
        root.push_input(event)
        await process_frame
    if not check(not summary.visible and overview.has_focus() and node("story-start-route")!=null,"Escape lost origin"):return false
    if not check(await read_pointer_save()==data,"Inspection mutated campaign"):return false
    if not await click("campaign-career-mode",true):return false
    if not check(find_button("clock-personal-summary",true)==null and find_button("clock-open-week",true)!=null and
        find_button("clock-open-match",true)!=null,"Group links lost"):return false
    if not await click("campaign-career-mode",true):return false
    if not check(find_button("clock-personal-summary",true)!=null and not (node("clock-personal-detail") as Label).visible,"Personal summary not restored"):return false
    print("PHASE 9 CLOCK PASS ",root.size)
    return true
