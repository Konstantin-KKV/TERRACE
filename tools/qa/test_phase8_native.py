"""Log and viewport gates against false-positive native passes."""
from contextlib import redirect_stderr, redirect_stdout
import io
from pathlib import Path
from subprocess import CompletedProcess
import tempfile
import unittest
from unittest.mock import patch
import phase8_native
from phase8_native import CASES, HANDOVER_SLOTS, PROOFS, SIZES, SLOT_OPTIONS, verdict


class TestPhase8Gate(unittest.TestCase):
    def check_run(self, text="GODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS RU", size=(1280,720), code=0, case="peer"):
        with tempfile.TemporaryDirectory() as output:
            file = Path(output)/"test.png"
            # Header and terminal bytes only. No artwork is captured in this unit test.
            file.write_bytes(b"\x89PNG\r\n\x1a\n" + bytes(8) + b"\x00\x00\x05\x00\x00\x00\x02\xd0IEND" + bytes(4))
            return verdict(code,text,case,"ru",size,[file])

    def check_proof(self, case, log, lang="ru", omit=None):
        with tempfile.TemporaryDirectory() as output:
            captures = []
            size = SIZES[lang]
            for name in PROOFS[case][1]:
                if name == omit:
                    continue
                image = Path(output)/(name+".png")
                dimensions = b"".join(n.to_bytes(4,"big") for n in size)
                image.write_bytes(b"\x89PNG\r\n\x1a\n" + bytes(8) + dimensions + b"IEND" + bytes(4))
                captures.append(image)
            return verdict(0, log, case, lang, size, captures)

    def test_deliberately_truncated_lesson_is_not_a_blanket_error_exemption(self):
        frame = "     at: void MainScene.ReportCampaignLoadFailure(System.Exception) (res://MainScene.cs:2215)"
        trace = "\n".join(("STUDY DAMAGE BEGIN",
            "WARNING: Expected depth to be zero at the end of the JSON payload. There is an open JSON object.",
            frame, "STUDY DAMAGE PRESERVED",
            "GODOT STUDY PASS RU (1280, 720) isolated=true paid=true restored=true replay=true"))
        self.assertEqual(self.check_proof("relations",trace), "pass")
        for extra in ("ERROR: test", "Unhandled exception", "WriteCampaignSave", "ObjectDB instances leaked", "ReportCampaignLoadFailure"):
            self.assertEqual(self.check_proof("relations",trace.replace(frame,frame+"\n"+extra)), "engine failure")
        for bad in (frame+"\n"+trace, trace+"\n"+frame, trace.replace("PRESERVED",""), trace.replace(frame,""),
                    trace.replace("Expected depth","Unknown warning"),trace.replace(frame, "\n".join([frame]*2))):
            self.assertNotEqual(self.check_proof("relations",bad), "pass")
        self.assertNotEqual(self.check_proof("relations",trace,omit="06-corrupt"), "pass")

    def test_scenario_names_cannot_shadow_earlier_routes(self):
        import ast
        tree = ast.parse(Path(__file__).with_name("phase8_native.py").read_text(encoding="utf-8"))
        for expr in ast.walk(tree):
            if isinstance(expr, ast.Dict):
                names = [k.value for k in expr.keys if isinstance(k, ast.Constant) and isinstance(k.value, str)]
                self.assertEqual(len(names),len(set(names)),f"Repeated key near line {expr.lineno}")
        self.assertEqual(CASES["studydecline"][0],"study_career")
        self.assertEqual(CASES["decline"][0],"second_colours")
        self.assertEqual(CASES["lapse"][0],"study_council")
        self.assertEqual(CASES["storybreak"][0],"story_lineage")

    def test_recent_observers_require_their_own_ordered_outcomes_and_evidence(self):
        names = {"relations", "twojars", "rivalry", "twofares", "cardseat", "bookseat", "mygate", "nogate", "sitapart", "sitout", "seatback", "gatealone", "gateempty", "gaterefund", "printsmall", "printcard", "printlarge", "singlegate", "cardgate", "passgate", "keepgate", "levelguest", "levelparty", "skydry", "skycoat", "skywet", "backdry", "backwet", "welcomegate", "giveup", "kiosk", "kioskhelp", "kioskphoto", "mypulse", "myecho", "myquiet", "publicrow", "levelrow", "highrow", "freerow", "mystand", "myduty", "mygallery", "mypage", "dutyfile", "showfile", "holdpay", "holdend", "benchrun", "replacement", "cuts", "flags", "longflag", "switchflag", "stripeflag", "worn", "mend", "noted", "unwritten", "fewerhands", "nobodyin", "calledoff", "clothback", "upperrail", "lowerrail", "sidebench", "lastname", "bothnames", "askone", "askboth", "zellijsum", "zellijaway", "zellijkicks", "carbon", "plumes", "thirdrow", "tracing", "metaltype", "racingboat", "azulejo", "sweets", "varzeareturn", "passing", "sidebyside", "rivalbench", "withdrawnseat", "nosharedseat", "twoplaces", "lasttram", "bookstrip", "firstvisit", "backpage", "nighttype", "lastreturn", "twoscarves", "ramparrow", "calls", "cupwindow", "ballotback", "tinmoney", "sixes", "docklist", "riverrig", "ropewalk", "figs", "olivegate", "eighth", "telaio", "navetta", "darsena", "italyfinal", "twotowns", "sparekey", "kitloan", "oddboots", "lantern", "archway", "saturday", "vatrareturn", "studydecline", "handoff", "storybreak", "songbook", "scarfdates", "lakemail", "kemer", "sails", "lakepost", "playoffseat", "turnafinal", "stoaissue", "singleprint", "homeprint", "roadprint", "blankprint", "roadletter", "wholeletter", "network", "letters", "tramproof", "fieldproof", "postproof", "stoa", "roloi", "twotables", "timekeeper", "tenmore", "ninemore", "platanos", "keras", "courts", "typecase", "clockend", "snowrow", "latepage", "courtyard", "oldloom", "bags", "leaves", "hems", "pole", "fleetroom", "fleetletter", "fleetad", "indexart", "indexstate", "spreeplain", "spreehq", "spreelocal", "byvote", "byhold", "byflags", "baart", "bainitials", "ibaiart", "ibaiinitials", "byart", "byinitials", "comeback", "stayout", "twovoices", "sixth", "seventh", "gantry", "loom", "buoy", "linen", "hookend", "foldroad", "notebook", "ballcard", "folds", "carnet", "derbyends", "volta", "corda", "itsasargi", "olatu", "luk", "svjetlo", "kristal", "minsk", "slutsk", "venuefirst", "venueback", "bookspay", "bookskeep", "loancopy", "loanoral", "loanleave", "milllocal", "millparent", "cuprestore", "cupcouncil", "cuphold", "cupshare", "cupwait", "sidehome", "sideaway", "sideneutral", "changeend", "oldclub", "dockers", "printers", "renew", "dissolve", "endphoto", "patternphoto", "albumonly", "century", "annotate", "waitnote", "circle", "thanks", "rotate", "profiles", "readermeet", "readerwrite", "ticketincome", "ticketnone", "members", "stayteam", "form", "hall", "halt", "haltprint", "duesmove", "dueslink", "grantride", "grantcloth", "duesheld", "duespaid", "port", "portlocal", "repeat", "amend", "neutral", "appeal", "brief", "shelfspace", "tworolls", "twoshort", "standcover", "standrest", "reliefdrive", "arrears", "playcup", "byline", "mediated", "bytalk", "bywait", "bydecline", "pantry", "pantryhold", "printteach", "printlocal", "printstay", "printreturn", "newtown", "staying", "posting", "shuttle", "familyroots", "hometown", "bychoice", "compare", "decline", "otherclub", "otherreturn", "roomstudy", "roombare", "plate", "gate", "honour", "reopen", "typeface", "resale", "share", "repay", "nobid",
                 "signedvote", "signednote", "shirts", "civic", "sandbox", "localportrait", "motifinks", "symbols", "artcredit", "cupcredit", "favourites",
                 "yearsale", "portfolio", "jointcover", "society", "twonames", "onescore", "repair", "keptword", "lateword", "noword", "cutback", "bookdesk", "cataloguer", "shiftlead", "officeno", "officeyes", "parcel", "library", "shift", "newjob", "pledge", "rail", "symboloptions",
                 "sectionfriend", "sectionprints", "chapter", "chaptergift", "chapterskip",
                 "studenthome", "studentaway", "apprentice", "apprenticepass", "apprenticefree", "apprenticeadmit"}
        names.update({"oralboth", "oraltie", "oralone", "trialmiss", "trialused", "trialclaim",
                      "trialback", "rollrefuse", "rollsign", "offerbranch", "offernorth", "offerrail",
                      "offerother", "offerwait", "offerstand", "hostfirst", "hostreturn", "hostother", "hostwait", "hoststand",
                      "recentrail", "recentnorth", "hostshift", "hostgenerations"})
        self.assertEqual(set(PROOFS), names)
        for case in sorted(names):
            lines, stages = PROOFS[case]
            for lang, size in SIZES.items():
                with self.subTest(case=case, lang=lang):
                    expected = ["GODOT "+marker.format(lang=lang.upper(), size=size) for marker in lines]
                    if case in phase8_native.membership.ROUTES:
                        expected.insert(0, phase8_native.membership.ROUTES[case].result)
                    if case == "relations":
                        expected[:0] = ["STUDY DAMAGE BEGIN",
                            "WARNING: Expected depth to be zero at the end of the JSON payload.",
                            "     at: void MainScene.ReportCampaignLoadFailure(System.Exception) (res://MainScene.cs:2215)",
                            "STUDY DAMAGE PRESERVED"]
                    log = "\n".join(expected)
                    self.assertEqual(self.check_proof(case,log,lang), "pass")
                    self.assertNotEqual(self.check_proof(case,log+" incomplete",lang), "pass")
                    self.assertNotEqual(self.check_proof(case,log+"\n"+expected[-1],lang), "pass")
                    self.assertNotEqual(self.check_proof(case,log.replace(str(size),"(1, 1)"),lang), "pass")
                    for missing in stages:
                        self.assertEqual(self.check_proof(case,log,lang,missing), "missing capture "+missing+".png")
                    if len(lines)>1:
                        for fragment in expected:
                            self.assertNotEqual(self.check_proof(case,fragment,lang), "pass")
                        self.assertNotEqual(self.check_proof(case,"\n".join(reversed(expected)),lang), "pass")

    def test_membership_hash_has_a_text_mode_marker_and_relative_path(self):
        folder = Path("native")
        self.assertEqual(phase8_native.checksum_entry(folder, folder/"proof"/"01-file.png", "a"*64),
                         "a"*64 + "  proof/01-file.png")

    def test_membership_gate_rejects_reversed_duplicated_or_substituted_results(self):
        for case, route in phase8_native.membership.ROUTES.items():
            self.assertTrue((Path(__file__).parent / ("phase8_" + route.script + ".gd")).is_file())
            done = f"GODOT BALANCE PASS RU {route.date} {SIZES['ru']}"
            wrong = phase8_native.membership.ROUTES["offernorth" if case == "offerrail" else "offerrail"].result
            for lines in ([done], [done, route.result], [wrong, done], [wrong, route.result, done],
                          [route.result, route.result, done], [route.result, done.replace(route.date, "2024-01-01")]):
                with self.subTest(case=case, lines=lines):
                    self.assertNotEqual(self.check_proof(case, "\n".join(lines)), "pass")

    def test_new_membership_inputs_cannot_reuse_stale_files_or_inherited_player_paths(self):
        workflow = phase8_native.membership
        with tempfile.TemporaryDirectory() as output:
            root = Path(output)
            untouched = root/"existing.json"
            untouched.write_bytes(b"existing")
            fake = {"TERRACE_QA_CAREER_SLOT": str(untouched), "TERRACE_QA_OTHER_OUT": output,
                    "TERRACE_QA_VOICE_OUT": output, "TERRACE_CAPTURE_DIR": output}

            def prepare(args, **kw):
                env = kw["env"]
                self.assertNotIn("TERRACE_QA_CAREER_SLOT", env)
                self.assertNotIn("TERRACE_QA_OTHER_OUT", env)
                self.assertNotIn("TERRACE_CAPTURE_DIR", env)
                if args[1] == "test":
                    folder = Path(env["TERRACE_QA_VOICE_OUT"])
                    self.assertEqual(folder, root/"synthetic")
                    (folder/"north.json").write_bytes(b"current")
                else:
                    self.assertNotIn("TERRACE_QA_VOICE_OUT", env)
                return CompletedProcess(args, 0)

            with patch.dict("os.environ", fake), patch("subprocess.run", side_effect=prepare):
                self.assertEqual(workflow.prepare(root, root, ["offernorth", "sectionfriend"]),
                                 {"offernorth": root/"synthetic"/"north.json"})
                with self.assertRaises(FileExistsError):
                    workflow.prepare(root, root, ["offernorth"])
                self.assertEqual(untouched.read_bytes(), b"existing")

    def test_missing_empty_or_linked_membership_input_stops_before_godot(self):
        with tempfile.TemporaryDirectory() as output:
            for name in ("missing", "empty", "link"):
                root = Path(output)/name
                root.mkdir()

                def prepare(args, **kw):
                    if args[1] == "test":
                        path = root/"synthetic"/"north.json"
                        if name == "empty":
                            path.touch()
                        if name == "link":
                            path.symlink_to(Path(__file__).resolve())
                    return CompletedProcess(args, 0)

                with patch("subprocess.run", side_effect=prepare), self.assertRaises(ValueError):
                    phase8_native.membership.prepare(root, root, ["offernorth"])

    def test_journal_requires_a_completed_source_return_and_display_requires_a_ledger(self):
        self.assertEqual(CASES["sectionfriend"], ("section_friend", "SECTION CONTACT", ["--journal"]))
        contact = "GODOT SECTION CONTACT PASS RU (1280, 720) visits=2 conversation=2h shift=3h"
        journal = "GODOT SECTION JOURNAL PASS RU (1280, 720) visits=2 entries=6 source=returned purchase=linked"
        self.assertEqual(self.check_proof("sectionfriend", journal+"\n"+contact), "pass")
        self.assertNotEqual(self.check_proof("sectionfriend", contact), "pass")
        self.assertNotEqual(self.check_proof("sectionfriend", journal.replace("entries=6","entries=5")+"\n"+contact), "pass")
        paid = "GODOT SECTION PRINT PASS (1280, 720) RU football=blocked paid=16.0 revision=1 shown=1 reload=2 ledger=linked"
        self.assertEqual(self.check_proof("sectionprints",paid),"pass")
        for changed in ("paid=16.0", "ledger=linked", "shown=1", "football=blocked"):
            self.assertNotEqual(self.check_proof("sectionprints",paid.replace(changed,"missing")),"pass")

    def test_private_museum_and_missed_chapters_are_distinct(self):
        paths = {"chapter": (["--keyboard"],"museum=false"), "chaptergift": (["--museum"],"museum=true"),
                 "chapterskip": (["--miss"],"missed, left and declined")}
        for case,(switches, ending) in paths.items():
            self.assertEqual(CASES[case],("chapter","CHAPTER",switches))
            for route in paths:
                line = "GODOT CHAPTER PASS RU (1280, 720) "+ending
                self.assertEqual(self.check_proof(route,line)=="pass",route==case)
        self.assertIn("02-receipt",PROOFS["chaptergift"][1])
        self.assertIn("05-restored",PROOFS["chaptergift"][1])

    def test_optional_symbols_require_originals_privacy_and_reload(self):
        line = "GODOT SYMBOL OPTIONS PASS EN (1920, 1080) official=1 union=1 historic=1 cancel=1 immutable=1 covers=2 reload=1"
        self.assertEqual(self.check_proof("symboloptions",line,"en"),"pass")
        for change in ("immutable=1","cancel=1","covers=2","reload=1"):
            self.assertNotEqual(self.check_proof("symboloptions",line.replace(change,"missing"),"en"),"pass")
        self.assertNotEqual(self.check_proof("symbols",line,"en"),"pass")

    def test_admission_requires_a_named_mentor_visible_portrait_and_unchanged_source(self):
        self.assertEqual(HANDOVER_SLOTS, {"studentaway": "away-practice.json", "studenthome": "home-practice.json",
                                         "apprentice": "home-lesson.json", "apprenticepass": "gathering-lesson.json",
                                         "apprenticefree": "gathering-review.json", "apprenticeadmit": "home-review.json"})
        for case in HANDOVER_SLOTS:
            self.assertEqual(CASES[case][:2],("independent_role" if case.startswith("student") else "handover","BALANCE"))
            self.assertIn("--capacity",CASES[case][2])
            self.assertEqual("--decline" in CASES[case][2],case in ("apprenticefree","apprenticepass"))
            for key in ("--retake","--admit"):
                self.assertEqual(key in CASES[case][2],case=="apprenticeadmit")
        lines = ["GODOT ADMISSION FRAME PASS RU (1280, 720) portrait=(4, 3) visible=1",
                 "GODOT ADMISSION PASS RU (1280, 720) Veronika Nazarova endorsed by Aida Karimova",
                 "GODOT HANDOVER PASS 2068-07-10 open-candidacy Veronika Nazarova",
                 "GODOT BALANCE PASS RU 2068-07-10 (1280, 720)"]
        proof="\n".join(lines)
        self.assertEqual(self.check_proof("apprenticeadmit",proof),"pass")
        for bad in ["\n".join(lines[:i]+lines[i+1:]) for i in range(len(lines))] + [
                proof.replace("(4, 3)", "(2, 1)"), proof.replace("2068-07-10","2068-03-03"),
                proof.replace("Aida Karimova","another member"), proof.replace("open-candidacy","stay-independent")]:
            self.assertNotEqual(self.check_proof("apprenticeadmit",bad),"pass")

    def test_split_needs_the_right_season_section_draw_and_unchanged_source(self):
        for case, book, date, pools in (("sixth", "firth", "2027-04-09", 1), ("seventh", "lough", "2028-03-24", 2)):
            self.assertEqual(SLOT_OPTIONS[case],book)
            result=f"GODOT SECTION PASS RU (1280, 720) terrace-{book} pools={pools} games=30 club=5 reload=1"
            check=f"GODOT BALANCE PASS RU {date} (1280, 720)"
            proof=result+"\n"+check
            self.assertEqual(self.check_proof(case,proof),"pass")
            for bad in [result, check, proof.replace("club=5","club=4"), proof.replace(f"pools={pools}","pools=0")]:
                self.assertNotEqual(self.check_proof(case,bad),"pass")

    def test_prepared_slots_are_explicit_and_never_leak_into_new_careers(self):
        with tempfile.TemporaryDirectory() as output:
            folder=Path(output)
            prefix=["phase8_native.py","--godot","godot","--language","ru","--only","apprenticeadmit"]
            for extra in ([],["--handover-dir",output]):
                errors=io.StringIO()
                with patch("sys.argv",prefix+extra), redirect_stderr(errors), self.assertRaises(SystemExit) as failure:
                    phase8_native.main()
                self.assertEqual(failure.exception.code,2)
                self.assertIn("--handover-dir",errors.getvalue())
            slot=folder/"home-review.json"
            slot.write_bytes(b"synthetic test input")
            paths=[]
            def run(args,**kw):
                paths.append(kw["env"].get("TERRACE_QA_CAREER_SLOT"))
                return CompletedProcess(args,0)
            args=prefix+["sectionfriend","--handover-dir",output]
            with patch("sys.argv",args), patch.object(phase8_native,"ROOT",folder), \
                    patch.dict("os.environ",{"TERRACE_QA_CAREER_SLOT":"inherited"}), \
                    patch("subprocess.check_output",return_value="fixture"), patch("subprocess.run",side_effect=run), \
                    redirect_stdout(io.StringIO()):
                self.assertEqual(phase8_native.main(),1)  # No native captures in this mock.
            self.assertEqual(paths,[str(slot.resolve()),None])

    def test_match_memory_is_filed_only_after_the_interval_outcome(self):
        played = "GODOT INTERVAL PASS RU (1280, 720) volunteer=0 met=1 group=3 reload=2"
        filed = "GODOT MEMORY SOURCE PASS RU (1280, 720) kind=Interval stamp=1 reload=3"
        end = "GODOT BALANCE PASS RU 2026-07-05 (1280, 720)"
        self.assertEqual(self.check_proof("mypage","\n".join([played,filed,end])),"pass")
        for chain in [[filed,played,end],[played,played,filed,end],[played,filed.replace("stamp=1","stamp=0"),end]]:
            self.assertEqual(self.check_proof("mypage","\n".join(chain)),"incorrect scenario results")

    def test_two_different_branches_cannot_share_a_pass(self):
        self.assertEqual(CASES["newjob"][2], ["--new-job", "--keyboard"])
        self.assertEqual(CASES["pledge"][2], ["--league", "--keyboard"])
        self.assertEqual(CASES["rail"][2], ["--league", "--personal"])
        for case in ("shift","newjob","pledge","rail"):
            self.assertEqual(CASES[case][0],"away_shift")
            self.assertEqual(SLOT_OPTIONS[case],"shift" if case in ("shift","newjob") else "league")
        first = "GODOT AWAY SHIFT PASS RU personal=true day=2027-01-13 stamps=1"
        last = "GODOT BALANCE PASS RU 2027-01-06 (1280, 720)"
        proof = first+"\n"+last
        self.assertEqual(self.check_proof("rail",proof),"pass")
        self.assertNotEqual(self.check_proof("pledge",proof),"pass")
        for changed in [proof.replace("stamps=1","stamps=0"),proof.replace("2027-01-06","2026-07-15"),
                        first+"\n"+last.replace(" RU "," EN ")]:
            self.assertEqual(self.check_proof("rail",changed),"incorrect scenario results")

    def test_commission_success_alone_does_not_prove_a_cover(self):
        artist = "GODOT ART CAREER PASS (1280, 720) RU work=3h artist=12 contributor=4 displays=1"
        cover = "GODOT JOINT COVER PASS RU (1280, 720) gross=24 partner=6 owner=18"
        listed = "GODOT PORTFOLIO PASS RU (1280, 720) sale=1 revision=1 public=1 reload=1 hidden=1"
        chain = "\n".join([artist,cover,listed])
        self.assertEqual(self.check_proof("portfolio",chain),"pass")
        annual=chain+"\nGODOT YEAR SALES PASS RU (1280, 720) sold=8 issues=1 joint=8 receipt=1 private=1"
        self.assertEqual(self.check_proof("yearsale",annual),"pass")
        for changed in [chain,annual.replace("receipt=1","receipt=0"),annual.replace("private=1","private=0")]:
            self.assertNotEqual(self.check_proof("yearsale",changed),"pass")
        for changed in [chain.replace("hidden=1","hidden=0"), chain.replace(cover,""),chain.replace("partner=6","partner=0")]:
            self.assertNotEqual(self.check_proof("portfolio",changed),"pass")
        self.assertEqual(self.check_proof("jointcover",artist+"\n"+cover),"pass")
        self.assertNotEqual(self.check_proof("jointcover",artist),"pass")
        self.assertNotEqual(self.check_proof("jointcover",artist+"\n"+cover.replace("partner=6","partner=0")),"pass")
        crossed = artist.replace("artist=12","artist=0")+"\n"+artist.replace(" RU "," EN ")
        self.assertEqual(self.check_run(crossed,case="artist"),"incorrect career outcome")

    def test_requires_final_result(self):
        self.assertEqual(self.check_run("GODOT PHASE8 PEER PASS RU"),"missing final result")
        self.assertEqual(self.check_run("GODOT BALANCE PASS RU"),"incorrect peer path")

    def test_checks_language_and_viewport(self):
        self.assertEqual(self.check_run("GODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS EN"),"wrong language")
        self.assertTrue(self.check_run(size=(1920,1080)).startswith("wrong viewport"))

    def test_checks_the_actual_ending(self):
        for case, marker, error in [
            ("reserve", "TICKET CHARITY PASS RU funded", "wrong auction outcome"),
            ("sold", "TICKET CHARITY PASS RU unsold", "wrong auction outcome"),
            ("initials", "CIRCUIT ART PASS RU 7 illustrations", "wrong fallback art"),
            ("overstock", "INDEPENDENT PRINT PASS RU recycled 0 ", "wrong print outcome"),
            ("regional", "REGIONAL PASS RU", "missing source integrity check")
        ]:
            with self.subTest(case=case):
                self.assertEqual(self.check_run("GODOT "+marker,case=case), error)

    def test_godot_formats_whole_units_as_floats(self):
        for case, totals in [("overstock","sold 3 · recycled 37.0 "),("pressrun","sold 8 · recycled 0.0 ")]:
            self.assertEqual(self.check_run("GODOT INDEPENDENT PRINT PASS RU "+totals,case=case),"pass")

    def test_supplier_and_receipt_must_match(self):
        line = "GODOT INDEPENDENT PRINT PASS RU (1280, 720) · supplier Кооператив · sold 6 · recycled 2.0 · expense 16.0 · revenue 18.0 · transfers 2"
        self.assertEqual(self.check_run(line,case="coop"),"pass")
        for changed in ("Копицентр у дома","Срочная печать"):
            self.assertEqual(self.check_run(line.replace("Кооператив",changed),case="coop"),"incorrect printer receipt")
        self.assertEqual(self.check_run(line.replace("16.0","15.0"),case="coop"),"incorrect printer receipt")

    def test_late_career_requires_unchanged_source_and_correct_choice(self):
        line = "GODOT ARCHIVE RETURN PASS RU 2071-07-15 sign=true"
        self.assertEqual(self.check_run(line,case="witness"),"missing source integrity check")
        line += "\nGODOT BALANCE PASS RU"
        self.assertEqual(self.check_run(line,case="private"),"incorrect career outcome")
        self.assertEqual(self.check_run(line,case="witness"),"pass")

    def test_load_or_save_warnings_cannot_pass_on_a_stale_scene(self):
        for fault in ("ReportCampaignLoadFailure", "WriteCampaignSave"):
            self.assertEqual(self.check_run("WARNING: invalid data\n  at MainScene."+fault+
                                           "(Exception)\nGODOT PHASE8 PEER PASS RU\nGODOT BALANCE PASS RU"),"engine failure")

    def test_engine_error_and_timeout(self):
        self.assertEqual(self.check_run(code=124),"engine failure")
        self.assertEqual(self.check_run("GODOT BALANCE PASS RU\nSCRIPT ERROR: failure"),"engine failure")
        self.assertEqual(self.check_run(),"pass")


if __name__ == "__main__":
    unittest.main()
