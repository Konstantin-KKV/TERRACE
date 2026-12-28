"""Run native Phase 8 scenarios in fresh directories. Require each route's own final result."""
import argparse
import csv
import hashlib
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import tempfile

import phase8_membership as membership

ROOT = Path(__file__).resolve().parents[2]
CLIENT = ROOT / "src" / "Terrace.Client"
# Variant, observer, final Godot log prefix, additional user switches.
CASES = {
    "tenmore": ("top_six","BALANCE",["--capacity","--lana","--upper"]),
    "ninemore": ("top_six","BALANCE",["--capacity","--lana"]),
    "sixth": ("top_six","BALANCE",["--capacity"]),
    "seventh": ("top_six","BALANCE",["--capacity","--lough"]),
    "duesmove": ("circuit_dues", "BALANCE", ["--capacity","--promoted"]),
    "dueslink": ("circuit_dues", "BALANCE", ["--capacity","--keyboard"]),
    "grantride": ("match_grant", "BALANCE", ["--capacity","--away","--keyboard"]),
    "grantcloth": ("match_grant", "BALANCE", ["--capacity"]),
    "duesheld": ("reserve", "BALANCE", []),
    "duespaid": ("reserve", "BALANCE", ["--spend","--keyboard"]),
    "stencils": ("stencils", "STENCILS", []),
    "relations": ("study", "STUDY", ["--damage"]),
    "career": ("study_career", "CAREER STUDY", []),
    "admit": ("study_career", "CAREER STUDY", ["--join"]),
    "studydecline": ("study_career", "CAREER STUDY", ["--join", "--lapse"]),
    "withdraw": ("study_career", "CAREER STUDY", ["--join", "--withdraw"]),
    "council": ("study_council", "PHASE8 STUDY", ["--abandon"]),
    "lapse": ("study_council", "PHASE8 STUDY", ["--lapse", "--keyboard"]),
    "match": ("study_match", "MATCH PRACTICE", ["--manual-archive"]),
    "still": ("study_match", "MATCH PRACTICE", ["--reduced"]),
    "alias": ("signature", "PHASE8 PRESS", []),
    "spreeplain": ("circuit","ARCHIVE LETTERS",["--berezina","--letters","--without-local-kit"]),
    "fleetroom": ("circuit","FLEETBOGEN",["--rhine","--issue=Hall"]),
    "fleetletter": ("circuit","FLEETBOGEN",["--rhine","--issue=Appeal"]),
    "fleetad": ("circuit","FLEETBOGEN",["--rhine","--issue=BackPage"]),
    "indexart": ("circuit","IMPRINT",["--berezina","--imprint"]),
    "indexstate": ("circuit","IMPRINT",["--berezina","--imprint","--second"]),
    "spreehq": ("circuit","ARCHIVE LETTERS",["--berezina","--letters"]),
    "spreelocal": ("circuit","ARCHIVE LETTERS",["--berezina","--letters","--second"]),
    "comeback": ("circuit","COMPACT",["--berezina","--minutes"]),
    "stayout": ("circuit","COMPACT",["--berezina","--minutes","--second"]),
    "twovoices": ("circuit","INTERVIEW",["--neretva","--interview"]),
    "notebook": ("circuit","INTERVIEW",["--neretva","--lights","--interview"]),
    "bags": ("circuit","CITY PRINT",["--firth", "--city-print"]),
    "leaves": ("circuit","CITY PRINT",["--lough", "--city-print"]),
    "hems": ("circuit","CITY PRINT",["--firth", "--city-print", "--lights"]),
    "pole": ("circuit","CITY PRINT",["--lough", "--city-print", "--lights"]),
    "carbon": ("circuit","ZELLIJ",["--zellij"]),
    "plumes": ("circuit","ZELLIJ",["--zellij","--lights"]),
    "thirdrow": ("circuit","ZELLIJ",["--zellij","--capital"]),
    "tracing": ("circuit","ZELLIJ",["--zellij","--second"]),
    "metaltype": ("circuit","VARZEA",["--varzea"]),
    "racingboat": ("circuit","VARZEA",["--varzea","--lights"]),
    "azulejo": ("circuit","VARZEA",["--varzea","--tile"]),
    "sweets": ("circuit","VARZEA",["--varzea","--second"]),
    "sidebyside": ("derby","BALANCE",["--capacity","--bench","--met"]),
    "rivalbench": ("derby","BALANCE",["--capacity","--bench","--met"]),
    "withdrawnseat": ("derby","BALANCE",["--capacity","--bench"]),
    "nosharedseat": ("derby","BALANCE",["--capacity","--bench"]),
    "twoplaces": ("circuit","CITY PRINT",["--varzea","--lights","--invite"]),
    "singlegate": ("home_access","BALANCE",[]),
    "cardgate": ("home_access","BALANCE",["--card-refund"]),
    "keepgate": ("home_access","BALANCE",["--pass-refund","--personal-credential"]),
    "passgate": ("home_access","BALANCE",["--pass-refund"]),
    "mygate": ("boycott_choice","BALANCE",["--independent"]),
    "nogate": ("boycott_choice","BALANCE",[]),
    "sitapart": ("boycott_choice","BALANCE",["--independent","--gate-stand"]),
    "sitout": ("boycott_choice","BALANCE",["--gate-stand"]),
    "seatback": ("home_access","BALANCE",["--pass-refund","--gate-stand"]),
    "gatealone": ("boycott_choice","BALANCE",["--independent","--review"]),
    "gateempty": ("boycott_choice","BALANCE",["--review"]),
    "gaterefund": ("home_access","BALANCE",["--pass-refund","--review"]),
    "cardseat": ("home_book","BALANCE",[]),
    "bookseat": ("home_book","BALANCE",["--season"]),
    "printsmall": ("home_price","BALANCE",["--capacity"]),
    "printcard": ("home_price","BALANCE",["--capacity","--join"]),
    "printlarge": ("home_price","BALANCE",["--capacity","--deep"]),
    "levelguest": ("platform","BALANCE",[]),
    "levelparty": ("platform","BALANCE",["--release"]),
    "skydry": ("match_sky","BALANCE",["--capacity"]),
    "skycoat": ("match_sky","BALANCE",["--capacity","--cloud"]),
    "skywet": ("match_sky","BALANCE",["--capacity","--rain"]),
    "backdry": ("ground_return","BALANCE",["--capacity"]),
    "backwet": ("ground_return","BALANCE",["--capacity","--rain"]),
    "welcomegate": ("welcome","BALANCE",["--serve"]),
    "giveup": ("welcome","BALANCE",[]),
    "kiosk": ("interval","BALANCE",[]),
    "kioskhelp": ("interval","BALANCE",["--volunteer"]),
    "kioskphoto": ("interval","BALANCE",["--separate"]),
    "mypulse": ("personal_audio","BALANCE",[]),
    "myecho": ("personal_audio","BALANCE",[]),
    "myquiet": ("personal_audio","BALANCE",["--silent"]),
    "publicrow": ("sector","BALANCE",[]),
    "levelrow": ("sector","BALANCE",["--level"]),
    "highrow": ("sector","BALANCE",["--gallery"]),
    "freerow": ("sector","BALANCE",["--release"]),
    "mystand": ("personal_stand","BALANCE",[]),
    "myduty": ("personal_stand","BALANCE",["--volunteer"]),
    "mygallery": ("personal_stand","BALANCE",["--separate"]),
    "mypage": ("memory_source","BALANCE",[]),
    "dutyfile": ("memory_source","BALANCE",["--volunteer"]),
    "showfile": ("memory_source","BALANCE",["--separate"]),
    "noted": ("withdrawal","BALANCE",["--written"]),
    "unwritten": ("withdrawal","BALANCE",[]),
    "fewerhands": ("followup","BALANCE",["--capacity"]),
    "nobodyin": ("followup","BALANCE",["--capacity"]),
    "calledoff": ("followup","BALANCE",["--capacity"]),
    "clothback": ("followup","BALANCE",["--capacity"]),
    "upperrail": ("home_section","BALANCE",["--camera"]),
    "lowerrail": ("home_section","BALANCE",["--release"]),
    "sidebench": ("home_section","BALANCE",[]),
    "lastname": ("reissue","BALANCE",["--capacity"]),
    "bothnames": ("reissue","BALANCE",["--capacity","--extra"]),
    "askone": ("guest_motion","BALANCE",["--capacity"]),
    "askboth": ("guest_motion","BALANCE",["--capacity","--pair"]),
    "zellijsum": ("zellij_return","BALANCE",["--capacity"]),
    "zellijaway": ("zellij_return","BALANCE",["--capacity","--away-goals"]),
    "zellijkicks": ("zellij_return","BALANCE",["--capacity","--kicks"]),
    "twofares": ("varzea_trip","BALANCE",[]),
    "varzeareturn": ("varzea_return","BALANCE",["--capacity"]),
    "ropewalk": ("circuit","CARMEL",["--carmel"]),
    "figs": ("circuit","CARMEL",["--carmel","--lights"]),
    "olivegate": ("circuit","CARMEL",["--carmel","--second"]),
    "eighth": ("carmel","BALANCE",["--capacity"]),
    "telaio": ("circuit","FILIGRANA",["--italy"]),
    "navetta": ("circuit","FILIGRANA",["--italy","--lights"]),
    "darsena": ("circuit","FILIGRANA",["--italy","--second"]),
    "italyfinal": ("filigrana","BALANCE",["--capacity"]),
    "lantern": ("circuit","VATRA",["--vatra"]),
    "archway": ("circuit","VATRA",["--vatra","--lights"]),
    "saturday": ("circuit","VATRA",["--vatra","--second"]),
    "vatrareturn": ("vatra_return","BALANCE",["--capacity"]),
    "kemer": ("circuit","TURNA",["--turna"]),
    "sails": ("circuit","TURNA",["--turna", "--lights"]),
    "lakepost": ("circuit","TURNA",["--turna", "--second"]),
    "handoff": ("story_lineage","BALANCE",["--capacity","--invite"]),
    "storybreak": ("story_lineage","BALANCE",["--capacity"]),
    "playoffseat": ("turna_final","BALANCE",["--capacity","--single-seat"]),
    "turnafinal": ("turna_final","BALANCE",["--capacity"]),
    "platanos": ("circuit","ISLAND",["--mesaoria"]),
    "keras": ("circuit","ISLAND",["--mesaoria","--lights"]),
    "courts": ("circuit","ISLAND",["--mesaoria","--second"]),
    "typecase": ("circuit","RIVERS",["--drini"]),
    "clockend": ("circuit","RIVERS",["--drini", "--lights"]),
    "snowrow": ("circuit","RIVERS",["--drini", "--second"]),
    "latepage": ("circuit","RIVERS",["--lana"]),
    "courtyard": ("circuit","RIVERS",["--lana", "--lights"]),
    "oldloom": ("circuit","RIVERS",["--lana", "--second"]),
    "tramproof": ("circuit","LANGUAGE",["--danube", "--two-languages"]),
    "fieldproof": ("circuit","LANGUAGE",["--drini", "--two-languages", "--read-together"]),
    "twojars": ("circuit","GATE COLLECTION",["--italy","--gate-collection"]),
    "rivalry": ("circuit","GATE COLLECTION",["--italy","--second","--gate-collection"]),
    "passing": ("circuit","PASSING",["--carmel","--two-languages","--read-together","--drill"]),
    "lasttram": ("circuit","LANGUAGE",["--zellij", "--two-languages"]),
    "bookstrip": ("circuit","LANGUAGE",["--zellij", "--two-languages", "--lights", "--read-together"]),
    "firstvisit": ("circuit","LANGUAGE",["--zellij", "--two-languages", "--capital"]),
    "backpage": ("circuit","LANGUAGE",["--zellij", "--two-languages", "--second", "--read-together"]),
    "nighttype": ("circuit","LANGUAGE",["--varzea", "--two-languages"]),
    "lastreturn": ("circuit","LANGUAGE",["--varzea", "--two-languages", "--lights", "--read-together"]),
    "twoscarves": ("circuit","LANGUAGE",["--varzea", "--two-languages", "--lights", "--ferry"]),
    "ramparrow": ("circuit","LANGUAGE",["--varzea", "--two-languages", "--tile", "--read-together"]),
    "calls": ("circuit","LANGUAGE",["--carmel", "--two-languages"]),
    "cupwindow": ("circuit","LANGUAGE",["--carmel", "--two-languages", "--lights", "--read-together"]),
    "ballotback": ("circuit","LANGUAGE",["--carmel", "--two-languages", "--second"]),
    "tinmoney": ("circuit","LANGUAGE",["--italy", "--two-languages"]),
    "sixes": ("circuit","LANGUAGE",["--italy", "--two-languages", "--lights", "--read-together"]),
    "docklist": ("circuit","LANGUAGE",["--italy", "--two-languages", "--second", "--read-together"]),
    "riverrig": ("circuit","LANGUAGE",["--italy", "--two-languages", "--second", "--lights"]),
    "twotowns": ("circuit","LANGUAGE",["--vatra", "--two-languages", "--read-together"]),
    "sparekey": ("circuit","LANGUAGE",["--vatra", "--two-languages", "--lights"]),
    "kitloan": ("circuit","VATRA KIT",["--vatra","--second","--boot-loans"]),
    "oddboots": ("circuit","LANGUAGE",["--vatra", "--two-languages", "--second"]),
    "songbook": ("circuit","LANGUAGE",["--turna", "--two-languages", "--read-together"]),
    "scarfdates": ("circuit","LANGUAGE",["--turna", "--two-languages", "--lights"]),
    "lakemail": ("circuit","LANGUAGE",["--turna", "--two-languages", "--second"]),
    "stoa": ("circuit","LANGUAGE",["--mesaoria", "--two-languages", "--read-together"]),
    "roloi": ("circuit","LANGUAGE",["--mesaoria", "--two-languages", "--lights"]),
    "timekeeper": ("circuit","CITY PRINT",["--mesaoria", "--second", "--rotation"]),
    "twotables": ("circuit","LANGUAGE",["--mesaoria", "--two-languages", "--second", "--read-together"]),
    "postproof": ("circuit","LANGUAGE",["--lana", "--two-languages"]),
    "gantry": ("circuit","CHANNEL",["--firth"]),
    "loom": ("circuit","CHANNEL",["--firth","--lights"]),
    "buoy": ("circuit","CHANNEL",["--firth","--second"]),
    "linen": ("circuit","CHANNEL",["--lough"]),
    "hookend": ("circuit","CHANNEL",["--lough","--lights"]),
    "foldroad": ("circuit","CHANNEL",["--lough","--second"]),
    "ballcard": ("circuit","PARALLEL",["--ibai","--plates","--transcript"]),
    "folds": ("circuit","PARALLEL",["--ibai","--biscay","--plates","--transcript"]),
    "carnet": ("circuit","IBAI BOOK",["--ibai","--plates"]),
    "derbyends": ("circuit","IBAI BOOK",["--ibai","--biscay","--plates"]),
    "volta": ("circuit","IBAI",["--ibai"]),
    "corda": ("circuit","IBAI",["--ibai","--lights"]),
    "itsasargi": ("circuit","IBAI",["--ibai","--biscay"]),
    "olatu": ("circuit","IBAI",["--ibai","--second"]),
    "luk": ("circuit","NERETVA",["--neretva"]),
    "svjetlo": ("circuit","NERETVA",["--neretva","--lights"]),
    "kristal": ("circuit","NERETVA",["--neretva","--second"]),
    "minsk": ("circuit","BEREZINA",["--berezina"]),
    "slutsk": ("circuit","BEREZINA",["--berezina","--second"]),
    "venuefirst": ("matchbook","MATCHBOOK",[]),
    "venueback": ("matchbook","MATCHBOOK",["--return"]),
    "voice": ("self", "SELF", []),
    "reply": ("official", "PHASE8 OFFICIAL PRESS", []),
    "cup": ("sport", "COURT", []),
    "coach": ("court_roles", "COURT ROLES", []),
    "guide": ("handbook", "HANDBOOK", []),
    "pair": ("second_sector", "TWO SECTORS", []),
    "omit": ("second_sector", "TWO SECTORS WITHDRAWAL", ["--withdraw"]),
    "peer": ("peer", "BALANCE", ["--capacity"]),
    "regional": ("regional_review", "REGIONAL", ["--capacity"]),
    "hearing": ("access", "ACCESS", []),
    "wishlist": ("ticket_gift", "MUSEUM WISHLIST", ["--wishlist"]),
    "artist": ("design_commissions", "ART CAREER", []),
    "passbrief": ("design_commissions", "ART DECLINE", ["--decline"]),
    "overdue": ("design_commissions", "ART LATE", ["--late"]),
    "witness": ("archive_return", "ARCHIVE RETURN", []),
    "private": ("archive_return", "ARCHIVE RETURN", ["--pass","--keyboard"]),
    "coop": ("publication", "INDEPENDENT PRINT", ["--co-op","--keyboard"]),
    "express": ("publication", "INDEPENDENT PRINT", ["--express"]),
    "bulk": ("publication", "INDEPENDENT PRINT", ["--co-op","--overstock","--keyboard"]),
    "casefile": ("ticket_gift", "HQ CASE", ["--hq-case"]),
    "gift": ("ticket_gift", "TICKET GIFT", []),
    "sold": ("ticket_charity", "TICKET CHARITY", []),
    "reserve": ("ticket_charity", "TICKET CHARITY", ["--high"]),
    "mend": ("scarf", "MEND", ["--mend"]),
    "benchrun": ("bench","BENCH",[]),
    "holdpay": ("deposit","DEPOSIT",[]),
    "holdend": ("deposit","DEPOSIT",["--expire"]),
    "replacement": ("scarf","REPLACEMENT",["--failed-replacement"]),
    "cuts": ("cuts","CUTS",[]),
    "switchflag": ("flag_shift","FLAG SHIFT",[]),
    "stripeflag": ("flag_shift","FLAG SHIFT",["--partial"]),
    "flags": ("flags","FLAGS",[]),
    "longflag": ("flags","LONG FLAG",["--long-labels"]),
    "worn": ("scarf", "SCARF", []),
    "patch": ("workshop_goods", "LOCAL GOODS", []),
    "jacket": ("workshop_goods", "LOCAL JACKET", ["--jacket"]),
    "postcard": ("workshop_goods", "LOCAL POSTCARD", ["--postcard"]),
    "projects": ("workshop_projects", "PROJECTS", []),
    "pressrun": ("publication", "INDEPENDENT PRINT", []),
    "overstock": ("publication", "INDEPENDENT PRINT", ["--overstock","--keyboard"]),
    "byvote": ("symbols","BEREZINA HEARING",["--berezina","--public"]),
    "byhold": ("symbols","BEREZINA HEARING",["--berezina","--public","--decline"]),
    "byflags": ("symbols","BEREZINA FLAGS",["--berezina"]),
    "ibaiart": ("circuit_portraits","IBAI ART",["--ibai"]),
    "ibaiinitials": ("circuit_portraits","IBAI ART",["--ibai","--without-local-kit"]),
    "baart": ("circuit_portraits","NERETVA ART",["--neretva"]),
    "bainitials": ("circuit_portraits","NERETVA ART",["--neretva","--without-local-kit"]),
    "byart": ("circuit_portraits","BEREZINA ART",["--berezina"]),
    "byinitials": ("circuit_portraits","BEREZINA ART",["--berezina","--without-local-kit"]),
    "initials": ("circuit_portraits", "CIRCUIT ART", ["--without-local-kit"]),
    "portrait": ("circuit_portraits", "PORTRAIT CHOICE", ["--portrait-choice"]),
    "sandbox": ("sandbox", "LOCAL WORLD", []),
    "localportrait": ("local_portrait", "LOCAL PORTRAIT", []),
    "motifinks": ("symbols", "MOTIF INKS", ["--ink-guard", "--keyboard"]),
    "symbols": ("symbols", "SYMBOLS", []),
    "symboloptions": ("symbol_options", "SYMBOL OPTIONS", []),
    "port": ("symbols", "MANDATE", ["--hearing","--mandate","--repeat","--port"]),
    "portlocal": ("symbols", "MANDATE", ["--hearing","--mandate","--repeat","--port","--neutral","--keyboard"]),
    "repeat": ("symbols", "MANDATE", ["--hearing","--mandate","--repeat"]),
    "amend": ("symbols", "MANDATE", ["--hearing","--mandate","--amend"]),
    "neutral": ("symbols", "MANDATE", ["--hearing","--mandate","--neutral","--keyboard"]),
    "appeal": ("symbols", "MANDATE", ["--hearing","--mandate"]),
    "signedvote": ("symbols", "MOTIF VOTE", ["--hearing","--charter","--keyboard"]),
    "signednote": ("symbols", "MOTIF VOTE", ["--hearing"]),
    "shirts": ("shirt", "SHIRT PROVENANCE", []),
    "resale": ("shirt", "SHIRT PROVENANCE", ["--sell"]),
    "typeface": ("font", "FONT", ["--keyboard"]),
    "plate": ("ground_heritage", "GROUND HERITAGE", ["--keyboard"]),
    "gate": ("ground_heritage", "GROUND HERITAGE", ["--gate"]),
    "honour": ("two_coasts", "TWO COASTS", ["--honour", "--keyboard"]),
    "singleprint": ("derby","BALANCE",["--capacity", "--visitor", "--single"]),
    "stoaissue": ("circuit","CITY PRINT",["--mesaoria", "--captions"]),
    "homeprint": ("derby","BALANCE",["--capacity"]),
    "roadprint": ("derby","BALANCE",["--capacity", "--visitor"]),
    "blankprint": ("derby","BALANCE",["--capacity", "--blank"]),
    "roadletter": ("away_credit","BALANCE",["--capacity"]),
    "wholeletter": ("away_credit","BALANCE",["--capacity","--coach"]),
    "network": ("post_network","BALANCE",["--capacity"]),
    "letters": ("two_coasts","LETTERS",["--letters","--keyboard"]),
    "reopen": ("two_coasts", "TWO COASTS", []),
    "newtown": ("household_move", "RESIDENCE", ["--keyboard"]),
    "staying": ("household_move", "RESIDENCE", ["--stay"]),
    "shelfspace": ("shelf","SHELF",[]),
    "tworolls": ("crew","CREW",[]),
    "twoshort": ("crew","CREW",["--short"]),
    "standcover": ("relief","RELIEF",[]),
    "standrest": ("relief","RELIEF",["--rest"]),
    "reliefdrive": ("debate","DEBATE",["--overdue","--drive"]),
    "arrears": ("debate","DEBATE",["--overdue"]),
    "playcup": ("debate","DEBATE",["--keyboard"]),
    "byline": ("debate","DEBATE",["--accept"]),
    "mediated": ("debate","DEBATE",["--mediate"]),
    "bytalk": ("debate","DEBATE",["--discuss"]),
    "bywait": ("debate","DEBATE",["--postpone"]),
    "bydecline": ("debate","DEBATE",["--decline"]),
    "brief": ("pantry","PANTRY",["--hold","--brief"]),
    "pantry": ("pantry","PANTRY",["--keyboard"]),
    "pantryhold": ("pantry","PANTRY",["--hold"]),
    "printteach": ("print_guest", "PRINT EDITION", ["--keyboard","--next-year"]),
    "printlocal": ("print_guest", "PRINT EDITION", ["--next-year","--local"]),
    "printstay": ("print_guest", "PRINT GUEST", ["--keyboard"]),
    "printreturn": ("print_guest", "PRINT GUEST", ["--leave"]),
    "posting": ("depot_placement", "DEPOT", ["--keyboard"]),
    "shuttle": ("depot_placement", "DEPOT", ["--share"]),
    "familyroots": ("club_origin", "CLUB ORIGIN", ["--keyboard"]),
    "hometown": ("club_origin", "CLUB ORIGIN", ["--hometown"]),
    "bychoice": ("club_origin", "CLUB ORIGIN", ["--choice"]),
    "compare": ("second_colours", "CLUB TALK", ["--keyboard","--compare"]),
    "decline": ("second_colours", "CLUB TALK", ["--different-priorities"]),
    "otherclub": ("second_colours", "SECOND CLUB", ["--keyboard"]),
    "otherreturn": ("second_colours", "SECOND CLUB", ["--return-ticket"]),
    "roomstudy": ("club_trust", "READING ROOM", ["--keyboard","--room"]),
    "roombare": ("club_trust", "READING ROOM", ["--room","--no-witness"]),
    "share": ("club_trust", "TRUST", ["--keyboard"]),
    "repay": ("club_trust", "TRUST", ["--refund"]),
    "nobid": ("club_trust", "TRUST", ["--reject", "--without-local-kit"]),
    "civic": ("civic", "CIVIC", []),
    "artcredit": ("yearbook_art", "ART AWARDS", []),
    "cupcredit": ("yearbook_cup", "CUP CREDIT", []),
    "favourites": ("sporting_favourites", "SPORTING FAVOURITES", []),
    "yearsale": ("sales", "YEAR SALES", []),
    "portfolio": ("portfolio", "PORTFOLIO", []),
    "jointcover": ("joint_cover", "JOINT COVER", []),
    "bookspay": ("books", "BALANCE", ["--capacity","--copy","--pay"]),
    "bookskeep": ("books", "BALANCE", ["--capacity","--copy"]),
    "loancopy": ("loan", "BALANCE", ["--capacity","--copy"]),
    "loanoral": ("loan", "BALANCE", ["--capacity"]),
    "loanleave": ("loan", "BALANCE", ["--capacity","--leave"]),
    "century": ("directory_year", "BALANCE", ["--capacity"]),
    "endphoto": ("photograph", "PHOTOGRAPH", []),
    "patternphoto": ("photograph", "PHOTOGRAPH", ["--detail"]),
    "albumonly": ("photograph", "PHOTOGRAPH", ["--text-only"]),
    "milllocal": ("millhaven", "MILLHAVEN", ["--fund", "--homecoming","--local"]),
    "millparent": ("millhaven", "MILLHAVEN", ["--fund", "--homecoming"]),
    "cuprestore": ("interruption", "RETURN CUP", ["--fund", "--homecoming"]),
    "cupcouncil": ("interruption", "RETURN CUP", ["--fund", "--homecoming", "--council"]),
    "cuphold": ("interruption", "RETURN CUP", ["--fund", "--homecoming", "--deferred"]),
    "cupshare": ("interruption", "INTERRUPTED CUP", ["--fund"]),
    "cupwait": ("interruption", "INTERRUPTED CUP", []),
    "sidehome": ("side", "NATIONAL CHOICE", []),
    "sideaway": ("side", "NATIONAL CHOICE", ["--away"]),
    "sideneutral": ("side", "NATIONAL CHOICE", ["--neutral"]),
    "changeend": ("lineage", "PORT LIFE", ["--switch"]),
    "oldclub": ("lineage", "PORT LIFE", []),
    "dockers": ("phoenix", "PORT CLUBS", []),
    "printers": ("phoenix", "PORT CLUBS", ["--printers"]),
    "renew": ("lease", "FIELD LEASE", ["--fund"]),
    "dissolve": ("lease", "FIELD LEASE", []),
    "annotate": ("witness", "CREW QUESTION", []),
    "waitnote": ("witness", "CREW QUESTION", ["--leave-open"]),
    "circle": ("circle", "GROUP CIRCULATION", []),
    "thanks": ("reactions", "BOARD REACTION", []),
    "rotate": ("reactions", "BOARD REACTION", ["--rotate"]),
    "profiles": ("profiles", "PROFILES", []),
    "readermeet": ("reader", "BOARD READER", ["--meet"]),
    "readerwrite": ("reader", "BOARD READER", []),
    "ticketincome": ("gate_income", "GATE INCOME", ["--attend"]),
    "ticketnone": ("gate_income", "GATE INCOME", []),
    "members": ("continuity", "CONTINUITY", []),
    "stayteam": ("continuity", "CONTINUITY", ["--attend"]),
    "form": ("form", "SECTION FORM", []),
    "halt": ("society_pause", "SECTION PAUSE", []),
    "haltprint": ("section_prints","SECTION PRINT",["--pause-sections"]),
    "hall": ("hall", "HALL", []),
    "society": ("society", "SOCIETY", []),
    "sectionfriend": ("section_friend", "SECTION CONTACT", ["--journal"]),
    "sectionprints": ("section_prints", "SECTION PRINT", []),
    "chapter": ("chapter", "CHAPTER", ["--keyboard"]),
    "chaptergift": ("chapter", "CHAPTER", ["--museum"]),
    "chapterskip": ("chapter", "CHAPTER", ["--miss"]),
    "studentaway": ("independent_role", "BALANCE", ["--capacity","--keyboard"]),
    "studenthome": ("independent_role", "BALANCE", ["--capacity"]),
    "apprentice": ("handover", "BALANCE", ["--capacity", "--keyboard"]),
    "apprenticepass": ("handover", "BALANCE", ["--capacity", "--decline"]),
    "apprenticefree": ("handover", "BALANCE", ["--capacity", "--decline", "--keyboard"]),
    "apprenticeadmit": ("handover", "BALANCE", ["--capacity", "--retake", "--admit", "--keyboard"]),
    "twonames": ("private_account","WITNESS PAGE",["--album"]),
    "onescore": ("private_account","WITNESS PAGE",["--album","--independent"]),
    "repair": ("private_account","CONTACT REPAIR",["--late","--repair"]),
    "keptword": ("private_account","PRIVATE ACCOUNT",[]),
    "lateword": ("private_account","PRIVATE ACCOUNT",["--late"]),
    "noword": ("private_account","PRIVATE ACCOUNT",["--pass"]),
    "cutback": ("parcel_notice","PARCEL NOTICE",[]),
    "bookdesk": ("parcel_notice","PARCEL NOTICE",["--switch"]),
    "cataloguer": ("practice_lesson","PRACTICE LESSON",["--archive"]),
    "shiftlead": ("practice_lesson","PRACTICE LESSON",[]),
    "officeno": ("office_reply","OFFICE REPLY",["--retire"]),
    "officeyes": ("office_reply","OFFICE REPLY",[]),
    "parcel": ("city","CIVIL JOB",["--civil","--parcels"]),
    "library": ("city","CIVIL JOB",["--civil"]),
    "shift": ("away_shift", "AWAY SHIFT", []),
    "newjob": ("away_shift", "AWAY SHIFT", ["--new-job", "--keyboard"]),
    "pledge": ("away_shift", "AWAY SHIFT", ["--league", "--keyboard"]),
    "rail": ("away_shift", "AWAY SHIFT", ["--league", "--personal"]),
}
# Keys that share the same synthetic opening must never silently use a different input.
SLOT_OPTIONS = {
    "bookspay": "supervised", "bookskeep": "localroom",
    "loancopy": "reading", "loanoral": "reading", "loanleave": "reading",
    "century": "century",
    "tenmore": "lanatitle", "ninemore": "lanasurvival",
    "sixth": "firth", "seventh": "lough",
    "handoff":"handoff", "storybreak":"storybreak",
    "eighth":"carmel",
    "italyfinal":"italyfinal",
    "sidebyside":"sidebyside",
    "rivalbench":"rivalbench",
    "withdrawnseat":"withdrawnseat",
    "nosharedseat":"nosharedseat",
    "singlegate":"singlegate", "cardgate":"cardgate", "passgate":"passgate", "keepgate":"passgate",
    "mygate":"boycott", "nogate":"boycott",
    "sitapart":"boycott", "sitout":"boycott", "seatback":"passgate",
    "gatealone":"boycott", "gateempty":"boycott", "gaterefund":"passgate",
    "cardseat":"homebook", "bookseat":"homebook",
    "printsmall":"homeprice", "printcard":"homeprice", "printlarge":"homeprice",
    "levelguest":"platform", "levelparty":"platform",
    "skydry":"skydry",
    "skycoat":"skycoat",
    "skywet":"skywet",
    "backdry":"skydry",
    "backwet":"skywet",
    "welcomegate":"homeend",
    "giveup":"homeend",
    "kiosk":"homeend",
    "kioskhelp":"homeend",
    "kioskphoto":"homeend",
    "mypulse":"pulseprint", "myecho":"echoprint", "myquiet":"homeend",
    "publicrow":"homeend", "levelrow":"homeend", "highrow":"homeend", "freerow":"homeend", "mystand":"homeend",
    "myduty":"homeend",
    "mygallery":"homeend",
    "mypage":"homeend",
    "dutyfile":"homeend",
    "showfile":"homeend",
    "noted":"homeend", "unwritten":"homeend",
    "fewerhands":"fewerhands",
    "nobodyin":"nobodyin",
    "calledoff":"calledoff",
    "clothback":"clothback",
    "upperrail":"homeend", "lowerrail":"homeend", "sidebench":"homeend",
    "lastname":"guestmotion", "bothnames":"guestmotion",
    "askone":"guestmotion", "askboth":"guestmotion",
    "zellijsum":"zellijsum",
    "zellijaway":"zellijaway",
    "zellijkicks":"zellijkicks",
    "twofares":"twofares",
    "varzeareturn":"varzea",
    "vatrareturn":"vatrareturn",
    "playoffseat":"turnafinal", "turnafinal":"turnafinal", "singleprint":"singleprint", "homeprint":"homeprint", "roadprint":"roadprint", "blankprint":"blankprint",
    "network":"network", "roadletter":"roadletter", "wholeletter":"wholeletter",
    "duesmove": "promoted", "dueslink": "linked",
    "grantride": "ride", "grantcloth": "cloth",
    "duesheld": "reserve", "duespaid": "low",
    "peer": "peer", "regional": "regional", "witness": "witness", "private": "witness",
    "shift": "shift", "newjob": "shift", "pledge": "league", "rail": "league",
}

