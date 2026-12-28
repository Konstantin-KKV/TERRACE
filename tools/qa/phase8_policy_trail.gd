extends "phase8_reopened_table.gd"

func record(id:String)->bool:
    var page:=node("archive-open-document")
    return check(page!=null and page.get_meta("history_id","")==id.replace("-",""),"Wrong historical source for "+id)

func paperwork(id:String,history:String,photo:String,expected:String,title:String)->bool:
    if not record(history) or not await click("archive-payment-"+id.replace("-",""),true):return false
    var receipt:=node("cashbook-receipt")
    var label:=node("cashbook-receipt-facts") as Label
    if not check(receipt!=null and receipt.get_meta("transaction_id","")==id.replace("-","") and label!=null and
        expected in label.text and title==node("cashbook-receipt-title").text and
        node("ledger-open-record").get_meta("history_id","")==history.replace("-",""),"Wrong payment, facts or reverse record"):return false
    if not await capture_folio(photo+".png",receipt) or not await click("ledger-open-record",true):return false
    return record(history)

func capacity(before:Dictionary)->bool:
    var programme:Dictionary=before.InternationalPrograms[0]
    var licence:Dictionary=before.ClubTransitions[0].Federation
    var attended:bool=programme.Outcome.Participants.size()>0
    var day:String=programme.Outcome.On
    if not await offers() or not await click("exchange-coasts",true):return false
    var report:=node("coast-group-report")
    var note:=choose("Attended · 2","Участвовали · 2") if attended else choose("No delegation","Никто не поехал")
    if not check(report!=null and note in report.text and node("coast-count").get_meta("visits")==int(attended)
        and (licence.DecisionOn<=day)==attended,"Missed exchange counted or licence backdated"):return false
    if not await capture_folio("01-contact.png",report) or not await click("coast-group-report",true):return false
    if not record(programme.Outcome.HistoryId) or not await capture_folio("02-outcome.png",node("archive-open-document")):return false
    if not await click("exchange-proof-invitation",true):return false
    if not await paperwork(programme.TransactionId,programme.AgreementHistoryId,"03-invitation",
        choose("Includes entry fee · 18","В том числе сбор · 18"),choose("International invitation","Международное приглашение")):return false
    if not await click("exchange-proof-result",true) or not record(programme.Outcome.HistoryId):return false
    if not await click("exchange-proof-ticket",true) or not record(before.MatchdayPlans[0].ConfirmationHistoryId):return false
    if not await reload_career() or not await offers() or not await click("exchange-coasts",true):return false
    if not await click("coast-group-report",true) or not await click("exchange-proof-licence",true):return false
    if not record(licence.ClearanceId.Value) or not await click("licence-proof-filing",true):return false
    if not await paperwork(licence.TransactionId,licence.SubmissionId.Value,"04-licence",
        choose("Group · 35","От группы · 35"),choose("Licence application","Заявка на лицензию")):return false
    if not await click("licence-proof-transfer",true) or not record(before.ClubTransitions[0].TransferId.Value):return false
    if not check(before==await read_pointer_save(),"Looking at old transfers changed the save"):return false
    print("GODOT POLICY TRAIL PASS ",choose("EN","RU")," due=",licence.DecisionOn," attended=",attended)
    return true
