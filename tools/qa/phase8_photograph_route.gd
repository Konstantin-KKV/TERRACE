extends "phase8_witness_route.gd"

var detail:=OS.get_cmdline_user_args().has("--detail")
var publish_photo:=not OS.get_cmdline_user_args().has("--text-only")
var saved_negative:Dictionary
var photo_source:String

func verify_lens(id:String,close:bool)->bool:
    var scene:=board_node(id)
    return check(scene!=null and scene.is_visible_in_tree() and
        str(scene.get_meta("moment",""))==photo_source and
        str(scene.get_meta("photo_lens",""))==("Detail" if close else "Panorama") and
        is_equal_approx(float(scene.get_meta("coverage",-1)),0.5) and
        str((board_node(id+"-credit") as Label).text).contains("Aida Karimova"),"Wrong photograph, credit or coverage")

func ink_before()->bool:
    if not await click("read-reporting",true):return false
    var initial:=await read_pointer_save()
    photo_source=str(initial.Choreographies[0].Outcome.HistoryId).replace("-","")
    if not verify_lens("press-photo",false) or not await capture("02-wide.png"):return false
    if not await click("photo-switch-lens",true) or not verify_lens("press-photo",true):return false
    if not await capture("02-detail.png"):return false
    if not detail and not await click("photo-switch-lens",true):return false
    if not await click("photo-develop",true):return false
    var stored:=await read_pointer_save()
    if not check(stored.FormatVersion==110 and stored.PersonalCareer.Press.Film.size()==1 and
        stored.PersonalCareer.Press.Reports.is_empty() and stored.Choreographies==initial.Choreographies and
        stored.Transactions==initial.Transactions and board_node("photo-develop")==null,"Private print failed"):return false
    saved_negative=stored.PersonalCareer.Press.Film[0]
    if not check(saved_negative.Print.Lens==(1 if detail else 0) and saved_negative.Print.Moment.Source.Value==stored.Choreographies[0].Outcome.HistoryId,
        "Lens or performance reference changed"):return false
    if not await reload_desk() or not verify_lens("press-photo",detail):return false
    if not await capture("02-private.png") or not await click("press-evidence",true):return false
    var back:="passport-frame-"+str(saved_negative.Fixture.Value).replace("-","")
    if not await capture("02-passport.png") or not await click(back,true):return false
    return verify_lens("press-photo",detail)

func continue_after_issue(report:Dictionary)->bool:
    if not await click("press-share-photo" if publish_photo else "press-share",true):return false
    if not await click(choose("+1 day","+1 день")):return false
    var before_reload:=await read_pointer_save()
    if not check(before_reload.PersonalCareer.Press.Reports[0].Post!=null,"Missing share before save"):return false
    if not await reload_desk():return false
    var after:=await read_pointer_save()
    if not check(after.PersonalCareer.Press==before_reload.PersonalCareer.Press,"Share changed on reload"):return false
    var post:Dictionary=after.PersonalCareer.Press.Reports[0].Post
    var ask:=detail or not publish_photo
    if not check(after.PersonalCareer.Press.Film==[saved_negative] and (post.get("Photo")!=null)==publish_photo and
        (not publish_photo or post.Photo==saved_negative.Print) and post.Reply.Byline=="Mikhail Orlov" and
        (post.Reply.get("Question")!=null)==ask and (board_node("press-question")!=null)==ask and
        after.PersonalCareer.Press.Reports[0].Copy==report.Copy,"Missing print consent or wrong reader response"):return false
    if not await capture("04-reply.png"):return false
    if not await click(choose("Organization mode","Режим группы")) or not await click("nav-records",true):return false
    if not await click("read-newspaper",true):return false
    var id:=str(report.Result.Value).replace("-","")
    if not check((board_node("paper-photo-"+id)!=null)==publish_photo,"Paper leaked an unshared photograph"):return false
    if not await click("news-directory",true) or not await click("profile-Author",true):return false
    var key:="profile-print-"+id
    if not check((board_node(key)!=null)==publish_photo,"Wrong profile publicity"):return false
    if publish_photo and not verify_lens(key,detail):return false
    if not await capture("05-public.png"):return false
    if not await click(key+"-source" if publish_photo else "profile-source-"+id,true):return false
    if not check(str(board_node("archive-open-document").get_meta("history_id","")).replace("-","")==
        (photo_source if publish_photo else id),"Wrong original moment"):return false
    if not await capture("06-proof.png"):return false
    print("GODOT PHOTOGRAPH PASS ",root.size," ",choose("EN","RU")," close=",detail," shared=",publish_photo," question=",ask," reload=2 source=1")
    root.close_requested.emit()
    return false
