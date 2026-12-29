extends "phase8_platform_route.gd"

func paused(person:String)->bool:
    var meet:=find_button("person-MeetSupporter-"+person,true)
    var mentor:=find_button("person-Mentor-"+person,true)
    return check(meet and meet.disabled and mentor and mentor.disabled and not find_button("practice-teach",true),
        "A teaching route bypasses the learner's refusal")

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var person:String=before.PersonalCareer.LettersHome[0].Request.Reader.Value
    if not await click("read-membership",true):return false
    var status:=platform_control("contact-stance-mentor") as Label
    if not await capture_folio("01-waiting.png",status):return false
    if not check(status and "Aida Karimova" in status.text and find_button("mentor-letter",true),"No direct reply route"):return false
    if not paused(person) or not check(before==await read_pointer_save(),"Looking at the break changed history"):return false
    if flags.has("--leave"):
        if not await click("campaign-advance-week",true) or not await click("read-membership",true):return false
        if not paused(person) or not check(not find_button("mentor-letter",true) and not find_button("contact-talk-mentor",true),
            "Open after the reply window"):return false
        var left:=await read_pointer_save()
        if not check(left.PersonalCareer.LettersHome==before.PersonalCareer.LettersHome and
            left.PersonalCareer.Commitments==before.PersonalCareer.Commitments,"Forced a reply or voluntary return"):return false
        if not await reload_career() or not check(left==await read_pointer_save(),"Changed after waiting"):return false
        print("GODOT VETERAN SPACE PASS ",left.CurrentDate)
        return true
    if not await click("mentor-letter",true):return false
    var input:=platform_control("account-copy") as LineEdit
    if not check(input and input.has_focus(),"Reply lost keyboard focus"):return false
    var text:=choose("Sorry for the wait. I kept our ticket.","Задержал рассказ. Сохранил наш билет.")
    input.text=text
    input.text_changed.emit(text)
    if not await capture_folio("02-reply.png",input) or not await click("account-send",true):return false
    if not await click("campaign-advance-day",true) or not await click("read-membership",true):return false
    if not paused(person) or not await capture_folio("03-call.png",platform_control("contact-talk-mentor")):return false
    var sent:=await read_pointer_save()
    if not await click("contact-talk-mentor",true):return false
    var back:=await read_pointer_save()
    if not check(back.PersonalCareer.ContactRepairs.size()==1 and back.Transactions==sent.Transactions and
        back.History.all(func(h):return not text in h.Description),"Unexpected cost, call or public wording"):return false
    if not await reload_career() or not await click("read-membership",true) or not paused(person):return false
    if not await capture_folio("04-rebuilding.png",platform_control("contact-stance-mentor")):return false
    if not await click("read-day",true) or not await click("trip-HomeTicket",true):return false
    for i in 2:
        if not await click("campaign-advance-week",true):return false
    if not await click("read-membership",true):return false
    var source:=platform_control("practice-result")
    if not check(source and source.get_meta("learner","")==person and source.get_meta("field","")=="TicketArchive",
        "No lesson after the shared match"):return false
    if not await capture_folio("05-lesson.png",source) or not await click("practice-teach",true):return false
    var taught:=await read_pointer_save()
    var lesson:Dictionary=taught.PersonalCareer.Commitments[-1]
    var former:Array=before.Characters.filter(func(c):return c.Id==person)[0].Skills
    var skills:Array=taught.Characters.filter(func(c):return c.Id==person)[0].Skills
    print("RESUMED LESSON ",lesson.Kind," ",lesson.Hours," skills=",former," to ",skills)
    if not check(lesson.Hours==2 and lesson.Counterpart.Value==person and 1.0 not in former and 1.0 in skills and
        skills.size()==former.size()+1,"Skill was not passed on"):return false
    if not await click("campaign-advance-day",true) or not await click("read-membership",true):return false
    if not await click("role-ReturnToActivity-",true,true):return false
    if not await capture_folio("06-shared.png",platform_control("role-shared-return")):return false
    var workday:=await read_pointer_save()
    if not await click("role-shared-return",true):return false
    var result:=await read_pointer_save()
    var joint:Dictionary=result.PersonalCareer.Commitments[-1]
    if not check(joint.Partner.Pupil.Value==person and joint.Partner.Lesson==lesson.RecordId and
        not result.PersonalCareer.IsRetired and result.Transactions==workday.Transactions and joint.Hours==3 and
        result.PersonalCareer.Health==workday.PersonalCareer.Health-joint.Partner.Cost and
        not find_button("role-shared-return",true),"Missing, repeated or charged shared shift"):return false
    if not await reload_career() or not check(result==await read_pointer_save(),"Changed after return"):return false
    print("GODOT VETERAN REPAIR PASS ",result.CurrentDate," lesson=2 shift=",joint.Hours)
    return true