# File names are emitted by the StandHandover tests in a caller-supplied empty directory.
HANDOVER_SLOTS = {
    "studentaway": "away-practice.json", "studenthome": "home-practice.json",
    "apprentice": "home-lesson.json", "apprenticepass": "gathering-lesson.json",
    "apprenticefree": "gathering-review.json", "apprenticeadmit": "home-review.json",
}

# Exact Godot lines in observer order. Some child observers return to the parent
# for a final check (including a digest check on prepared career slots).
ART = "ART CAREER PASS {size} {lang} work=3h artist=12 contributor=4 displays=1"
COURT = "COURT PASS {lang} {size} classes, withdrawal, semifinal, placement, history, save/load"
JULY = "BALANCE PASS {lang} 2026-07-15 {size}"
JANUARY = "BALANCE PASS {lang} 2027-01-06 {size}"
PORT_IMAGES = ["08-carried","09-offer","10-filed","11-city","11b-file","12-local","13-receipt"]
MANDATE_IMAGES = ["01-register","01a-question","01b-vote","01c-decision","02-workshop","03-submit","04-options","05-accepted","06-record","07-minutes"]
BALLOT_IMAGES = ["01-register","02-workshop","03-submit","04-opposition","05-accepted","05-linked","06-reload"]
TRUST_IMAGES = ["01-desk","02-guarantee","03-held","03b-private","04-funded","04b-payment","05-ruling","06-decision","07-outcome"]
ROOM_IMAGES = TRUST_IMAGES[:-1]+["07-terms","08-reserve","09-evidence","10-decision","12-ruling"]
COAST_IMAGES = ["01-start","02-opening","04-notice","05-archive","07-after"]
END_IMAGES = ["01-invitation","02-review","03-filed","04-decision","06-reload"]
SHIRT_IMAGES = ["00-admission","01-claim","02-review","03-contradiction","04-fee","05-inconclusive",
                "06-owned","06b-debit","07-demand","08-reloaded"]
