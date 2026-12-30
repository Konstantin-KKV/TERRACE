extends "phase9_day.gd"

# A real November weekday, before the first class. Nothing in this probe writes a save
# except the normal campaign buttons. Enter through the personal diary.
func allocation(free:int,booked:int)->bool:
    var hours:=platform_control("career-day-hours")
    var strip:=platform_control("career-day-allocation")
    if not check(hours and strip and hours.get_meta("free")==free and hours.get_meta("booked")==booked
        and hours.get_meta("after_schedule")==7 and hours.get_meta("shortfall")==0,"Incorrect personal budget"):return false
    var total:=0
    for part in strip.get_children():
        total+=int(part.get_meta("hours"))
    return check(total==10 and hours is Label and hours.text.contains(str(free)),"Incorrect strip length")

func contribution(before:Dictionary)->bool:
    if not await click("read-day",true) or not condition_fits() or not allocation(7,0):return false
    var viewport:=platform_control("campaign-scroll").get_global_rect()
    var boxes:Array[Rect2]=[]
    for key in ["act-Rest","act-Family","act-Study","act-Volunteer"]:
        var choice:=find_button(key,true)
        if not check(choice and not choice.disabled and choice.focus_mode==Control.FOCUS_ALL
            and choice.accessibility_description.length()>0,"Missing choice or effect "+key):return false
        var rect:Rect2=choice.get_parent().get_parent().get_global_rect()
        if not check(viewport.encloses(rect),"Choice below fold "+key):return false
        for other in boxes:
            if not check(not other.intersects(rect),"Choices overlap"):return false
        boxes.append(rect)
    for node in platform_control("career-day-spread").find_children("*","Control",true,false):
        if not node.is_visible_in_tree() or not (node is Label or node is Button):continue
        if not check(not node.text.contains("ед. ед.") and not node.text.contains("CU units"),"Repeated price"):return false
    if not await capture("01-start.png") or not check(before==await read_pointer_save(),"Looking spent money"):return false
    if not await click("act-Study",true) or not allocation(4,3):return false
    var studied:=await read_pointer_save()
    var person:Dictionary=studied.PersonalCareer
    if not check(person.EducationSessions==1 and person.Activities.size()==1 and person.Activities[0].Hours==3 and
        studied.Transactions.size()==before.Transactions.size()+1 and
        studied.Transactions.filter(func(t):return t.Id==person.Activities[0].TransactionId and t.Amount==-12).size()==1,
        "Class and debit do not agree"):return false
    if not await capture("02-class.png") or not await click("act-Family",true) or not allocation(1,6):return false
    var spent:=await read_pointer_save()
    var activities:Array=spent.PersonalCareer.Activities
    if not check(activities.size()==2 and spent.PersonalCareer.FamilySupport==15 and
        spent.Transactions.size()==before.Transactions.size()+2 and
        spent.Transactions.filter(func(t):return t.Id==activities[1].TransactionId and t.Amount==-5).size()==1,
        "Visit and debit do not agree"):return false
    if not await reload_career() or not await click("read-day",true) or not allocation(1,6):return false
    for key in ["act-Rest","act-Family","act-Study","act-Volunteer"]:
        var choice:=find_button(key,true)
        if not check(choice and choice.disabled and not choice.accessibility_description.is_empty(),"Missing restriction "+key):return false
    if not await capture("03-reloaded.png") or not check(spent==await read_pointer_save(),"Reload changed state"):return false
    print("P91 DAY PASS 7 -> 4 -> 1, two personal debits -12 and -5, family +15, reload")
    return true
