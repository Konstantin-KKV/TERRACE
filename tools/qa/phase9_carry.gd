extends "phase8_section_prints_route.gd"

var fixture_path:String
var original_digest:String

func seed_stand_display()->bool:
    fixture_path=OS.get_environment("TERRACE_QA_CAREER_SLOT")
    var dir:=ProjectSettings.globalize_path("user://")
    var dest:=dir.path_join("campaign-save.json")
    if not need(fixture_path.is_absolute_path() and FileAccess.file_exists(fixture_path) and
        DirAccess.make_dir_recursive_absolute(dir)==OK and not FileAccess.file_exists(dest),"Missing isolated order"):return false
    original_digest=FileAccess.get_sha256(fixture_path)
    return need(DirAccess.copy_absolute(fixture_path,dest)==OK,"Could not stage order")

func exercise()->void:
    var fresh:=OS.get_cmdline_user_args().has("--fresh")
    if not await activate(button("Continue campaign","Продолжить кампанию")):return
    if current_scene.find_child("nav-culture",true,false)==null:await scene_changed
    for i in 12:await process_frame
    var before:=await snapshot()
    if not need(before.SectionPrints.size()==1 and int(before.SectionPrints[0].Result)==0,"No first display"):return
    if not await use("nav-culture") or not await open_file() or not await tap_good("project-sections",true):return
    var dates:=named("project-section-event") as OptionButton
    var target:=-1
    for i in dates.item_count:
        if "Station Hall" in dates.get_item_text(i):target=i
    if not need(target>=0,"Missing handball date") or not await pick("project-section-event",target,true):return
    var choice:=named("project-section-option") as Button
    var payment:=named("project-section-pay") as Button
    var voters:=named("project-section-voices") as OptionButton
    if not need(choice and "8" in choice.text and payment.disabled!=fresh and "18" in payment.text and
        voters and voters.item_count==2,"Missing counterproposal or wrong split"):return
    if not fresh and not need("Mikhail" in voters.text and local("Against","Против") in voters.text and
        "80" in (named("project-section-floor") as Label).text,"No stated objection"):return
    if not await spread("01-new-paper") or not await tap_good("project-section-option",true):return
    if not need(named("project-section-option").has_focus() and not (named("project-section-pay") as Button).disabled and
        local("hall ticket only 8","только билет 8") in (named("project-section-bill") as Label).text,
        "Counterproposal did not disclose the ticket"):return
    if not await spread("02-carried") or not await tap_good("project-section-option"):return
    if not need((named("project-section-pay") as Button).disabled!=fresh,"Original vote lost"):return
    if not fresh and not await tap_good("project-section-option"):return
    if not await tap_good("project-section-pay",true) or not await spread("03-paid") or not await tap_good("project-back"):return
    var paid:=await snapshot()
    var charge:=18 if fresh else 8
    if not need(paid.SectionPrints.size()==2 and paid.SectionPrints[0]==before.SectionPrints[0] and
        paid.Transactions.size()==before.Transactions.size()+1 and paid.Transactions.back().Amount==-charge and
        paid.SectionPrints[1].has("Carry")!=fresh and paid.SectionPrints[1].Cells==10,"Lost original or wrong debit"):return
    if not fresh and not need(paid.FormatVersion==315 and paid.SectionPrints[1].Carry.Ballot.size()==2 and
        paid.SectionPrints[1].Support==2,"Lost signed vote"):return
    if not await restore() or not await open_file() or not await tap_good("project-sections"):return
    dates=named("project-section-event") as OptionButton
    for i in dates.item_count:
        if local("Paid","Оплачено") in dates.get_item_text(i) and local("Handball","Гандбол") in dates.get_item_text(i):target=i
    if not await pick("project-section-event",target):return
    var bill:=named("project-section-bill") as Label
    if not need(bill and str(charge) in bill.text and named("project-section-pay")==null and
        (named("project-section-voices")!=null)!=fresh,"Lost minutes after load"):return
    if not await spread("04-reopened") or not await tap_good("project-back"):return
    if not need(paid==await snapshot() and original_digest==FileAccess.get_sha256(fixture_path),"Changed on reopening"):return
    if not await use("nav-records") or not await use("cashbook-archive-index"):return
    var field:=named("archive-search") as LineEdit
    field.text=local("Paid ","Оплачено ")+str(charge)
    field.text_changed.emit(field.text)
    for i in 6:await process_frame
    var tx_key:=str(paid.Transactions[-1].Id).replace("-","")
    if not await use("archive-payment-"+tx_key):return
    var receipt:=named("cashbook-receipt-facts") as Label
    var evidence:=local("Paper 10","Бумага 10") if fresh else local("hall ticket only 8","только билет 8")
    if not need(receipt and evidence in receipt.text and "r1" in receipt.text,"Cashbook lost physical cost"):return
    if not await shot("05-ledger",named("cashbook-receipt")) or not await use("ledger-open-record"):return
    var history:=named("archive-selected-detail") as Label
    if not need(history and local("Paid ","Оплачено ")+str(charge) in history.text and
        (fresh or evidence in history.text),"Cashbook returned to the wrong receipt"):return
    if not await shot("06-source",history):return
    print("GODOT SECTION CARRY PASS ",root.size," ",local("EN","RU")," paid=",charge," charge count=1 saved twice")