SHIRT_RECEIPTS = "SHIRT PROVENANCE PASS {lang} {size} 3 receipts, fee 3 + 3, purchase 23.0"
ROOT_IMAGES = ["01-memory","02-cities","03-day","04-choice"]
CLUB_IMAGES = ["01-ground","02-choice","03-ticket","05-visit","06-pause","07-proof"]
NERETVA_IMAGES = ["01-register","02-choice","03-launch","04-headquarters","05-reloaded","06-atlas","07-career","08-local"]
CITY_PRINT_IMAGES = NERETVA_IMAGES + ["12-table","13-copy","13-reopened","14-programme","15-museum"]
LANGUAGE_IMAGES = CITY_PRINT_IMAGES + ["09-languages"]
PARALLEL_IMAGES = NERETVA_IMAGES + ["06a-sheet","06b-crossing","09-languages","10-marks","11-private","12-table","13-copy","13-reopened","14-programme","15-museum"]
INTERVIEW_IMAGES = NERETVA_IMAGES + ["09-words","10-print","11-copy","12-diary","13-reopened","14-programme","15-museum"]
FLEET_IMAGES = ["01-register","02-choice","03-launch","04-headquarters","05-reloaded","06-statements",
                "07-ballot","08-contract","09-edition","10-receipt"]
IMPRINT_IMAGES = ["01-register","02-choice","03-launch","04-headquarters","05-reloaded","06-panel",
                  "07-refused","08-edition","09-receipt","10-proof"]
LETTER_IMAGES = ["01-register","02-choice","03-launch","04-headquarters","05-reloaded","06-letter",
                 "07-first","08-election","09-room","10-return","11-file"]
COMPACT_IMAGES = ["01-register","02-choice","03-launch","04-headquarters","05-reloaded","06-minutes",
                  "07-evening","08-vote","09-decision","10-second","11-checked","12-opening"]
