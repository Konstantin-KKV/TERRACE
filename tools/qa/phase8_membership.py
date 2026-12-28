"""Private, reproducible council and recruitment cases for phase8_native."""
import os
from pathlib import Path
import subprocess
from typing import NamedTuple


class Route(NamedTuple):
    script: str
    slot: str
    date: str
    result: str
    shots: tuple
    switches: tuple = ()


def motion(slot, votes, order, paid, stories, *options):
    return Route("crew_proposal", slot, "2026-07-13",
                 f"CIRCLE yes={votes} ordered={order} paid={paid} stories={stories}.0",
                 ("01-members", "02-result", "03-evidence"), options)


def trial(slot, date, claims=False, ready=False):
    args = ("--claims",) if claims else ()
    if ready:
        args += ("--ready",)
    return Route("trial_hosting", slot, date,
                 f"HOSTING {date} claims={str(claims).lower()} ready={str(ready).lower()}",
                 ("01-register", "02-consumed") if ready and not claims else ("01-register",), args)


def letter(slot, outcome, group, *switches):
    live = "--live" in switches
    other = "--other" in switches
    return Route("rival_invitations", slot, "2027-07-08" if live else "2027-07-10",
                 f"INVITATIONS {outcome} live={str(live).lower()} other={str(other).lower()} choice={group}",
                 ("01-branch",) if live else ("01-answer", "02-file"), switches)


def meeting(slot, reply, count, date, *switches, outcome="ClubInvitationAttendance", on="2076-07-01"):
    return Route("two_hosts", slot, on,
                 f"SHARED HOST {reply} {outcome} replies={count} visit={date}",
                 ("01-choice", "02-meeting", "03-duty", "04-role"), switches)


ROUTES = {
    "oralboth": motion("one-crew", 4, 2, "true", 16, "--archive"),
    "oraltie": motion("crews", 2, 2, "false", 14, "--decline"),
    "oralone": motion("crews", 4, 1, "true", 15),
    "trialmiss": trial("unbooked", "2027-07-24"),
    "trialused": trial("two-bids", "2027-08-21", ready=True),
    "trialclaim": trial("claims", "2040-07-10", claims=True),
    "trialback": trial("returned", "2040-07-24", claims=True, ready=True),
    "rollrefuse": Route("sponsor_register", "claims", "2040-07-10", "SPONSOR LIST 21 signed=false",
                        ("01-register", "02-refused")),
    "rollsign": Route("sponsor_register", "sponsors", "2026-07-01", "SPONSOR LIST 6 signed=true",
                      ("01-register", "02-refused", "03-signed"), ("--sign",)),
    "offerbranch": letter("eve", "ClubInvitationContact", "Railway Terrace Group", "--live"),
    "offernorth": letter("north", "ClubInvitationContact", "North Stand Collective", "--admitted"),
    "offerrail": letter("rail", "ClubInvitationContact", "Railway Terrace Group"),
    "offerother": letter("other", "ClubInvitationContact", "Railway Terrace Group", "--other"),
    "offerwait": letter("defer", "ClubInvitationsDeferred", "deferred", "--held"),
    "offerstand": letter("attend", "ClubInvitationAttendance", "North Stand Collective", "--home"),
    "hostfirst": meeting("council-99", "2075-07-09", 18, "2074-08-07", outcome="ClubInvitationsDeferred"),
    "hostreturn": meeting("terrace-99", "2075-07-09", 18, "2074-09-04", "--later", outcome="ClubInvitationsDeferred"),
    "hostother": meeting("council-17", "2070-07-09", 18, "2064-09-04", "--later"),
    "hostwait": meeting("terrace-17", "2070-07-09", 18, "2064-08-07"),
    "hoststand": meeting("terrace-2026", "2070-07-09", 15, "2059-07-24"),
    "hostshift": Route("returning_hosts", "shared-shift", "2035-09-21",
                       "SHARED HOST programme=1 year=2035-09-21", ("01-gathering",)),
    "hostgenerations": Route("returning_hosts", "council-73", "2076-07-01",
                             "SHARED HOST programme=2 year=2076-07-01", ("01-gathering",)),
    "recentrail": meeting("latest-rail", "2037-07-09", 3, "2036-07-10", "--later", "--follow-up",
                          on="2037-07-10", outcome="ClubInvitationFollowUp"),
    "recentnorth": meeting("latest-north", "2037-07-09", 3, "2035-08-21", "--later", "--follow-up", "--other",
                           on="2037-07-10", outcome="ClubInvitationFollowUp"),
}

FILTER = "|".join("FullyQualifiedName~" + name for name in (
    "CrewProposal_", "TrialHost_", "RivalInvitations_", "OpenStand_"))


def clean_environment():
    return {key: value for key, value in os.environ.items()
            if not key.startswith("TERRACE_QA_") and key != "TERRACE_CAPTURE_DIR"}


def prepare(root: Path, out: Path, selected):
    """Always use a fresh, runner-owned subdirectory. Never accept a player slot."""
    work = out / "synthetic"
    work.mkdir()
    with (out / "prepare.log").open("wb") as log:
        env = clean_environment()
        subprocess.run(["dotnet", "build", "Terrace.sln", "--no-restore"], cwd=root,
                       stdout=log, stderr=subprocess.STDOUT, env=env, check=True)
        subprocess.run(["dotnet", "test", "tests/Terrace.Persistence.Tests", "--no-build",
                        "--filter", FILTER], cwd=root, stdout=log, stderr=subprocess.STDOUT,
                       env=dict(env, TERRACE_QA_VOICE_OUT=str(work)), check=True)
    requested = {case: work / (ROUTES[case].slot + ".json") for case in selected if case in ROUTES}
    for path in requested.values():
        if path.is_symlink() or not path.is_file() or not path.stat().st_size:
            raise ValueError(f"Missing regular synthetic slot {path.name}")
    return requested
