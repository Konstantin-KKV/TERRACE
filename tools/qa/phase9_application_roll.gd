extends "phase8_sponsor_register.gd"

func capacity(before:Dictionary)->bool:
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    for frame in 15:await process_frame
    var names:=platform_control("assembly-recruitment-list") as ItemList
    var scroll:=platform_control("campaign-scroll") as ScrollContainer
    var facts:=platform_control("assembly-candidate-grounds") as Label
    if not check(names and scroll and facts,"Missing open register"):return false
    if not await capture("01-entry.png"):return false
    names.grab_focus()
    for frame in 7:await process_frame
    var page:=scroll.get_global_rect()
    if not await capture("02-review.png"):return false
    var decision:=platform_control("assembly-admit-member")
    if decision==null:decision=platform_control("assembly-nominate-candidate")
    if not check(decision!=null,"Missing decision"):return false
    print("BID ",page," scroll ",scroll.scroll_vertical," names ",names.get_global_rect(),
        " facts ",facts.get_global_rect()," decision ",decision.get_global_rect())
    if not check(page.encloses(decision.get_global_rect()) and page.encloses(names.get_global_rect()),
        "Decision and roll do not fit together"):return false
    return check(before==await read_pointer_save(),"Reading the bid wrote to the campaign")