PROOFS = {
    "byvote": (["BEREZINA HEARING PASS {lang} {size} voices=4 threshold=3 refused=false paid=1 reload=1"],
               ["01-state","02-workshop","03-submit","04-ballot","05-note","06-receipt","07-reload"]),
    "byhold": (["BEREZINA HEARING PASS {lang} {size} voices=4 threshold=3 refused=true paid=0 reload=1"],
               ["01-state","02-workshop","03-submit","04-ballot","07-reload"]),
    "byflags": (["BEREZINA FLAGS PASS {lang} {size} country=1 stencil=1 private=3 ruling=unchanged reload=1"],
                ["01-state","02-workshop","03-private","04-views","05-reload","06-book"]),
    "ibaiart": (["IBAI ART PASS {lang} {size} groups=16 people=64 reload=1 art=64"],
                ["file-50100","file-50101","file-50202","file-50700","file-50701","file-50803","file-51302","file-51603"]),
    "ibaiinitials": (["IBAI ART PASS {lang} {size} groups=16 people=64 reload=1 art=0"],
                     ["file-50100","file-50101","file-50202","file-50700","file-50701","file-50803","file-51302","file-51603"]),
    "baart": (["NERETVA ART PASS {lang} {size} groups=14 people=56 reload=1 art=56"],
              ["file-40100","file-40101","file-40202","file-40301","file-40502","file-41403"]),
    "bainitials": (["NERETVA ART PASS {lang} {size} groups=14 people=56 reload=1 art=0"],
                   ["file-40100","file-40101","file-40202","file-40301","file-40502","file-41403"]),
    "byart": (["BEREZINA ART PASS {lang} {size} groups=12 people=48 reload=1 art=48"],
              ["file-30100","file-30102","file-30901","file-30902"]),
    "byinitials": (["BEREZINA ART PASS {lang} {size} groups=12 people=48 reload=1 art=0"],
                   ["file-30100","file-30102","file-30901","file-30902"]),
    "spreeplain": (["ARCHIVE LETTERS PASS {lang} {size} local=false copies=2 readers=3 grant=35 reply=1 reload=2 plates=0"],LETTER_IMAGES),
    "fleetroom": (["FLEETBOGEN PASS {lang} {size} edition=Hall paid=48 local=23 attended=5 reload=2 receipt=1"],FLEET_IMAGES),
    "fleetletter": (["FLEETBOGEN PASS {lang} {size} edition=Appeal paid=18 local=35 attended=5 reload=2 receipt=1"],FLEET_IMAGES),
    "fleetad": (["FLEETBOGEN PASS {lang} {size} edition=BackPage paid=4 local=35 attended=2 reload=2 receipt=1"],FLEET_IMAGES),
    "indexart": (["IMPRINT PASS {lang} {size} start=Minsk refused=1 paid=12 reload=2 receipt=1"],IMPRINT_IMAGES),
    "indexstate": (["IMPRINT PASS {lang} {size} start=Slutsk refused=1 paid=12 reload=2 receipt=1"],IMPRINT_IMAGES),
    "spreehq": (["ARCHIVE LETTERS PASS {lang} {size} local=false copies=2 readers=3 grant=35 reply=1 reload=2 plates=3"],LETTER_IMAGES),
    "spreelocal": (["ARCHIVE LETTERS PASS {lang} {size} local=true copies=2 readers=3 grant=35 reply=1 reload=2 plates=3"],LETTER_IMAGES),
    "comeback": (["COMPACT PASS {lang} {size} start=Minsk evenings=2 cost=70 reload=2 returned"],COMPACT_IMAGES),
    "stayout": (["COMPACT PASS {lang} {size} start=Slutsk evenings=2 cost=70 reload=2 held"],COMPACT_IMAGES),
    "twovoices": (["INTERVIEW PASS {lang} {size} start=Luk private=2 visit=1 shift=1 copies=1 reload=3"],INTERVIEW_IMAGES),
    "notebook": (["INTERVIEW PASS {lang} {size} start=Svjetlo private=2 visit=1 shift=1 copies=0 reload=3"],INTERVIEW_IMAGES),
    "bags": (["CITY PRINT PASS {lang} {size} start=Riveters private=0 debit=3 reload=3"],CITY_PRINT_IMAGES),
    "leaves": (["CITY PRINT PASS {lang} {size} start=Shuttle private=0 debit=6 reload=3"],CITY_PRINT_IMAGES),
    "hems": (["CITY PRINT PASS {lang} {size} start=Loom private=1 debit=0 reload=3"],CITY_PRINT_IMAGES),
    "pole": (["CITY PRINT PASS {lang} {size} start=Rivet private=1 debit=0 reload=3"],CITY_PRINT_IMAGES),
    "carbon": (["ZELLIJ PASS {lang} {size} start=Lina Berrada teams=32 games=480 member=1 reload=2"],NERETVA_IMAGES),
    "plumes": (["ZELLIJ PASS {lang} {size} start=Nadia Amrane teams=32 games=480 member=1 reload=2"],NERETVA_IMAGES),
    "thirdrow": (["ZELLIJ PASS {lang} {size} start=Sara Bennani teams=32 games=480 member=1 reload=2"],NERETVA_IMAGES),
    "tracing": (["ZELLIJ PASS {lang} {size} start=Salim Rahali teams=32 games=480 member=1 reload=2"],NERETVA_IMAGES),
    "metaltype": (["VARZEA PASS {lang} {size} start=Luana Prado teams=40 games=380 member=1 reload=2"],NERETVA_IMAGES),
    "racingboat": (["VARZEA PASS {lang} {size} start=Noemi Vargas teams=40 games=380 member=1 reload=2"],NERETVA_IMAGES),
    "azulejo": (["VARZEA PASS {lang} {size} start=Marta Conceição teams=40 games=380 member=1 reload=2"],NERETVA_IMAGES),
    "sweets": (["VARZEA PASS {lang} {size} start=João Peixoto teams=40 games=380 member=1 reload=2"],NERETVA_IMAGES),
    "sidebyside": (["BENCH PASS {lang} {size} together=1 reload=1","BALANCE PASS {lang} 2026-09-19 {size}"],["01-before","02-after"]),
    "rivalbench": (["BENCH PASS {lang} {size} together=1 reload=1","BALANCE PASS {lang} 2026-09-19 {size}"],["01-before","02-after"]),
    "withdrawnseat": (["BENCH PASS {lang} {size} together=0 reload=1","BALANCE PASS {lang} 2026-09-19 {size}"],["01-before","02-after"]),
    "nosharedseat": (["BENCH PASS {lang} {size} together=0 reload=1","BALANCE PASS {lang} 2026-09-19 {size}"],["01-before","02-after"]),
    "twoplaces": (["CITY PRINT PASS {lang} {size} start=Noemi Vargas debit=4 authors=2 reload=3"],NERETVA_IMAGES+["12-table","13-copy","14-planning"]),
    "singlegate": (["HOME ACCESS PASS {lang} {size} credit=22 stamps=0 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-terms","02-receipt"]),
    "cardgate": (["HOME ACCESS PASS {lang} {size} credit=20 stamps=0 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-terms","02-receipt","03-history"]),
    "keepgate": (["HOME ACCESS PASS {lang} {size} fee=8 stamps=1 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-terms","02-valid","03-history"]),
    "passgate": (["HOME ACCESS PASS {lang} {size} credit=13 stamps=0 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-terms","02-receipt","03-history"]),
    "sitapart": (["STAND GATE PASS {lang} {size} place=1 protest=1",
        "BOYCOTT CHOICE PASS {lang} {size} inside=1 abstain=1 group=1 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-choice","02-reply","03-history","04-gate","05-entrance","06-play"]),
    "sitout": (["STAND GATE PASS {lang} {size} place=-1 protest=2",
        "BOYCOTT CHOICE PASS {lang} {size} inside=0 abstain=2 group=1 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-choice","02-reply","03-history","04-gate","05-entrance","06-play"]),
    "seatback": (["STAND GATE PASS {lang} {size} place=0 protest=0",
        "HOME ACCESS PASS {lang} {size} credit=13 stamps=0 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-terms","02-receipt","03-history","04-gate","05-entrance","06-play"]),
    "gatealone": (["GATE REVIEW PASS {lang} {size} visits=2 net=20 reload=3",
        "BOYCOTT CHOICE PASS {lang} {size} inside=1 abstain=1 group=1 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-choice","02-reply","03-history","04-review","05-archive"]),
    "gateempty": (["GATE REVIEW PASS {lang} {size} visits=1 net=20 reload=3",
        "BOYCOTT CHOICE PASS {lang} {size} inside=0 abstain=2 group=1 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-choice","02-reply","03-history","04-review","05-archive"]),
    "gaterefund": (["GATE REVIEW PASS {lang} {size} visits=0 net=0 reload=3",
        "HOME ACCESS PASS {lang} {size} credit=13 stamps=0 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-terms","02-receipt","03-history","04-review","05-archive"]),
    "mygate": (["BOYCOTT CHOICE PASS {lang} {size} inside=1 abstain=1 group=1 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-choice","02-reply","03-history"]),
    "nogate": (["BOYCOTT CHOICE PASS {lang} {size} inside=0 abstain=2 group=1 reload=2",
        "BALANCE PASS {lang} 2026-07-04 {size}"],["01-choice","02-reply","03-history"]),
    "cardseat": (["HOME BOOK PASS {lang} {size} visits=1 debits=2 reload=2",
        "BALANCE PASS {lang} 2026-07-15 {size}"],["01-shop","02-upgrade","03-pending","04-used"]),
    "bookseat": (["HOME BOOK PASS {lang} {size} visits=2 debits=2 reload=2",
        "BALANCE PASS {lang} 2026-07-15 {size}"],["01-shop","02-upgrade","03-pending","04-used"]),
    "printsmall": (["HOME PRICE PASS {lang} {size} reduction=2 cents=1860 visits=1 reload=2",
        "BALANCE PASS {lang} 2026-07-11 {size}"],["00-ground","01-vote","02-pending","03-letter","03a-archive","04-buy"]),
    "printcard": (["HOME PRICE PASS {lang} {size} reduction=2 cents=1674 visits=1 reload=2",
        "BALANCE PASS {lang} 2026-07-11 {size}"],["00-ground","01-vote","02-pending","03-letter","03a-archive","04-buy"]),
    "printlarge": (["HOME PRICE PASS {lang} {size} reduction=6 cents=2046 visits=1 reload=2",
        "BALANCE PASS {lang} 2026-07-11 {size}"],["00-ground","01-vote","02-pending","03-letter","03a-archive","04-buy"]),
    "levelguest": (["PLATFORM PASS {lang} {size} group=0 private=1 guests=4 reload=3",
        "BALANCE PASS {lang} 2026-09-14 {size}"],["01-offer","02-held","03-group","04-reload","05-scan","06-chart"]),
    "levelparty": (["PLATFORM PASS {lang} {size} group=1 private=1 guests=4 reload=3",
        "BALANCE PASS {lang} 2026-09-14 {size}"],["01-offer","02-held","03-group","04-reload","05-scan","06-chart"]),
    "skydry": (["CONDITIONS PASS {lang} {size} sky=Clear score=3-1 source=1",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-record","02-display","03-break","04-lamps","05-source"]),
    "skycoat": (["CONDITIONS PASS {lang} {size} sky=Cloud score=3-1 source=1",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-record","02-display","03-break","04-lamps","05-source"]),
    "skywet": (["CONDITIONS PASS {lang} {size} sky=Rain score=3-1 source=1",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-record","02-display","03-break","04-lamps","05-source"]),
    "backdry": (["GROUND RETURN PASS {lang} {size} score=3-1/3-4 response=8/6 reload=1",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-july","02-win","03-forecast","04-august","05-reaction","06-original"]),
    "backwet": (["GROUND RETURN PASS {lang} {size} score=3-1/0-0 response=8/3 reload=1",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-july","02-win","03-forecast","04-august","05-reaction","06-original"]),
    "welcomegate": (["WELCOME PASS {lang} {size} served=1 group=2 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-held","03-choice","04-outcome","05-stamp"]),
    "giveup": (["WELCOME PASS {lang} {size} served=0 group=3 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-held","03-choice","04-outcome","05-stamp"]),
    "kiosk": (["INTERVAL PASS {lang} {size} volunteer=0 met=1 group=3 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp"]),
    "kioskhelp": (["INTERVAL PASS {lang} {size} volunteer=1 met=1 group=2 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp"]),
    "kioskphoto": (["INTERVAL PASS {lang} {size} volunteer=0 met=0 group=2 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp"]),
    "mypulse": (["PERSONAL STAND PASS {lang} {size} volunteer=0 met=1 reviews=2",
        "PERSONAL AUDIO PASS {lang} song=Pulse pause=1 resume=1 escape=1",
        "INTERVAL PASS {lang} {size} volunteer=0 met=1 group=3 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-entrance","07-interval"]),
    "myecho": (["PERSONAL STAND PASS {lang} {size} volunteer=0 met=1 reviews=2",
        "PERSONAL AUDIO PASS {lang} song=Echo pause=1 resume=1 escape=1",
        "INTERVAL PASS {lang} {size} volunteer=0 met=1 group=3 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-entrance","07-interval"]),
    "myquiet": (["PERSONAL STAND PASS {lang} {size} volunteer=0 met=1 reviews=2",
        "PERSONAL AUDIO PASS {lang} song=none pause=1 resume=1 escape=1",
        "INTERVAL PASS {lang} {size} volunteer=0 met=1 group=3 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-entrance","07-interval"]),
    "publicrow": (["SECTOR PASS {lang} {size} sector=Public released=0 entries=3",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-issued","02-history","03-entrance","04-play"]),
    "levelrow": (["SECTOR PASS {lang} {size} sector=Level released=0 entries=3",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-issued","02-history","03-entrance","04-play"]),
    "highrow": (["SECTOR PASS {lang} {size} sector=Gallery released=0 entries=3",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-issued","02-history","03-entrance","04-play"]),
    "freerow": (["SECTOR PASS {lang} {size} sector=Level released=1 entries=3",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-issued","02-history","03-entrance","04-play"]),
    "mystand": (["PERSONAL STAND PASS {lang} {size} volunteer=0 met=1 reviews=2",
        "INTERVAL PASS {lang} {size} volunteer=0 met=1 group=3 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-entrance","07-interval"]),
    "myduty": (["PERSONAL STAND PASS {lang} {size} volunteer=1 met=1 reviews=2",
        "INTERVAL PASS {lang} {size} volunteer=1 met=1 group=2 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-entrance","07-interval"]),
    "mygallery": (["PERSONAL STAND PASS {lang} {size} volunteer=0 met=0 reviews=2",
        "INTERVAL PASS {lang} {size} volunteer=0 met=0 group=2 reload=2",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-entrance","07-interval"]),
    "mypage": (["INTERVAL PASS {lang} {size} volunteer=0 met=1 group=3 reload=2",
        "MEMORY SOURCE PASS {lang} {size} kind=Interval stamp=1 reload=3",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-moment","07-page","08-source"]),
    "dutyfile": (["INTERVAL PASS {lang} {size} volunteer=1 met=1 group=2 reload=2",
        "MEMORY SOURCE PASS {lang} {size} kind=Welcome stamp=1 reload=3",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-moment","07-page","08-source"]),
    "showfile": (["INTERVAL PASS {lang} {size} volunteer=0 met=0 group=2 reload=2",
        "MEMORY SOURCE PASS {lang} {size} kind=Display stamp=1 reload=3",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-terms","02-booked","03-outcome","04-history","05-stamp","06-moment","07-page","08-source"]),
    "mend": (["MEND PASS {lang} {size} hours=1 repairs=1 stock=0 reload=3"],
        ["01-proof","02-delivery","03-owner","04-paid","05-packed","06-worn","07-passport","08-counter",
         "09-repair","10-mended","11-condition"]),
    "benchrun": (["BENCH PASS {lang} {size} rate=2 paid=87 delivered=2 returned=52 kept=35 reload=2"],
        ["01-standard","02-finish","03-approved","04-delivery","05-stop","06-reloaded","07-credit"]),
    "holdpay": (["DEPOSIT PASS {lang} {size} initial=19 balance=65 delivered=1 refund=65 kept=19 reload=3"],
        ["01-terms","02-deposit","03-hq","03-pending","04-balance","05-stock","06-reloaded","07-credit","08-payment"]),
    "holdend": (["DEPOSIT PASS {lang} {size} initial=19 balance=0 delivered=0 refund=13 kept=6 reload=2"],
        ["01-terms","02-deposit","03-hq","03-pending","04-balance","05-stock","06-reloaded","07-credit","08-payment"]),
    "replacement": (["REPLACEMENT PASS {lang} {size} made=19 deposit=19 refund=13 sale=13 original=1 worn=1 reload=3"],
        ["01-proof","01a-replacement","01b-deadline","01c-credit","02-delivery","03-owner","04-paid","05-packed","06-worn","07-passport","08-counter"]),
    "cuts": (["CUTS PASS {lang} {size} copies=3 revisions=2 paid=54 booked=1 raised=1 reload=2"],
        ["01-original","02-copy","03-revision","04-unlinked","05-forecast","06-raised","07-reloaded"]),
    "longflag": (["LONG FLAG PASS {lang} {size} made=12 home=1 away=1 condition=78 reload=2"],
        ["01-flag","02-forecast","03-home","04-rail","05-away","06-reloaded"]),
    "switchflag": (["FLAG SHIFT PASS {lang} {size} layout=coordinated-flags holders=2 painted=1/0/1 wear=8 reload=2"],
        ["01-order","02-record","03-entrance","04-display","05-play"]),
    "stripeflag": (["FLAG SHIFT PASS {lang} {size} layout=card-stripes holders=2 painted=1/0/1 wear=8 reload=2"],
        ["01-order","02-record","03-entrance","04-display","05-play"]),
    "flags": (["FLAGS PASS {lang} {size} made=12 home=1 away=1 condition=78 reload=2"],
        ["01-flag","02-forecast","03-home","04-rail","05-away","06-reloaded"]),
    "worn": (["SCARF PASS {lang} {size} made=19 sale=13 ticket=22 stock=0 worn=1 reload=2"],
        ["01-proof","02-delivery","03-owner","04-paid","05-packed","06-worn","07-passport","08-counter"]),
    "noted": (["WITHDRAWAL PASS {lang} {size} written=1 attended=3 deployed=0",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-withdrawn","02-archive","03-ground"]),
    "unwritten": (["WITHDRAWAL PASS {lang} {size} written=0 attended=3 deployed=0",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-withdrawn","02-archive","03-ground"]),
    "fewerhands": (["FOLLOW UP PASS {lang} {size} reason=Incomplete next=complete fee=60 reload=2",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-ground","02-reason","03-comparison","04-file","05-plan","06-show"]),
    "nobodyin": (["FOLLOW UP PASS {lang} {size} reason=NoHolders next=complete fee=60 reload=2",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-ground","02-reason","03-comparison","04-file","05-plan","06-show"]),
    "calledoff": (["FOLLOW UP PASS {lang} {size} reason=Cancelled next=complete fee=60 reload=2",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-ground","02-reason","03-comparison","04-file","05-plan","06-show"]),
    "clothback": (["FOLLOW UP PASS {lang} {size} reason=Programme next=complete fee=60 reload=2",
        "BALANCE PASS {lang} 2026-07-10 {size}"],["01-ground","02-reason","03-comparison","04-file","05-plan","06-show"]),
    "upperrail": (["HOME SECTION PASS {lang} {size} sector=gallery photo=1",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-stock","02-exchanged","03-both","04-entries","05-press","06-stamp"]),
    "lowerrail": (["HOME SECTION PASS {lang} {size} sector=level photo=0",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-stock","02-exchanged","03-both","04-entries","05-press","06-stamp"]),
    "sidebench": (["HOME SECTION PASS {lang} {size} sector=public photo=0",
        "BALANCE PASS {lang} 2026-07-05 {size}"],["01-stock","02-exchanged","03-both","04-entries","05-press","06-stamp"]),
    "lastname": (["REISSUE PASS {lang} {size} entered=6 both=0 reload=2",
        "BALANCE PASS {lang} 2026-07-20 {size}"],["01-list","02-reissued","03-arrival","04-file"]),
    "bothnames": (["REISSUE PASS {lang} {size} entered=7 both=1 reload=2",
        "BALANCE PASS {lang} 2026-07-20 {size}"],["01-list","02-reissued","03-arrival","04-file"]),
    "askone": (["GUEST MOTION PASS {lang} {size} requested=1 fee=3 inside=7 reload=2",
        "BALANCE PASS {lang} 2026-07-20 {size}"],["01-queue","02-vote","03-reply","04-archive","05-fee"]),
    "askboth": (["GUEST MOTION PASS {lang} {size} requested=2 fee=5 inside=6 reload=2",
        "BALANCE PASS {lang} 2026-07-20 {size}"],["01-queue","02-vote","03-reply","04-archive","05-fee"]),
    "zellijsum": (["ZELLIJ RETURN PASS {lang} {size} ties=2 games=4 rule=total reload=1","BALANCE PASS {lang} 2027-05-21 {size}"],["01-before","02-return","03-winner"]),
    "zellijaway": (["ZELLIJ RETURN PASS {lang} {size} ties=2 games=4 rule=away reload=1","BALANCE PASS {lang} 2029-05-25 {size}"],["01-before","02-return","03-winner"]),
    "zellijkicks": (["ZELLIJ RETURN PASS {lang} {size} ties=2 games=4 rule=kicks reload=1","BALANCE PASS {lang} 2028-05-26 {size}"],["01-before","02-return","03-winner"]),
    "twofares": (["VARZEA TRIP PASS {lang} {size} group=27.92 ticket=9.98 hours=4 reload=1",
        "BALANCE PASS {lang} 2026-09-15 {size}"],["01-terms","02-reload","03-after"]),
    "varzeareturn": (["VARZEA RETURN PASS {lang} {size} ties=2 games=4 rounds=38 reload=2",
        "BALANCE PASS {lang} 2026-11-21 {size}"],["01-before","02-return","03-winner","04-next"]),
    "ropewalk": (["CARMEL PASS {lang} {size} start=Tamar Naveh teams=30 games=422 member=1 reload=2"],NERETVA_IMAGES),
    "figs": (["CARMEL PASS {lang} {size} start=Dalia Daher teams=30 games=422 member=1 reload=2"],NERETVA_IMAGES),
    "olivegate": (["CARMEL PASS {lang} {size} start=Nour Salim teams=30 games=422 member=1 reload=2"],NERETVA_IMAGES),
    "eighth": (["CARMEL SPLIT PASS {lang} {size} draws=2 added=56 club=7 reload=1",
                    "BALANCE PASS {lang} 2027-04-01 {size}"],["01-before","02-after","03-ticket"]),
    "telaio": (["FILIGRANA PASS {lang} {size} start=Nadia Barbero teams=40 games=760 member=1 reload=2"],NERETVA_IMAGES),
    "navetta": (["FILIGRANA PASS {lang} {size} start=Martina Neri teams=40 games=760 member=1 reload=2"],NERETVA_IMAGES),
    "darsena": (["FILIGRANA PASS {lang} {size} start=Viola Mori teams=40 games=760 member=1 reload=2"],NERETVA_IMAGES),
    "italyfinal": (["FILIGRANA FINAL PASS {lang} {size} promoted=3 games=8 reload=1",
                    "BALANCE PASS {lang} 2027-05-24 {size}"],["01-before","02-return","03-winner"]),
    "lantern": (["VATRA PASS {lang} {size} start=Olena Horova teams=32 games=480 member=1 reload=2"],NERETVA_IMAGES),
    "archway": (["VATRA PASS {lang} {size} start=Marko Holub teams=32 games=480 member=1 reload=2"],NERETVA_IMAGES),
    "saturday": (["VATRA PASS {lang} {size} start=Larysa Bondar teams=32 games=480 member=1 reload=2"],NERETVA_IMAGES),
    "vatrareturn": (["VATRA RETURN PASS {lang} {size} ties=2 games=4 reload=1",
                    "BALANCE PASS {lang} 2027-05-27 {size}"],["01-before","02-return","03-winner"]),
    "kemer": (["TURNA PASS {lang} {size} start=Diyarbakır teams=38 games=686 member=1 reload=2"],NERETVA_IMAGES+["06a-bus"]),
    "sails": (["TURNA PASS {lang} {size} start=Trabzon teams=38 games=686 member=1 reload=2"],NERETVA_IMAGES+["06a-bus"]),
    "lakepost": (["TURNA PASS {lang} {size} start=Van teams=38 games=686 member=1 reload=2"],NERETVA_IMAGES+["06a-bus"]),
    "relations": (["STUDY PASS {lang} {size} isolated=true paid=true restored=true replay=true"],
                  ["01-list","02-map","03-price","04-resume","05-replay","05-source","06-corrupt","06-return"]),
    "studydecline": (["CAREER STUDY PASS join {lang} {size} resume and completion"],["01-candidate","02-declined"]),
    "handoff": (["STORY LINEAGE PASS {lang} {size} after=5 readers=3 stories=8 origin=1 reload=1",
                  "BALANCE PASS {lang} 2031-07-10 {size}"],["01-forecast","02-result","03-founding"]),
    "storybreak": (["STORY LINEAGE PASS {lang} {size} after=5 readers=2 stories=4 origin=1 reload=1",
                "BALANCE PASS {lang} 2031-07-10 {size}"],["01-forecast","02-result","03-founding"]),
    "playoffseat": (["PLAYOFF SEAT PASS {lang} {size} travelled=1 missed=3 paid=27.84 reload=1",
                     "TURNA FINAL PASS {lang} {size} promoted=4 games=5 reload=1",
                     "BALANCE PASS {lang} 2027-05-19 {size}"],["01-before","02-final","02a-seat","03-winner","04-stand"]),
    "turnafinal": (["TURNA FINAL PASS {lang} {size} promoted=4 games=5 reload=1",
                    "BALANCE PASS {lang} 2027-05-19 {size}"],["01-before","02-final","03-winner"]),
    "platanos": (["ISLAND PASS {lang} {size} start=Platanos teams=20 games=212 bus=4 member=1 reload=2"],NERETVA_IMAGES+["06a-bus"]),
    "keras": (["ISLAND PASS {lang} {size} start=Keras teams=20 games=212 bus=4 member=1 reload=2"],NERETVA_IMAGES+["06a-bus"]),
    "courts": (["ISLAND PASS {lang} {size} start=Two Tables teams=20 games=212 bus=4 member=1 reload=2"],NERETVA_IMAGES+["06a-bus"]),
    "typecase": (["RIVERS PASS {lang} {size} start=Shtypshkronja teams=14 games=192 member=1 reload=2"],NERETVA_IMAGES),
    "clockend": (["RIVERS PASS {lang} {size} start=Kulla teams=14 games=192 member=1 reload=2"],NERETVA_IMAGES),
    "snowrow": (["RIVERS PASS {lang} {size} start=Bora teams=14 games=192 member=1 reload=2"],NERETVA_IMAGES),
    "latepage": (["RIVERS PASS {lang} {size} start=Daktilografi teams=14 games=147 member=1 reload=2"],NERETVA_IMAGES),
    "courtyard": (["RIVERS PASS {lang} {size} start=Oborri teams=14 games=147 member=1 reload=2"],NERETVA_IMAGES),
    "oldloom": (["RIVERS PASS {lang} {size} start=Tezgjahu teams=14 games=147 member=1 reload=2"],NERETVA_IMAGES),
    "tramproof": (["LANGUAGE PASS {lang} {size} start=Beograd debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "fieldproof": (["LANGUAGE PASS {lang} {size} start=Pristina debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "twojars": (["GATE COLLECTION PASS {lang} {size} parcels=4 letters=1 drives=1 reload=2"],
                NERETVA_IMAGES[:5]+["06-letter","07-drive","08-receipt"]),
    "rivalry": (["GATE COLLECTION PASS {lang} {size} parcels=2 letters=1 drives=1 reload=2"],
                NERETVA_IMAGES[:5]+["06-letter","07-drive","08-receipt"]),
    "passing": (["PASSING PASS {lang} {size} fee=5 hours=2 group=65 readers=0 place=3 reload=4"],
        LANGUAGE_IMAGES+["10-private","13a-field","13b-receipt"]),
    "lasttram": (["LANGUAGE PASS {lang} {size} start=Le Carbone debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["12b-source"]),
    "bookstrip": (["LANGUAGE PASS {lang} {size} start=Les Deux Plumes debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["12b-source"]),
    "firstvisit": (["LANGUAGE PASS {lang} {size} start=Le Troisième Rang debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["12b-source"]),
    "backpage": (["LANGUAGE PASS {lang} {size} start=La Planche debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["12b-source"]),
    "nighttype": (["LANGUAGE PASS {lang} {size} start=Tipo Móvel debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["13b-alternative"]),
    "lastreturn": (["LANGUAGE PASS {lang} {size} start=Banco Comprido debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["13b-alternative"]),
    "twoscarves": (["LANGUAGE PASS {lang} {size} start=Margem de Lá debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["13b-alternative"]),
    "ramparrow": (["LANGUAGE PASS {lang} {size} start=Mãos na Grade debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["13b-alternative"]),
    "calls": (["LANGUAGE PASS {lang} {size} start=Spare Key debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["10-private"]),
    "cupwindow": (["LANGUAGE PASS {lang} {size} start=Gate of Figs debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["10-private"]),
    "ballotback": (["LANGUAGE PASS {lang} {size} start=The Blue Bench debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["10-private"]),
    "tinmoney": (["LANGUAGE PASS {lang} {size} start=Banco Otto debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "sixes": (["LANGUAGE PASS {lang} {size} start=Filo Comune debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "docklist": (["LANGUAGE PASS {lang} {size} start=Libro di Bordo debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "riverrig": (["LANGUAGE PASS {lang} {size} start=Riga Blu debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "twotowns": (["LANGUAGE PASS {lang} {size} start=Дві адреси debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "sparekey": (["LANGUAGE PASS {lang} {size} start=Лиштва debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "kitloan": (["VATRA KIT PASS {lang} {size} fee=3 group=125 pairs=2 place=3 reload=3"],
                NERETVA_IMAGES+["09-offer","10-drive","11-cup","12-sizes","13-loan"]),
    "oddboots": (["LANGUAGE PASS {lang} {size} start=Після дзвінка debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "songbook": (["LANGUAGE PASS {lang} {size} start=İki Defter debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["06a-bus"]),
    "scarfdates": (["LANGUAGE PASS {lang} {size} start=Üç Halat debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["06a-bus"]),
    "lakemail": (["LANGUAGE PASS {lang} {size} start=Göl Postası debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["06a-bus"]),
    "stoa": (["LANGUAGE PASS {lang} {size} start=Platanos debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["06a-bus"]),
    "roloi": (["LANGUAGE PASS {lang} {size} start=Keras debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["06a-bus"]),
    "timekeeper": (["CITY PRINT PASS {lang} {size} start=Two Tables private=1 debit=7 cup=2 performance=9 reload=3"],CITY_PRINT_IMAGES+["06a-bus"]),
    "twotables": (["LANGUAGE PASS {lang} {size} start=Two Tables debit=5 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES+["06a-bus"]),
    "postproof": (["LANGUAGE PASS {lang} {size} start=Tirana debit=2 originals=2 readers=2 reload=3"],LANGUAGE_IMAGES),
    "gantry": (["CHANNEL PASS {lang} {size} start=Riveters teams=16 games=210 member=1 reload=2"],NERETVA_IMAGES),
    "loom": (["CHANNEL PASS {lang} {size} start=Loom teams=16 games=210 member=1 reload=2"],NERETVA_IMAGES),
    "buoy": (["CHANNEL PASS {lang} {size} start=Buoy teams=16 games=210 member=1 reload=2"],NERETVA_IMAGES),
    "linen": (["CHANNEL PASS {lang} {size} start=Shuttle teams=16 games=210 member=1 reload=2"],NERETVA_IMAGES),
    "hookend": (["CHANNEL PASS {lang} {size} start=Rivet teams=16 games=210 member=1 reload=2"],NERETVA_IMAGES),
    "foldroad": (["CHANNEL PASS {lang} {size} start=Fold teams=16 games=210 member=1 reload=2"],NERETVA_IMAGES),
    "ballcard": (["PARALLEL PASS {lang} {size} start=Volta texts=2 debit=2 readers=2 reload=4"],PARALLEL_IMAGES),
    "folds": (["PARALLEL PASS {lang} {size} start=Itsasargi texts=2 debit=2 readers=2 reload=4"],PARALLEL_IMAGES),
    "carnet": (["IBAI BOOK PASS {lang} {size} start=Volta language=2 culture=2 flags=3 decision=1 reload=3"],NERETVA_IMAGES+["06a-sheet","06b-crossing","09-languages","10-marks","11-private"]),
    "derbyends": (["IBAI BOOK PASS {lang} {size} start=Itsasargi language=2 culture=2 flags=3 decision=1 reload=3"],NERETVA_IMAGES+["06a-sheet","06b-crossing","09-languages","10-marks","11-private"]),
    "volta": (["IBAI PASS {lang} {size} start=Volta teams=16 games=144 route=Girona member=1 reload=2"],NERETVA_IMAGES),
    "corda": (["IBAI PASS {lang} {size} start=Moll teams=16 games=144 route=Girona member=1 reload=2"],NERETVA_IMAGES),
    "itsasargi": (["IBAI PASS {lang} {size} start=Itsasargi teams=16 games=144 route=Girona member=1 reload=2"],NERETVA_IMAGES),
    "olatu": (["IBAI PASS {lang} {size} start=Olatu teams=16 games=144 route=Girona member=1 reload=2"],NERETVA_IMAGES),
    "luk": (["NERETVA PASS {lang} {size} start=Luk teams=14 games=192 route=Zenica member=1 reload=2"],NERETVA_IMAGES),
    "svjetlo": (["NERETVA PASS {lang} {size} start=Svjetlo teams=14 games=192 route=Zenica member=1 reload=2"],NERETVA_IMAGES),
    "kristal": (["NERETVA PASS {lang} {size} start=Kristal teams=14 games=192 route=Zenica member=1 reload=2"],NERETVA_IMAGES),
    "minsk": (["BEREZINA PASS {lang} {size} start=Minsk teams=12 games=68 route=Brest member=1 reload=2"],
              ["01-register","02-choice","03-launch","04-headquarters","05-reloaded","06-atlas","07-career","08-local"]),
    "slutsk": (["BEREZINA PASS {lang} {size} start=Slutsk teams=12 games=68 route=Brest member=1 reload=2"],
               ["01-register","02-choice","03-launch","04-headquarters","05-reloaded","06-atlas","07-career","08-local"]),
    "venuefirst": (["MATCHBOOK PASS {lang} {size} report=14828 city=709717 venue=702550 fee=12 hours=3 double=blocked reload=2"],
                   ["01-birth","02-address","03-filed","04-reverse","05-reload","06-public"]),
    "venueback": (["MATCHBOOK PASS {lang} {size} report=14941 city=702658 venue=703448 fee=12 hours=3 double=blocked reload=2"],
                  ["01-birth","02-address","03-filed","04-reverse","05-reload","06-public"]),
    "tenmore": (["SECTION PASS {lang} {size} terrace-lana pools=1 games=48 club=10 reload=1",
                 "BALANCE PASS {lang} 2027-03-12 {size}"], ["01-race","02-section"]),
    "ninemore": (["SECTION PASS {lang} {size} terrace-lana pools=1 games=48 club=9 reload=1",
                  "BALANCE PASS {lang} 2027-03-12 {size}"], ["01-race","02-section"]),
    "sixth": (["SECTION PASS {lang} {size} terrace-firth pools=1 games=30 club=5 reload=1",
               "BALANCE PASS {lang} 2027-04-09 {size}"], ["01-race","02-section"]),
    "seventh": (["SECTION PASS {lang} {size} terrace-lough pools=2 games=30 club=5 reload=1",
                 "BALANCE PASS {lang} 2028-03-24 {size}"], ["01-race","02-section"]),
    "duesmove": (["CIRCUIT DUES PASS {lang} {size} stayed=false years=3 old=1 pause=1 paid=0 reload=1",
                  "BALANCE PASS {lang} 2029-06-30 {size}"], ["01-forecast","02-receipt"]),
    "dueslink": (["CIRCUIT DUES PASS {lang} {size} stayed=true years=3 old=1 pause=1 paid=0 reload=1",
                  "BALANCE PASS {lang} 2029-06-30 {size}"], ["01-forecast","02-receipt"]),
    "grantride": (["MATCH GRANT PASS {lang} {size} away=true cost=106.2 moved=60 receipts=1 reload=1",
                  "BALANCE PASS {lang} 2026-07-24 {size}"], ["01-before","02-claim","03-settled","04-receipt"]),
    "grantcloth": (["MATCH GRANT PASS {lang} {size} away=false cost=73.6 moved=60 receipts=1 reload=1",
                  "BALANCE PASS {lang} 2026-07-10 {size}"], ["01-before","02-claim","03-settled","04-receipt"]),
    "duesheld": (["RESERVE PASS {lang} {size} spend=false private=0 combined=0 pause=1 reload=1",
                  "BALANCE PASS {lang} 2028-09-30 {size}"], ["01-household","02-budget","03-reload"]),
    "duespaid": (["RESERVE PASS {lang} {size} spend=true private=1 combined=1 pause=0 reload=1",
                  "BALANCE PASS {lang} 2028-09-30 {size}"], ["01-household","02-budget","03-reload"]),
    "newtown": (["RESIDENCE PASS {lang} {size} moves=2 fare=50"],
                ["01-town","02-offer","03-receipt","04-debit","05-capital","06-family","07-back"]),
    "staying": (["RESIDENCE PASS {lang} {size} moves=0 fare=0"],
                ["01-town","02-offer","03-stay"]),
    "shelfspace": (["SHELF PASS {lang} {size} stock=3/36 first=216 second=18 archived=1 reload=2"],
        ["01-full","02-reload","03-archived","04-shelf"]),
    "tworolls": (["CREW PASS {lang} {size} width=6 raised=1 rolled=1 assigned=2 reload=1"],
        ["01-first","02-advice","03-forecast","04-match","05-reloaded"]),
    "twoshort": (["CREW PASS {lang} {size} width=3 raised=2 rolled=0 assigned=2 reload=1"],
        ["01-first","02-advice","03-forecast","04-match","05-reloaded"]),
    "standcover": (["RELIEF PASS {lang} {size} cover=true away=2 appearances=1"],
        ["01-paid","02-short","03-volunteer","03a-ticket","04-options","05-review","06-back"]),
    "standrest": (["RELIEF PASS {lang} {size} cover=false away=1 appearances=0"],
        ["01-paid","02-short","03-volunteer","03a-ticket","04-options","05-review","06-back"]),
    "reliefdrive": (["DEBATE PASS {lang} {size} reply=Drive result=Distributed"],
        ["00-request","01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "arrears": (["DEBATE PASS {lang} {size} reply=Sport result=Refused"],
        ["00-request","01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "playcup": (["DEBATE PASS {lang} {size} reply=Sport result=Played"],
        ["01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "byline": (["DEBATE PASS {lang} {size} reply=Accept result=JointReport"],
        ["01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "mediated": (["DEBATE PASS {lang} {size} reply=Mediate result=Reconciled"],
        ["01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "bytalk": (["DEBATE PASS {lang} {size} reply=Discuss result=Discuss"],
        ["01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "bywait": (["DEBATE PASS {lang} {size} reply=Postpone result=Withdraw"],
        ["01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "bydecline": (["DEBATE PASS {lang} {size} reply=Decline result=Decline"],
        ["01-invite","02-choice","03-reply","04-result","05-minutes"]),
    "brief": (["NOTICES PASS {lang} {size} apply cancel reopen restore",
                "PANTRY PASS {lang} {size} supplied=false health=95 debit=19"],
              ["00-drive","01-terms","02-fund","04-household","05-result","05a-setting","05b-brief"]),
    "pantry": (["PANTRY PASS {lang} {size} supplied=true health=100 debit=19"],
                ["00-drive","01-terms","02-fund","03-order","04-household","05-result","06-receipt"]),
    "pantryhold": (["PANTRY PASS {lang} {size} supplied=false health=95 debit=19"],
                ["00-drive","01-terms","02-fund","04-household","05-result"]),
    "printteach": (["PRINT EDITION PASS {lang} {size} open=true people=4"],
                ["01-start","02-offer","03-first","04-work","05-choice","06-letter","07-editor","08-credit","09-programme","10-return"]),
    "printlocal": (["PRINT EDITION PASS {lang} {size} open=false people=3"],
                ["01-start","02-offer","03-first","04-work","05-choice","06-letter","07-editor","08-local"]),
    "printstay": (["PRINT GUEST PASS {lang} {size} nights=2 settled=true"],
                ["01-start","02-offer","03-first","04-work","05-choice","06-letter"]),
    "printreturn": (["PRINT GUEST PASS {lang} {size} nights=1 settled=false"],
                ["01-start","02-offer","03-first","04-work","05-choice","06-letter"]),
    "posting": (["DEPOT PASS {lang} {size} moves=2 residents=3"],
                ["01-crew","03-shifts","03b-roll","04-outward","05-return","06-homeward","07-register"]),
    "shuttle": (["DEPOT PASS {lang} {size} moves=0 residents=3"],
                ["01-crew","02-coach","03-shifts","03b-roll","05-return","07-register"]),
    "familyroots": (["CLUB ORIGIN PASS {lang} {size} reason=2 stamps=2 at-home=1"],
                    ROOT_IMAGES+["05-provenance","06-stamp"]),
    "hometown": (["CLUB ORIGIN PASS {lang} {size} reason=0 stamps=1 at-home=1"], ROOT_IMAGES+["06-stamp"]),
    "bychoice": (["CLUB ORIGIN PASS {lang} {size} reason=1 stamps=1 at-home=1"], ROOT_IMAGES+["06-stamp"]),
    "compare": (["CLUB TALK PASS {lang} {size} declined=false entries=2 private=true"],
                CLUB_IMAGES[:4]+["06-reply","07-meeting","08-record"]),
    "decline": (["CLUB TALK PASS {lang} {size} declined=true entries=1 private=true"],
                CLUB_IMAGES[:4]+["06-reply","08-record"]),
    "otherclub": (["SECOND CLUB PASS {lang} {size} stamps=3 debit=75 refund=0 diary=2"], CLUB_IMAGES),
    "otherreturn": (["SECOND CLUB PASS {lang} {size} stamps=2 debit=75 refund=60 diary=2"],
                    CLUB_IMAGES[:3]+["04-return"]+CLUB_IMAGES[3:]),
    "port": (["PORT PASS {lang} {size} seat=true stages=3 days_saved=1 orders=2 reload=1", "MANDATE PASS {lang} {size} neutral=false majority=3/4 paid=1 reload=1"], MANDATE_IMAGES + PORT_IMAGES),
    "portlocal": (["PORT PASS {lang} {size} seat=false stages=3 days_saved=1 orders=2 reload=1", "MANDATE PASS {lang} {size} neutral=true majority=3/4 paid=1 reload=1"], MANDATE_IMAGES + PORT_IMAGES),
    "repeat": (["REPEAT PASS {lang} {size} holders=4 declined=1 editions=1 orders=2 reload=1", "MANDATE PASS {lang} {size} neutral=false majority=3/4 paid=1 reload=1"], MANDATE_IMAGES + ["08-carried","09-previous","10-declined","11-receipt"]),
    "amend": (["AMENDMENT PASS {lang} {size} abstain=1 private=2 declined=1 paid=1 reload=1", "MANDATE PASS {lang} {size} neutral=false majority=3/4 paid=1 reload=1"], MANDATE_IMAGES + ["01b-wait","01d-conviction","01e-members","04b-rejected"]),
    "neutral": (["MANDATE PASS {lang} {size} neutral=true majority=3/4 paid=1 reload=1"], MANDATE_IMAGES),
    "appeal": (["MANDATE PASS {lang} {size} neutral=false majority=3/4 paid=1 reload=1"], MANDATE_IMAGES),
    "signedvote": (["MOTIF VOTE PASS {lang} {size} disputed=1 charter=true paid=1 reload=1"], BALLOT_IMAGES),
    "signednote": (["MOTIF VOTE PASS {lang} {size} disputed=1 charter=false paid=1 reload=1"], BALLOT_IMAGES),
    "shirts": ([SHIRT_RECEIPTS], SHIRT_IMAGES),
    "resale": (["RESALE PASS {lang} {size} visits=1 sales=1 credit=4.0 prior=linked", SHIRT_RECEIPTS],
               SHIRT_IMAGES+["09-offer","10-title","11-credit"]),
    "typeface": (["FONT PASS {size} {lang} samples=4 v82 draft=PTSerif paid=r1 archive=PTSerif"],
                 ["01-missing","02-faces","03-proof","04-deployed","05-edition"]),
    "plate": (["GROUND HERITAGE PASS {lang} {size} acquired dues=20.0 handover=2026-08-08"],
              END_IMAGES+["05-plate","05b-deed","05c-exhibit"]),
    "gate": (["GROUND HERITAGE PASS {lang} {size} refused dues=20.0 handover=2026-08-08"], END_IMAGES),
    "honour": (["TWO COASTS PASS {lang} {size} honoured=true 78+200 two present, notice, archive and reload"],
               COAST_IMAGES+["03-right"]),
    "singleprint": (["DERBY PASS {lang} {size} away=1 signed=1 reload=1",
                    "BALANCE PASS {lang} 2026-11-20 {size}"],["01-before","02-after"]),
    "stoaissue": (["CITY PRINT PASS {lang} {size} start=Stoa17 debit=6 authors=2 reload=3"],
                  NERETVA_IMAGES+["06a-bus","12-table","13-copy","14-planning"]),
    "homeprint": (["DERBY PASS {lang} {size} away=0 signed=2 reload=1",
                    "BALANCE PASS {lang} 2026-11-20 {size}"],["01-before","02-after"]),
    "roadprint": (["DERBY PASS {lang} {size} away=1 signed=2 reload=1",
                    "BALANCE PASS {lang} 2026-11-20 {size}"],["01-before","02-after"]),
    "blankprint": (["DERBY PASS {lang} {size} away=0 signed=0 reload=1",
                    "BALANCE PASS {lang} 2026-11-20 {size}"],["01-before","02-after"]),
    "roadletter": (["AWAY CREDIT PASS {lang} {size} away=3 requests=1 exchanges=3",
                  "BALANCE PASS {lang} 2026-10-18 {size}"], ["01-voice","02-receipt"]),
    "wholeletter": (["AWAY CREDIT PASS {lang} {size} away=4 requests=0 exchanges=3",
                  "BALANCE PASS {lang} 2026-10-18 {size}"], ["01-voice","02-receipt"]),
    "network": (["POST NETWORK PASS {lang} {size} years=5 direct=1 private=0 reload=1",
                  "BALANCE PASS {lang} 2031-07-31 {size}"], ["01-news","02-reply"]),
    "letters": (["LETTERS PASS {lang} {size} nights=4 trips=0 credits=2 reload=2"],
               ["01-start","02-opening","03-letter","04-booked","05-read","06-shared","07-friends","08-contacts"]),
    "reopen": (["TWO COASTS PASS {lang} {size} honoured=false 78+200 two present, notice, archive and reload"],
               COAST_IMAGES+["06-reopening"]),
    "roomstudy": (["READING ROOM PASS {lang} {size} use=true survey=8 works=42 decision=2027-07-01"], ROOM_IMAGES+["11-used"]),
    "roombare": (["READING ROOM PASS {lang} {size} use=false survey=8 works=42 decision=2027-07-01"], ROOM_IMAGES),
    "share": (["TRUST PASS {lang} {size} refund=false 35+15, archive and reload"], TRUST_IMAGES),
    "repay": (["TRUST PASS {lang} {size} refund=true 35+15, archive and reload"], TRUST_IMAGES+["08-refund"]),
    "nobid": (["TRUST PASS {lang} {size} declined, no charge, reload"], ["01-desk","02-guarantee","03-reject"]),
    "civic": (["CIVIC PASS {lang} {size} independently dated reviews, two admitted and reload"],
              ["01-start","02-opening","03-neighbour","04-hearing","05-visit","06-october","07-archive"]),
    "sandbox": (["LOCAL WORLD PASS {lang} {size} countries=2 user_clubs=8 fixtures=36 protected=1"],
                ["01-local", "02-invalid", "03-checked", "04-hq", "05-slot", "06-world", "07-opponent"]),
    "localportrait": (["LOCAL PORTRAIT PASS {lang} {size} initials P-267 reload restored"],
                      ["01-chosen", "02-return"]),
    "motifinks": (["MOTIF INKS PASS {lang} {size}"], ["01-register","02-ink-guard"]),
    "symbols": (["SYMBOLS PASS {lang} {size} dated country, union, regional artwork, private covers and reload"],
                ["01-register", "02-workshop", "03-personal", "04-yearbook"]),
    "symboloptions": (["SYMBOL OPTIONS PASS {lang} {size} official=1 union=1 historic=1 cancel=1 immutable=1 covers=2 reload=1"],
                      ["01-preference", "02-country", "03-association", "04-history", "05-original", "06-notebook", "07-yearbook"]),
    "artcredit": ([ART, "ART AWARDS PASS {size} {lang} brief=f5d8c4470b7ef11e35a76973411af36a quality=44"],
                  ["06-credit", "07-played", "08-credit", "09-original", "10-closed"]),
    "cupcredit": (["CUP CREDIT PASS {lang} {size} place=4 semifinal-only=1", COURT],
                  ["08-semifinal", "10-table", "11-yearbook", "12-source"]),
    "favourites": (["SPORTING FAVOURITES PASS {lang} {size} chosen player, dated note, yearbook, two reloads, withdrawal", COURT],
                   ["10-table", "12-sports-book", "13-annual", "14-memory"]),
    "yearsale": ([ART, "JOINT COVER PASS {lang} {size} gross=24 partner=6 owner=18",
                  "PORTFOLIO PASS {lang} {size} sale=1 revision=1 public=1 reload=1 hidden=1",
                  "YEAR SALES PASS {lang} {size} sold=8 issues=1 joint=8 receipt=1 private=1"],
                 ["06-credit","07-played","08-quote","09-share","10-ledger","11-listed","12-credited","13-display","14-year","15-units"]),
    "portfolio": ([ART, "JOINT COVER PASS {lang} {size} gross=24 partner=6 owner=18",
                   "PORTFOLIO PASS {lang} {size} sale=1 revision=1 public=1 reload=1 hidden=1"],
                  ["06-credit","07-played","08-quote","09-share","10-ledger","11-listed","12-credited","13-display"]),
    "jointcover": ([ART, "JOINT COVER PASS {lang} {size} gross=24 partner=6 owner=18"],
                   ["06-credit", "07-played", "08-quote", "09-share", "10-ledger"]),
    "society": (["SOCIETY PASS {lang} {size} hockey, football excluded, basketball, two receipts and reload"],
                ["01-football-or-hockey", "02-football-locked", "03-gate", "04-basketball"]),
    "sectionfriend": (["SECTION JOURNAL PASS {lang} {size} visits=2 entries=6 source=returned purchase=linked",
                       "SECTION CONTACT PASS {lang} {size} visits=2 conversation=2h shift=3h"],
                      ["01-other-stand", "02-exchange", "03-shift", "04-filed", "05-year", "06-journal", "07-proof"]),
    "bookspay": (["ARCHIVE LOAN PASS {size} {lang} route=make-facsimile learned=1 cost=70 owner=1 reload=3",
                   "READING DUES PASS {size} {lang} opening=540 final=510 months=2 resumed=1 reload=4",
                   "BALANCE PASS {lang} 2051-08-14 {size}"],
                  ["00-reserve","01-invitation","02-admission","03-choice","04-diary","05-result","06-record","07-forecast","08-reopened","09-entry"]),
    "bookskeep": (["ARCHIVE LOAN PASS {size} {lang} route=make-facsimile learned=1 cost=70 owner=1 reload=3",
                   "READING DUES PASS {size} {lang} opening=552 final=482 months=2 resumed=0 reload=4",
                   "BALANCE PASS {lang} 2051-08-14 {size}"],
                  ["00-reserve","01-invitation","02-admission","03-choice","04-diary","05-result","06-record","07-forecast","08-reopened"]),
    "loancopy": (["ARCHIVE LOAN PASS {size} {lang} route=make-facsimile learned=1 cost=70 owner=1 reload=3",
                  "BALANCE PASS {lang} 2051-08-14 {size}"],
                 ["01-invitation","02-admission","03-choice","04-diary","05-result","06-record"]),
    "loanoral": (["ARCHIVE LOAN PASS {size} {lang} route=oral-apprenticeship learned=1 cost=35 owner=1 reload=3",
                  "BALANCE PASS {lang} 2051-08-14 {size}"],
                 ["01-invitation","02-admission","03-choice","04-diary","05-result","06-record"]),
    "loanleave": (["ARCHIVE LOAN PASS {size} {lang} route=keep-filed learned=0 cost=35 owner=1 reload=3",
                   "BALANCE PASS {lang} 2051-08-14 {size}"],
                  ["01-invitation","02-admission","03-choice","04-diary","05-result","06-record"]),
    "century": (["PUBLIC YEARS PASS {lang} {size} years=100 results=600 retained=6 pages=2 source=1",
                 "BALANCE PASS {lang} 2126-07-01 {size}"],
                ["01-century","02-year","03-earliest","04-source"]),
    "endphoto": (["PHOTOGRAPH PASS {size} {lang} close=false shared=true question=false reload=2 source=1"],
               ["01-opening","02-wide","02-detail","02-private","02-passport","02-pitch","03-draft","04-reply","05-public","06-proof"]),
    "patternphoto": (["PHOTOGRAPH PASS {size} {lang} close=true shared=true question=true reload=2 source=1"],
               ["01-opening","02-wide","02-detail","02-private","02-passport","02-pitch","03-draft","04-reply","05-public","06-proof"]),
    "albumonly": (["PHOTOGRAPH PASS {size} {lang} close=false shared=false question=true reload=2 source=1"],
               ["01-opening","02-wide","02-detail","02-private","02-passport","02-pitch","03-draft","04-reply","05-public","06-proof"]),
    "milllocal": (["INTERRUPTED CUP PASS {size} {lang} paid=true delay=21 places=2 results=2 reload=2 source=1",
                   "MILLHAVEN PASS {size} {lang} local=true nights=2 cost=70 readers=2 founders=3 remitted=6 reload=4"],
                  ["01-start","02-suspension","03-terms","04-programme","05-archive","06-settled","07-result",
                   "08-reading","09-library","10-song","11-vote","12-branch","13-charter","14-group"]),
    "millparent": (["INTERRUPTED CUP PASS {size} {lang} paid=true delay=21 places=2 results=2 reload=2 source=1",
                    "MILLHAVEN PASS {size} {lang} local=false nights=2 cost=70 readers=2 founders=3 remitted=15 reload=4"],
                   ["01-start","02-suspension","03-terms","04-programme","05-archive","06-settled","07-result",
                    "08-reading","09-library","10-song","11-vote","12-branch","13-charter","14-group"]),
    "cuprestore": (["INTERRUPTED CUP PASS {size} {lang} paid=true delay=21 places=2 results=2 reload=2 source=1",
                    "RETURN CUP PASS {size} {lang} npc=false held=false cost=45 seasons=2 resident=1 reload=2"],
                    ["01-start","02-suspension","03-terms","04-programme","05-archive","06-settled","07-result",
                     "08-hearing","09-decision","10-return","11-release"]),
    "cupcouncil": (["INTERRUPTED CUP PASS {size} {lang} paid=true delay=21 places=2 results=2 reload=2 source=1",
                    "RETURN CUP PASS {size} {lang} npc=true held=false cost=45 seasons=2 resident=1 reload=2"],
                    ["01-start","02-suspension","03-terms","04-programme","05-archive","06-settled","07-result",
                     "08-hearing","09-decision","10-return","11-release"]),
    "cuphold": (["INTERRUPTED CUP PASS {size} {lang} paid=true delay=21 places=2 results=2 reload=2 source=1",
                 "RETURN CUP PASS {size} {lang} npc=false held=true cost=0 seasons=1 resident=1 reload=2"],
                ["01-start","02-suspension","03-terms","04-programme","05-archive","06-settled","07-result",
                 "08-hearing","09-decision","10-return"]),
    "cupshare": (["INTERRUPTED CUP PASS {size} {lang} paid=true delay=21 places=2 results=2 reload=2 source=1"],
                 ["01-start","02-suspension","03-terms","04-programme","05-archive","06-settled","07-result"]),
    "cupwait": (["INTERRUPTED CUP PASS {size} {lang} paid=false delay=56 places=1 results=2 reload=2 source=1"],
                 ["01-start","02-suspension","03-terms","04-programme","05-archive","06-settled","07-result"]),
    "sidehome": (["NATIONAL CHOICE PASS {size} {lang} side=home group=2 stamps=1 reload=2 club=1"],
                 ["01-sides","02-signed","03-profile","04-record"]),
    "sideaway": (["NATIONAL CHOICE PASS {size} {lang} side=away group=1 stamps=1 reload=2 club=1"],
                 ["01-sides","02-signed","03-profile","04-record","05-ticket"]),
    "sideneutral": (["NATIONAL CHOICE PASS {size} {lang} side=neutral group=1 stamps=0 reload=2 club=1"],
                 ["01-sides","02-signed","03-profile","04-record"]),
    "changeend": (["FIELD LEASE PASS {size} {lang} paid=false visitors=2 gap=20 reload=2 receipt=1",
                  "PORT CLUBS PASS {size} {lang} first=dockers clubs=2 cost=100 host=40 result=1 reload=2 visitors=2",
                  "PORT LIFE PASS {size} {lang} switched=true trips=1 private=1 prior=1"],
                 ["01-terms","02-review","03-bill","04-choice","05-verdict","06-public",
                  "07-claims","08-filings","09-register","10-offers","11-result",
                  "12-field","13-stand","14-choice","15-journal","16-origin"]),
    "oldclub": (["FIELD LEASE PASS {size} {lang} paid=false visitors=2 gap=20 reload=2 receipt=1",
                  "PORT CLUBS PASS {size} {lang} first=dockers clubs=2 cost=100 host=40 result=1 reload=2 visitors=2",
                  "PORT LIFE PASS {size} {lang} switched=false trips=0 private=1 prior=1"],
                 ["01-terms","02-review","03-bill","04-choice","05-verdict","06-public",
                  "07-claims","08-filings","09-register","10-offers","11-result",
                  "12-field","13-stand","14-choice","15-journal","16-origin"]),
    "dockers": (["FIELD LEASE PASS {size} {lang} paid=false visitors=2 gap=20 reload=2 receipt=1",
                  "PORT CLUBS PASS {size} {lang} first=dockers clubs=2 cost=100 host=40 result=1 reload=2 visitors=2"],
                 ["01-terms","02-review","03-bill","04-choice","05-verdict","06-public",
                  "07-claims","08-filings","09-register","10-offers","11-result"]),
    "printers": (["FIELD LEASE PASS {size} {lang} paid=false visitors=2 gap=20 reload=2 receipt=1",
                  "PORT CLUBS PASS {size} {lang} first=printers clubs=2 cost=100 host=40 result=1 reload=2 visitors=0"],
                 ["01-terms","02-review","03-bill","04-choice","05-verdict","06-public",
                  "07-claims","08-filings","09-register","10-offers","11-result"]),
    "renew": (["FIELD LEASE PASS {size} {lang} paid=true visitors=2 gap=20 reload=2 receipt=1"],
               ["01-terms","02-review","03-bill","04-choice","05-verdict","06-public"]),
    "dissolve": (["FIELD LEASE PASS {size} {lang} paid=false visitors=2 gap=20 reload=2 receipt=1"],
               ["01-terms","02-review","03-bill","04-choice","05-verdict","06-public"]),
    "annotate": (["CREW QUESTION PASS {size} {lang} correction=true actual=2 needed=4 reload=1 proof=1"],
               ["01-opening","02-pitch","03-draft","04-question","05-window","06-account","07-display"]),
    "waitnote": (["CREW QUESTION PASS {size} {lang} correction=false actual=2 needed=4 reload=1 proof=1"],
               ["01-opening","02-pitch","03-draft","04-question","05-window","06-account","07-display"]),
    "circle": (["GROUP CIRCULATION PASS {size} {lang} correction=1 reload=2 filed=1 other=0 board=0 attendance=1"],
               ["01-opening","02-pitch","03-draft","04-audience","05-restricted","06-filed","07-other","08-record","09-stamp"]),
    "thanks": (["BOARD REACTION PASS {size} {lang} rotate=false reload=1 fee=0 appointment=0"],
               ["01-opening","02-pitch","03-draft","04-voices","05-reaction","06-witness"]),
    "rotate": (["BOARD REACTION PASS {size} {lang} rotate=true reload=1 fee=0 appointment=0"],
               ["01-opening","02-pitch","03-draft","04-voices","05-reaction","06-witness"]),
    "profiles": (["PROFILES PASS {size} {lang} profiles=4 pin=1 receipt=1 reload=1"],
                 ["01-opening","02-pitch","03-draft","04-pinned","05-letter","06-author","07-proof"]),
    "readermeet": (["BOARD READER PASS {size} {lang} meeting=true mute=1 reply=1 reload=2 fee=0"],
                   ["01-opening","02-pitch","03-draft","04-letter","05-quiet","06-memory","07-edition"]),
    "readerwrite": (["BOARD READER PASS {size} {lang} meeting=false mute=1 reply=1 reload=2 fee=0"],
                    ["01-opening","02-pitch","03-draft","04-letter","05-quiet","06-memory","07-edition"]),
    "ticketincome": (["GATE INCOME PASS {size} {lang} paid=true club=10 group=25 returned=35 reload=2"],
                     ["01-gap","02-filed","03-cleared"]),
    "ticketnone": (["GATE INCOME PASS {size} {lang} paid=false club=0 group=35 returned=35 reload=2"],
                   ["01-gap","02-filed","03-cleared"]),
    "members": (["CONTINUITY PASS {size} {lang} attend=false stamps=1 reload=2"],
               ["01-choice","02-story","03-proof","04-after"]),
    "stayteam": (["CONTINUITY PASS {size} {lang} attend=true stamps=2 reload=2"],
                ["01-choice","02-story","03-proof","04-after"]),
    "form": (["SECTION FORM PASS {lang} {size} public=1 paid=1 linked=1 reload=1"],
             ["01-public","02-mine","03-stub"]),
    "halt": (["SECTION PAUSE PASS {lang} {size} held=1 football=blocked paid=2 history=1 reload=2"],
             ["01-held", "02-conflict", "03-history", "04-reopen"]),
    "haltprint": (["GROUP PAUSE PASS {size} {lang} paid=1 pending=0 offers=0",
                   "SECTION PRINT PASS {size} {lang} football=blocked paid=16.0 revision=1 shown=1 reload=2 ledger=linked"],
                  ["01-football", "02-terms", "03-paid", "04-outcome", "05-ledger"]),
    "hall": (["HALL PASS {size} {lang} paid=2 shown=2 honours=1 repeat=1 archive=1 reload=1"],
             ["01-football","02-terms","03-second","04-invoices","05-citation","06-source","07-return"]),
    "sectionprints": (["SECTION PRINT PASS {size} {lang} football=blocked paid=16.0 revision=1 shown=1 reload=2 ledger=linked"],
                      ["01-football", "02-terms", "03-paid", "04-outcome", "05-ledger"]),
    "chapter": (["CHAPTER PASS {lang} {size} museum=false"],
                ["01-opening", "02-choice", "03-waiting"]),
    "chaptergift": (["CHAPTER PASS {lang} {size} museum=true"],
                    ["01-opening", "02-choice", "02-receipt", "03-museum", "04-show", "05-restored"]),
    "chapterskip": (["CHAPTER PASS {lang} {size} missed, left and declined"],
                    ["01-opening", "02-choice", "03-skipped"]),
    "studentaway": (["ROLE PASS {lang} {size} away=true visits=2 original=0 new=1",
                     "BALANCE PASS {lang} 2068-08-14 {size}"],
                    ["01-student","02-request","03-result","04-evidence"]),
    "studenthome": (["ROLE PASS {lang} {size} away=false visits=2 original=3 new=0",
                     "BALANCE PASS {lang} 2068-07-31 {size}"],
                    ["01-student","02-request","03-result","04-evidence"]),
    "apprentice": (["HANDOVER PASS 2067-07-24 teach-and-follow Veronika Nazarova",
                    "BALANCE PASS {lang} 2067-07-24 {size}"],
                   ["01-agenda", "03-receipt"]),
    "apprenticepass": (["HANDOVER PASS 2067-10-03 keep-private Veronika Nazarova",
                        "BALANCE PASS {lang} 2067-10-03 {size}"],
                       ["01-agenda", "03-receipt"]),
    "apprenticefree": (["HANDOVER PASS 2068-03-03 stay-independent Veronika Nazarova",
                        "BALANCE PASS {lang} 2068-03-03 {size}"],
                       ["01-agenda", "03-receipt"]),
    "apprenticeadmit": (["ADMISSION FRAME PASS {lang} {size} portrait=(4, 3) visible=1",
                         "ADMISSION PASS {lang} {size} Veronika Nazarova endorsed by Aida Karimova",
                         "HANDOVER PASS 2068-07-10 open-candidacy Veronika Nazarova",
                         "BALANCE PASS {lang} 2068-07-10 {size}"],
                        ["01-agenda", "02-bid", "03-receipt"]),
    "twonames": (["WITNESS PAGE PASS {lang} {size} joint=1 days=2 entries=4 reload=1"],
                 ["01-request","02-left","03-due","04-reply","05-diary","06-proposal","07-page","08-passport"]),
    "onescore": (["WITNESS PAGE PASS {lang} {size} joint=0 days=2 entries=4 reload=1"],
                 ["01-request","02-left","03-due","04-reply","05-diary","06-proposal","07-page","08-passport"]),
    "repair": (["CONTACT REPAIR PASS {lang} {size} calls=1 entries=5 returned=0"],
               ["01-request","02-left","03-due","04-reply","05-diary","06-offer","07-history"]),
    "keptword": (["PRIVATE ACCOUNT PASS {lang} {size} late=0 delta=6 reload=1"],
                 ["01-request","02-left","03-due","04-reply","05-diary"]),
    "lateword": (["PRIVATE ACCOUNT PASS {lang} {size} late=1 delta=-5 reload=1"],
                 ["01-request","02-left","03-due","04-reply","05-diary"]),
    "noword": (["PRIVATE ACCOUNT PASS {lang} {size} declined=1 delta=0"],["01-request","02-declined"]),
    "cutback": (["PARCEL NOTICE PASS {lang} {size} switch=0 cents=2550 next=2250 reload=1"],
                ["01-before","02-notice","03-history","04-choice","05-pay"]),
    "bookdesk": (["PARCEL NOTICE PASS {lang} {size} switch=1 cents=2550 next=1800 reload=1"],
                ["01-before","02-notice","03-history","04-choice","05-pay"]),
    "cataloguer": (["PRACTICE LESSON PASS {lang} {size} work=TicketArchive skill=1 hours=2 returned=1"],
                  ["01-source","02-lesson","03-taught","04-work","05-back"]),
    "shiftlead": (["PRACTICE LESSON PASS {lang} {size} work=Volunteer skill=5 hours=2 returned=1"],
                  ["01-source","02-lesson","03-taught","04-work","05-back"]),
    "officeno": (["OFFICE REPLY PASS {lang} {size} break=1 replies=1 shift=1 leader=0"],
                 ["01-break","02-eligible","03-declined","04-work"]),
    "officeyes": (["OFFICE REPLY PASS {lang} {size} break=0 replies=2 shift=1 leader=0"],
                  ["02-eligible","03-declined","04-work"]),
    "parcel": (["CIVIL JOB PASS {lang} {size} job=ParcelCounter weeks=4 rate=38 stayed=0 reload=1"],
               ["01-terms","02-shift","03-table","04-paid","05-expired"]),
    "library": (["CIVIL JOB PASS {lang} {size} job=LibraryDesk weeks=4 rate=24 stayed=1 reload=1"],
                ["01-terms","02-shift","03-table","04-paid","05-expired"]),
    "shift": (["AWAY SHIFT PASS {lang} changed=false day=2026-07-22 debits=1 stamps=1", JULY],
              ["01-terms", "02-signed", "03-worked"]),
    "newjob": (["AWAY SHIFT PASS {lang} changed=true day=2026-07-23 debits=0 stamps=0", JULY],
               ["01-terms", "02-signed", "03-replaced"]),
    "pledge": (["AWAY SHIFT PASS {lang} personal=false day=2027-01-13 stamps=0", JANUARY],
               ["01-terms", "02-confirmed"]),
    "rail": (["AWAY SHIFT PASS {lang} personal=true day=2027-01-13 stamps=1", JANUARY],
             ["01-terms", "02-confirmed"]),
}
for name, route in membership.ROUTES.items():
    if name in CASES or name in PROOFS:
        raise ValueError(f"Native scenario already registered: {name}")
    CASES[name] = (route.script, "BALANCE", ["--capacity", *route.switches])
    PROOFS[name] = (["BALANCE PASS {lang} " + route.date + " {size}"], route.shots)

SIZES = {"ru": (1280,720), "en": (1920,1080)}
ERROR = re.compile(r"ERROR:|Unhandled exception|ObjectDB instances leaked|FATAL:|SCRIPT ERROR|ReportCampaignLoadFailure|WriteCampaignSave")


def digest(file):
    with file.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest() if hasattr(hashlib, "file_digest") else hashlib.sha256(stream.read()).hexdigest()


def checksum_entry(out, path, checksum):
    return f"{checksum}  {path.relative_to(out)}"


def verdict(code, text, case, lang, size, captures):
    marker = "GODOT " + CASES[case][1] + " PASS "
    if case == "relations":
        # Only this route deliberately truncates a disposable lesson. Never
        # suppress a second failed load, a bad normal save, or an engine error.
        begin, end = "STUDY DAMAGE BEGIN", "STUDY DAMAGE PRESERVED"
        if text.count(begin) != 1 or text.count(end) != 1:
            return "missing broken save check"
        before, _, tail = text.partition(begin)
        trial, _, after = tail.partition(end)
        warning = "WARNING: Expected depth to be zero at the end of the JSON payload."
        if trial.count(warning) != 1 or marker not in after:
            return "unexpected recovery trace"
        trace = re.compile(r"(?m)^[ \t]*(?:at:|\[\d+\]) void MainScene\.ReportCampaignLoadFailure\(System\.Exception\) \([^\r\n()]*MainScene\.cs:\d+\)[ \t]*$")
        if trial.count("at: void MainScene.ReportCampaignLoadFailure(") != 1:
            return "unexpected recovery trace"
        trial, frames = trace.subn("", trial)
        if not 1 <= frames <= 2:
            return "unexpected recovery trace"
        text = before + trial + after
    if code or ERROR.search(text):
        return "engine failure"
    completed = [line for line in text.splitlines() if line.startswith(marker)]
    if not completed:
        return "missing final result"
    completed = [line for line in completed if re.search(r"\b"+lang.upper()+r"\b",line)]
    if not completed:
        return "wrong language"
    if case in PROOFS:
        markers, stages = PROOFS[case]
        expected = ["GODOT " + item.format(lang=lang.upper(), size=size) for item in markers]
        observed = [line.rstrip() for line in text.splitlines() if line.startswith("GODOT ") and " PASS " in line]
        if observed != expected:
            return "incorrect scenario results"
        files = {path.name for path in captures}
        for stage in stages:
            if stage+".png" not in files:
                return "missing capture " + stage + ".png"
    if case in membership.ROUTES:
        # A date alone cannot distinguish opposite outcomes at the same meeting.
        evidence = membership.ROUTES[case].result
        prefixes = ("INVITATIONS ", "HOSTING ", "SPONSOR LIST ", "SHARED HOST ", "CIRCLE ", marker)
        if [line for line in text.splitlines() if line.startswith(prefixes)] != [evidence, completed[0]]:
            return "incorrect membership outcome"
    if case == "peer" and "GODOT PHASE8 PEER PASS " not in text:
        return "incorrect peer path"
    if case in ("regional","witness","private") and "GODOT BALANCE PASS " + lang.upper() not in text:
        return "missing source integrity check"
    if case in ("sold","reserve"):
        expected = "funded" if case == "sold" else "unsold"
        if not any(line.rstrip().endswith(" "+expected) for line in completed):
            return "wrong auction outcome"
    if case == "initials" and not any("0 illustrations" in line and "7 initials" in line for line in completed):
        return "wrong fallback art"
    endings = {"artist":"work=3h artist=12 contributor=4 displays=1", "passbrief":"paid=0", "overdue":"release=16",
               "witness":"sign=true", "private":"sign=false", "wishlist":"request, gift, expiry, reload, archive"}
    if case in endings and not any(line.rstrip().endswith(" "+endings[case]) for line in completed):
        return "incorrect career outcome"
    printers = {"coop": (6,2,16,18), "bulk": (3,37,32,10), "express": (8,0,18.3,24)}
    if case in printers:
        name = ("Express" if lang=="en" else "Срочная печать") if case=="express" else (
            "Print co-op" if lang=="en" else "Кооператив")
        pattern = (r" · supplier "+re.escape(name)+r" · sold (\d+) · recycled ([\d.]+) · expense ([\d.]+)"
                   r" · revenue ([\d.]+) · transfers 2$")
        if not any(tuple(map(float,m.groups())) == printers[case] for line in completed
                   if (m := re.search(pattern,line)) and all(v.count(".")<=1 and v!="." for v in m.groups())):
            return "incorrect printer receipt"
    if case in ("pressrun","overstock"):
        totals = [m.groups() for line in completed
                  if (m := re.search(r"\bsold (\d+)(?:\.0+)? .*recycled (\d+)(?:\.0+)? ",line))]
        if not any((int(sold),int(left)) == ((8,0) if case == "pressrun" else (3,37)) for sold,left in totals):
            return "wrong print outcome"
    if case == "alias" and not any(p.name == "02b-private.png" for p in captures):
        return "missing privacy check"
    if not captures:
        return "missing native evidence"
    for image in captures:
        with image.open("rb") as stream:
            header = stream.read(24)
            if len(header) != 24 or not header.startswith(b"\x89PNG\r\n\x1a\n") or struct.unpack(">II", header[16:]) != size:
                return "wrong viewport " + image.name
            stream.seek(-8, 2)
            if stream.read(4) != b"IEND":
                return "incomplete capture"
    return "pass"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN") or shutil.which("godot"))
    parser.add_argument("--language", choices=["ru","en","both"], default="both")
    parser.add_argument("--resolution", choices=["1280x720","1920x1080","2560x1440"],
                        help="Use the same native size for all selected languages.")
    parser.add_argument("--supervised-slot", type=Path, help="Supervised.json from HarbourBudget with TERRACE_QA_CUP_DUES_OUT")
    parser.add_argument("--localroom-slot", type=Path, help="SelfGoverning.json from HarbourBudget with TERRACE_QA_CUP_DUES_OUT")
    parser.add_argument("--reading-slot", type=Path, help="Synthetic reading-room.json from TERRACE_QA_MILLHAVEN_OUT")
    parser.add_argument("--century-slot", type=Path, help="Synthetic century.json from TERRACE_QA_CENTURY_OUT in the 100-year directory test")
    parser.add_argument("--reserve-slot", type=Path, help="Synthetic output of Terrace.SimulationHarness --reserve-slot PATH hold")
    parser.add_argument("--low-slot", type=Path, help="Synthetic output of Terrace.SimulationHarness --reserve-slot PATH spend")
    parser.add_argument("--ride-slot", type=Path, help="Synthetic output of Terrace.SimulationHarness --grant-slot PATH away")
    parser.add_argument("--cloth-slot", type=Path, help="Synthetic output of Terrace.SimulationHarness --grant-slot PATH home")
    parser.add_argument("--lanatitle-slot", type=Path, help="Synthetic lana-title.json from TERRACE_QA_LANA_OUT")
    parser.add_argument("--lanasurvival-slot", type=Path, help="Synthetic lana-survival.json from TERRACE_QA_LANA_OUT")
    parser.add_argument("--firth-slot", type=Path, help="Synthetic terrace-firth.json from TERRACE_QA_CHANNEL_OUT")
    parser.add_argument("--lough-slot", type=Path, help="Synthetic terrace-lough.json from TERRACE_QA_CHANNEL_OUT")
    parser.add_argument("--promoted-slot", type=Path, help="Synthetic output danube.json of --circuit-accounts DIR 99")
    parser.add_argument("--handoff-slot", type=Path, help="handoff.json from TERRACE_QA_STORY_OUT")
    parser.add_argument("--storybreak-slot", type=Path, help="lapse.json from TERRACE_QA_STORY_OUT")
    parser.add_argument("--carmel-slot", type=Path, help="eight.json from TERRACE_QA_CARMEL_OUT")
    parser.add_argument("--italyfinal-slot", type=Path, help="final.json from TERRACE_QA_ITALY_OUT")
    parser.add_argument("--sidebyside-slot", type=Path, help="bench-1502-meet.json from TERRACE_QA_BENCH_OUT")
    parser.add_argument("--rivalbench-slot", type=Path, help="bench-1503-meet.json from TERRACE_QA_BENCH_OUT")
    parser.add_argument("--withdrawnseat-slot", type=Path, help="bench-1502-withdraw.json from TERRACE_QA_BENCH_OUT")
    parser.add_argument("--nosharedseat-slot", type=Path, help="bench-1503-absent.json from TERRACE_QA_BENCH_OUT")
    for level,name in enumerate(("singlegate","cardgate","passgate")):
        parser.add_argument(f"--{name}-slot",type=Path,help=f"entrance{level}.json from TERRACE_QA_HOMEACCESS_OUT")
    parser.add_argument("--homeprice-slot",type=Path,help="paid.json from TERRACE_QA_HOMEPRICE_OUT")
    parser.add_argument("--boycott-slot",type=Path,help="pledge.json from TERRACE_QA_BOYCOTT_OUT")
    parser.add_argument("--homebook-slot",type=Path,help="shop.json from TERRACE_QA_HOMEBOOK_OUT")
    parser.add_argument("--platform-slot",type=Path,help="paid.json from TERRACE_QA_PLATFORM_OUT")
    parser.add_argument("--fewerhands-slot",type=Path,help="Incomplete.json from TERRACE_QA_SHOW_OUT")
    parser.add_argument("--nobodyin-slot",type=Path,help="NoHolders.json from TERRACE_QA_SHOW_OUT")
    parser.add_argument("--calledoff-slot",type=Path,help="Cancelled.json from TERRACE_QA_SHOW_OUT")
    parser.add_argument("--clothback-slot",type=Path,help="Programme.json from TERRACE_QA_SHOW_OUT")
    parser.add_argument("--skydry-slot",type=Path,help="Clear.json from TERRACE_QA_SKY_OUT")
    parser.add_argument("--skycoat-slot",type=Path,help="Cloud.json from TERRACE_QA_SKY_OUT")
    parser.add_argument("--skywet-slot",type=Path,help="Rain.json from TERRACE_QA_SKY_OUT")
    parser.add_argument("--pulseprint-slot",type=Path,help="north-bank-pulse.json from TERRACE_QA_SONG_OUT")
    parser.add_argument("--echoprint-slot",type=Path,help="two-ends-echo.json from TERRACE_QA_SONG_OUT")
    parser.add_argument("--homeend-slot",type=Path,help="paid.json from TERRACE_QA_END_OUT")
    parser.add_argument("--guestmotion-slot",type=Path,help="paid.json from TERRACE_QA_GUEST_MOTION_OUT")
    parser.add_argument("--zellijsum-slot", type=Path, help="return-7.json from TERRACE_QA_ZELLIJ_OUT")
    parser.add_argument("--zellijaway-slot", type=Path, help="return-23-2028.json from TERRACE_QA_ZELLIJ_OUT")
    parser.add_argument("--zellijkicks-slot", type=Path, help="return-1-2027.json from TERRACE_QA_ZELLIJ_OUT")
    parser.add_argument("--twofares-slot", type=Path, help="derby.json from TERRACE_QA_VARZEA_OUT")
    parser.add_argument("--varzea-slot", type=Path, help="b-99.json from TERRACE_QA_VARZEA_OUT")
    parser.add_argument("--vatrareturn-slot", type=Path, help="return.json from TERRACE_QA_VATRA_OUT")
    parser.add_argument("--turnafinal-slot", type=Path, help="final.json from TERRACE_QA_TURNA_OUT")
    parser.add_argument("--singleprint-slot", type=Path, help="one.json from TERRACE_QA_DERBY_OUT")
    parser.add_argument("--homeprint-slot", type=Path, help="derby-1001-True.json from TERRACE_QA_DERBY_OUT")
    parser.add_argument("--roadprint-slot", type=Path, help="derby-1002-True.json from TERRACE_QA_DERBY_OUT")
    parser.add_argument("--blankprint-slot", type=Path, help="derby-1001-False.json from TERRACE_QA_DERBY_OUT")
    parser.add_argument("--roadletter-slot", type=Path, help="away-rail.json from TERRACE_QA_BYLINE_OUT")
    parser.add_argument("--wholeletter-slot", type=Path, help="away-charter.json from TERRACE_QA_BYLINE_OUT")
    parser.add_argument("--network-slot", type=Path, help="Five-year network.json from TERRACE_QA_NETWORK_OUT")
    parser.add_argument("--linked-slot", type=Path, help="Synthetic output linked.json of --circuit-accounts DIR 99")
    parser.add_argument("--peer-slot", type=Path, help="Synthetic output of Terrace.CityStudy --peer-slot")
    parser.add_argument("--witness-slot", type=Path, help="Synthetic historian-witness.json from TeachingProbe")
    parser.add_argument("--regional-slot", type=Path, help="Synthetic output of Terrace.CityStudy --regional-slot")
    parser.add_argument("--shift-slot", type=Path, help="Synthetic opening/shift.json.gz from Terrace.ShiftStudy --slot")
    parser.add_argument("--league-slot", type=Path, help="Terrace.ShiftStudy --compare synthetic fixture ending 0089.json.gz")
    parser.add_argument("--handover-dir", type=Path, help="Six fresh synthetic TERRACE_QA_HANDOVER_OUT slots from StandHandover")
    selection = parser.add_mutually_exclusive_group()
    selection.add_argument("--only", nargs="+", choices=list(CASES))
    selection.add_argument("--membership", action="store_true",
                           help="Build and replay all council and admissions cases using fresh synthetic campaigns.")
    parser.add_argument("--timeout", type=int, default=240, help="Wall time limit per route in seconds")
    args = parser.parse_args()
    if not args.godot or args.timeout < 1:
        parser.error("Supply Godot .NET with --godot and a positive timeout.")
    slots = {key: getattr(args, flag+"_slot") for key, flag in SLOT_OPTIONS.items()}
    slots.update({key: args.handover_dir / name if args.handover_dir else None for key,name in HANDOVER_SLOTS.items()})
    selected = list(membership.ROUTES) if args.membership else args.only or [
        k for k in CASES if k not in membership.ROUTES and (k not in slots or slots[k])]
    replay = any(case in membership.ROUTES for case in selected)
    for key, file in slots.items():
        flag = "--handover-dir" if key in HANDOVER_SLOTS else f"--{SLOT_OPTIONS[key]}-slot"
        if key in selected:
            if not file:
                parser.error(f"{key} requires {flag} with its prepared synthetic input.")
            if not file.is_file():
                parser.error(f"{key} requires a regular input file from {flag}: {file}")
        if not (args.only or args.membership) and not file:
            print(f"{key} excluded. Supply {flag} to include this route.")
    base = ROOT / "Local-TERRACE" / "p8" / "native"
    base.mkdir(exist_ok=True,parents=True)
    out = Path(tempfile.mkdtemp(dir=base,prefix="run-"))
    print(out,flush=True)
    code = subprocess.check_output(["git","rev-parse","HEAD"],cwd=ROOT,text=True).strip()
    dirty = bool(subprocess.check_output(["git","status","--porcelain"],cwd=ROOT))
    (out/"source.txt").write_text(code + (" with local changes" if dirty else "")+"\n")
    if replay:
        try:
            prepared = membership.prepare(ROOT, out, selected)
        except (ValueError, OSError, subprocess.CalledProcessError) as error:
            print(f"Could not prepare isolated campaigns ({error}). See {out / 'prepare.log'}", file=sys.stderr)
            return 1
        slots.update(prepared)
        inputs = {path: digest(path) for path in set(prepared.values())}
        with (out/"membership.sha256").open("x", encoding="utf-8") as hashes:
            for path, checksum in sorted(inputs.items()):
                print(checksum_entry(out, path, checksum), file=hashes)
    failures = 0
    with (out/"results.csv").open("w",newline="",encoding="utf-8") as stream:
        results = csv.writer(stream)
        results.writerow(["case","language","window","exit","result","images","log_sha256"])
        for lang,size in SIZES.items():
            if args.language not in ("both",lang):
                continue
            if args.resolution:
                size = tuple(map(int,args.resolution.split("x")))
            resolution = "%dx%d"%size
            for case in dict.fromkeys(selected):
                script,_,switches = CASES[case]
                folder = out / (case+"-"+lang)
                folder.mkdir()
                log = folder / "run.log"
                is_member = case in membership.ROUTES
                env = dict(membership.clean_environment() if is_member else os.environ,
                           TERRACE_CAPTURE_DIR=str(folder),TERRACE_QA_DRAIN_MANAGED_SCENES="1")
                env.pop("TERRACE_QA_CAREER_SLOT",None)
                if case in slots:
                    env["TERRACE_QA_CAREER_SLOT"] = str(slots[case].resolve(strict=True))
                cmd = [args.godot,"--path",str(CLIENT),"--windowed","--max-fps","75","--resolution",resolution,
                       "--rendering-method","gl_compatibility","--audio-driver","Dummy","--quit-after","14000" if is_member or script in {"circuit_portraits","two_coasts","club_trust","ground_heritage","second_colours","club_origin","depot_placement","household_move","print_guest","pantry","debate","relief","crew","shelf"} else
                       "9500" if case in HANDOVER_SLOTS else "4600",
                       "--script",str(ROOT/"tools"/"qa"/("phase8_"+script+(".gd" if is_member else "_route.gd"))),
                       "--","--language="+lang,"--window-size="+resolution,"--qa-draw",*switches]
                with log.open("wb") as handle:
                    try:
                        status = subprocess.run(cmd,cwd=ROOT,env=env,stdout=handle,stderr=subprocess.STDOUT,
                                                timeout=args.timeout,check=False).returncode
                    except subprocess.TimeoutExpired:
                        status = 124
                captures = list(folder.glob("*.png"))
                result = verdict(status,log.read_text(errors="replace"),case,lang,size,captures)
                if is_member:
                    source = slots[case]
                    if source.is_symlink() or not source.is_file() or digest(source) != inputs[source]:
                        result = "synthetic input changed"
                    with (out/"membership.sha256").open("a", encoding="utf-8") as hashes:
                        for path in [log, *sorted(captures)]:
                            print(checksum_entry(out, path, digest(path)), file=hashes)
                results.writerow([case,lang,resolution,status,result,len(captures),digest(log)])
                stream.flush()
                failures += result!="pass"
                print(case,lang,result,len(captures),flush=True)
    return int(failures!=0)


if __name__=="__main__":
    sys.exit(main())
