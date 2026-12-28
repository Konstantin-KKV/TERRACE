extends "phase8_platform_route.gd"

func desk()->bool:
    return await click("nav-records",true) and await click("read-audit",true)

func capacity(before:Dictionary)->bool:
    var sign:=OS.get_cmdline_user_args().has("--sign")
    if not await desk():return false
    var names:=platform_control("budget-examiners") as OptionButton
    var terms:=platform_control("budget-experience") as Label
    if not check(names==null and terms!=null and "Karimova" in terms.text and
        choose("Tournament accounts","Касса турнира") in terms.text and "28" in terms.text,
        "Expected two completed tournaments and the review interval"):return false
    if not await capture_folio("01-terms.png",terms):return false
    if not await click("budget-authorize-examiner" if sign else "budget-review-books", true):return false
    var review:=platform_control("budget-review-file")
    if not check(review!=null and platform_control("budget-review-books").disabled and
        platform_control("budget-examiners")==null,"Repeat review remained possible"):return false
    var key:=str(review.get_meta("history_id"))
    if not await click("budget-review-file",true):return false
    var paper:=platform_control("archive-open-document")
    if not check(paper!=null and not key.is_empty() and str(paper.get_meta("history_id"))==key and
        platform_control("archive-paper-title").text.to_lower()==choose("financial review","акт ревизии"),
        "Wrong private record"):return false
    if not await capture_folio("02-receipt.png",paper):return false
    var after:=await read_pointer_save()
    var row:Dictionary=after.FinancialReviews[0]
    if not check(after.FinancialReviews.size()==1 and after.Transactions==before.Transactions and
        (int(after.FormatVersion)==269)==sign and row.Findings.size()==1 and
        row.Findings[0].Amount==80 and row.Findings[0].Established==sign and
        (row.get("Mandate")!=null)==sign and (not sign or row.TreasurerId==row.Mandate.Clerk.Value and
        row.Mandate.Started=="2026-07-06" and row.Mandate.Finished=="2026-07-15"),
        "Wrong assignment, fees or verdict for Aida"):return false
    if not await reload_career() or not await desk():return false
    if not check(platform_control("budget-review-books").disabled and
        str(platform_control("budget-review-file").get_meta("history_id"))==key,"Lost cooldown or signature"):return false
    return check(after==await read_pointer_save(),"Review changed after reloading")
