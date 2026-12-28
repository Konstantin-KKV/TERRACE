extends "phase8_workshop_projects_route.gd"

func exercise()->void:
    var source:=OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var path:=ProjectSettings.globalize_path("user://campaign-save.json")
    if not need(source.is_absolute_path() and FileAccess.file_exists(source) and not FileAccess.file_exists(path),
        "Expected an unused project slot"):return
    if not await activate(button("New campaign","Новая кампания")):return
    if named("nav-culture")==null:await scene_changed
    var checksum:=FileAccess.get_sha256(source)
    DirAccess.make_dir_recursive_absolute(path.get_base_dir())
    if not need(not FileAccess.file_exists(path) and DirAccess.copy_absolute(source,path)==OK,"Save staging failed"):return
    if not await restore() or not await open_file() or not await tap_good("project-sections",true):return
    if not need(named("project-section-deadline")!=null and (named("project-section-pay") as Button).disabled and
        (named("project-section-reason") as Label).text==local("The hall has closed its print run.","Зал уже закрыл приём эскизов."),
        "Late basketball order or wrong refusal"):return
    if not await spread("01-ferry") or not await pick("project-section-event",1,true):return
    if not await spread("02-ribbons") or not await tap_good("project-section-pay",true):return
    if not await spread("03-paid") or not await tap_good("project-back"):return
    var paid:=await snapshot()
    if not need(paid.SectionPrints.size()==1 and paid.SectionPrints[0].Ticket==5 and
        paid.Transactions.back().Amount==-(paid.SectionPrints[0].Cells+5),"Unbalanced printing"):return
    if not await restore():return
    for i in 2:
        if not await use("campaign-advance-week"):return
    var done:=await snapshot()
    if not need(done.SectionPrints[0].Result==0 and FileAccess.get_sha256(source)==checksum,"Unconfirmed display"):return
    print("GODOT QUAY PRINT PASS ",local("EN","RU")," ",root.size)
