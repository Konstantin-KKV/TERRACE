"""Cross-check saved policy runs and paired forks of the same paid ticket."""
import argparse
import csv
from collections import Counter
import gzip
from hashlib import sha256
import json
from pathlib import Path


def require(ok, text):
    if not ok:
        raise ValueError(text)


def snapshot(path):
    return json.loads(gzip.decompress(path.read_bytes()))


def horizon(base, new, policies):
    for seed in (99,2026):
        for name in policies:
            slug = f"{seed}-{name}"
            for source in (base,new):
                require("GROUP HORIZON PASS" in (source/(slug+".log")).read_text(),slug)
            for year in (1,5,10,25,50):
                file = Path(slug)/f"{name}-{year}.json"
                data = (base/file).read_bytes()
                require(data==(new/file).read_bytes(),f"Policy drift in {file}")
                w = json.loads(gzip.decompress(data))
                club = w["SelectedOrganizationId"]
                g = next(x for x in w["Organizations"] if x["Id"]==club)
                travel = [t["Outcome"] for t in w["MatchdayPlans"] if t["OrganizationId"]==club
                          and t["Venue"]==1 and t.get("Outcome") and t["Cost"]>0]
                visits = sum(len(t["AttendeeIds"]) for t in travel)
                left = sum(len(t["LeftBehindIds"]) for t in travel)
                require(sum(t["EligibleRoster"] for t in travel)==visits+left,str(file))
                counts = Counter(h["Type"] for h in w["History"] if h["Type"].startswith("Rota")
                                 and h["RelatedEntityIds"][0]==club)
                yield [seed,name,year,sum(0<=n<=6 for n in g["Members"].values()),
                       sum(0<n<6 for n in g["Members"].values()),g["Cash"],len(travel),
                       visits,left,*[counts["Rota"+kind] for kind in ("Appointed","Delivered","FollowUp","Uncovered")],
                       sha256(data).hexdigest()]


def read_cases(base):
    require("TRAVEL WEEK PASS" in base.with_suffix(".log").read_text(),str(base))
    with (base/"trips.csv").open() as source:
        rows = list(csv.DictReader(source))
    result = {tuple(r[k] for k in ("seed","policy","year","arm")):r for r in rows}
    require(len(rows)==len(result)==78,"Expected 78 distinct shifts")
    return result


def compare(before,after):
    a,b = map(read_cases,(before,after))
    require(a.keys()==b.keys(),"Missing counterfactual")
    for key in sorted(a):
        left,right = a[key],b[key]
        changed = ("direct","extra_pairs","staffed","attended","result")
        require(all(left[k]==right[k] for k in left if k not in changed),f"Control mismatch {key}")
        for folder, row in ((before,left),(after,right)):
            slug="-".join(key)
            state = snapshot(folder/(slug+"-end.json"))
            group = state["SelectedOrganizationId"]
            plan = [p for p in state["MatchdayPlans"] if p["OrganizationId"]==group and p.get("Outcome") and
                    p["Outcome"]["ResolvedOn"]==row["departure"] and p["OptionId"]=="away-fleet"]
            require(len(plan)==1,slug)
            paid = plan[0]
            visitors = paid["Outcome"]["AttendeeIds"]
            require(len(visitors)==int(row["attended"])==int(row["staffed"]) and
                    paid["Cost"]==int(row["priced"]) and paid["Capacity"]==int(row["seats"]),slug)
            notices = [h for h in state["History"] if h["Type"]==row["result"] and
                       paid["Outcome"]["HistoryId"] in h["RelatedEntityIds"]]
            require(len(notices)==1 and notices[0]["RestrictedTo"]==[group] and
                    notices[0]["RelatedEntityIds"][1].replace("-","")==row["lead"],slug)
        if key[-1]=="earlier":
            require(left==right,"One week separation changed the result")
        require((right["result"]=="RotaOnShift")== (key[-1]=="dispatch"),slug)
        yield [*key,right["departure"],right["drive"],right["committed"],right["council"],
               right["priced"],right["seats"],right["closing"],right["worked"],
               *[row[k] for k in changed for row in (left,right)]]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("before","after","out"):
        parser.add_argument(key,type=Path)
    parser.add_argument("--delegation",type=Path,help="Also use this prior delegation series and compare full careers instead of shift forks.")
    args = parser.parse_args()
    if args.delegation:
        a,b,c = args.before,args.delegation,args.after
        data = [*horizon(a,c,("expansion","controlled","targeted")),*horizon(b,c,("decentralized",))]
        fields = "seed policy year roll active_including_new_and_veterans cash paid_trips attended left_out appointed delivered follow_up uncovered snapshot_sha256"
    else:
        data = list(compare(args.before,args.after))
        fields = ("seed policy year arm departure shift hours council cost seats cash worked direct_before direct_after "
                  "pairs_before pairs_after forecast_before forecast_after attended_before attended_after outcome_before outcome_after")
    with args.out.open("x",newline="") as sink:
        writer=csv.writer(sink,lineterminator="\n")
        writer.writerow(fields.split())
        writer.writerows(data)
    print(f"{len(data)} comparisons")


if __name__=="__main__":
    main()
