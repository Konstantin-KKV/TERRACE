"""Map the native Godot Master recording onto viewport time without cutting video frames."""
import argparse
import csv
import json
from pathlib import Path
import statistics
import subprocess
import wave

from phase9_month import playlist
from phase9_live_take import verify_decode, playlist as stand_playlist


def table(folder, name):
    with (folder / name).open(newline="") as stream:
        return list(csv.DictReader(stream))


def clock(folder):
    log = (folder / "run.log").read_text()
    marks = [line for line in log.splitlines() if line.startswith("MATCH AUDIO ")]
    if len(marks) != 1 or "ERROR:" in log:
        raise ValueError("missing or ambiguous native sound")
    info = json.loads(marks[0][len("MATCH AUDIO "):])
    with wave.open(str(folder / "native.wav")) as audio:
        hz, frames = audio.getframerate(), audio.getnframes()
        if (audio.getnchannels(), audio.getsampwidth(), hz) != (2, 2, info["rate"]):
            raise ValueError("unexpected mix format")
        if abs(frames - hz * info["duration"]) > 1 or not any(audio.readframes(frames)):
            raise ValueError("recording truncated or silent")
    points = [(int(r["samples"]) / hz, int(r["us"]) / 1e6)
              for r in table(folder, "mix-clock.csv")]
    length, wall = frames / hz, info["wall_us"] / 1e6
    if len(points) < 20 or abs(points[-1][0] - length) > .04 or abs(points[-1][1] - wall) > .04:
        raise ValueError("mix clock mismatch")
    if any(b < a or y < x for (a, x), (b, y) in zip(points, points[1:])):
        raise ValueError("mix time reversed")
    # Smooth the audio server's block-wise cursor over nearby observations.
    # No time anchor is inferred inside a long main-thread pause.
    slope = wall / length
    knots = [(0., 0.)]
    for sec in range(2, int(length - 1), 2):
        residuals = [y - x*slope for x, y in points if abs(x - sec) <= .65]
        if len(residuals) >= 5:
            knots.append((float(sec), sec*slope + statistics.median(residuals)))
    knots.append((length, wall))
    speeds = [(a, (b-a)/(y-x)) for (a, x), (b, y) in zip(knots, knots[1:])]
    if any(not .75 <= ratio <= 1.15 for _, ratio in speeds):
        raise ValueError("unexpected drift, check bus or stalled clock")
    deviations = []
    for (a, x), (b, y) in zip(knots, knots[1:]):
        deviations.extend(abs(stamp - (x + (cursor-a)*(y-x)/(b-a)))
                          for cursor, stamp in points if a <= cursor < b)
    print(f"Master {length:.4f}s, wall {wall:.4f}s, {len(speeds)} clock ranges,"
          f" block residual p95 {statistics.quantiles(deviations,n=20)[18]*1000:.2f}ms"
          f" max {max(deviations)*1000:.2f}ms")
    return info, speeds


def align(folder, ffmpeg, info, speeds, start, end):
    # The dummy driver's clock is independent of the window. Fit short stretches
    # to measured mixer positions with 32 ms of common material across the joins.
    from array import array
    hz = info["rate"]
    with wave.open(str(folder / "native.wav")) as audio:
        n = audio.getnframes()
        data = audio.readframes(n)
    out = bytearray()
    overlap = round(.032*hz)
    target = 0.
    for index, (tick, ratio) in enumerate(speeds):
        a = round(tick * hz)
        last = index+1 == len(speeds)
        b = n if last else round(speeds[index+1][0] * hz)
        target += (b-a) / ratio
        lower = 0 if index == 0 else overlap
        upper = 0 if last else overlap
        first = a - round(lower * ratio)
        # Read through each boundary to avoid padding a short transform.
        raw = data[first*4:(b+hz//8)*4]
        chunk = subprocess.run([str(ffmpeg), "-v", "error", "-f", "s16le", "-ar", str(hz), "-ac", "2",
                                "-i", "pipe:0", "-af", f"atempo={ratio:.10f}", "-f", "s16le", "pipe:1"],
                               input=raw, stdout=subprocess.PIPE, check=True).stdout
        if lower:
            left = array("h", out[-4*overlap:])
            right = array("h", chunk[:4*overlap])
            if len(right) != len(left):
                raise ValueError("short clock overlap")
            for i, sample in enumerate(right):
                left[i] += round((sample-left[i]) * (i//2)/(overlap-1))
            out[-4*overlap:] = left.tobytes()
        length = round(target) + upper - len(out)//4
        body = chunk[4*lower:4*(lower+length)]
        if len(body) != length*4 and not last:
            raise ValueError("missing mix block")
        out.extend(body)
    with (folder / "clocked.wav").open("xb") as file:
        with wave.open(file, "wb") as audio:
            audio.setparams((2, 2, hz, 0, "NONE", "not compressed"))
            audio.writeframes(out[4*round(start*hz):4*round(end*hz)])


def encode(folder, ffmpeg, stand=False):
    if stand:
        run_log = (folder / "run.log").read_text()
        if "LIVE TAKE PASS" not in run_log or "archive=true" not in run_log:
            raise ValueError("Missing native replay or archive proof")
    plan = stand_playlist(folder) if stand else playlist(folder)
    info, speeds = clock(folder)
    rows = table(folder, "frames.csv")
    start = (info["lead_us"] + int(rows[0]["us"])) / 1e6
    end = (info["lead_us"] + int(rows[-1]["us"])) / 1e6
    if info["last_frame_us"] != int(rows[-1]["us"]) or not 0 <= start < end <= info["wall_us"]/1e6:
        raise ValueError("audio and video do not belong to one run")
    with (folder / "take.ffconcat").open("x") as stream:
        stream.write(plan)
    with (folder / "tempo.txt").open("x") as stream:
        for tick, ratio in speeds:
            stream.write(f"{tick:.6f},{ratio:.9f};\n")
    # Correct only the device clock. Preserve pitch and the full source WAV.
    def run(*args, output=None):
        subprocess.run([str(ffmpeg), "-hide_banner", "-nostdin", "-xerror", "-n", *args],
                       cwd=folder, stdout=output, stderr=output, check=True)
    master = "PHASE_9_1_STAND_RU.mp4" if stand else "PHASE_9_1_GAMEPLAY_RU.mp4"
    align(folder, ffmpeg, info, speeds, start, end)
    with wave.open(str(folder / "clocked.wav")) as audio:
        offset = audio.getnframes() / audio.getframerate() - (end-start)
        print(f"Final PCM delta {offset*1000:.2f}ms")
        if abs(offset) > .095:
            raise ValueError("audio clock drift at end")
    run("-v", "error", "-f", "concat", "-safe", "0", "-i", "take.ffconcat", "-i", "clocked.wav",
        "-map", "0:v", "-map", "1:a", "-fps_mode:v", "vfr", "-c:v", "libx264", "-crf", "17",
        "-preset", "veryfast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "160k",
        "-movflags", "+faststart", master)
    with (folder / "vfr.log").open("x") as stream:
        run("-i", master, "-an", "-vf", "showinfo", "-fps_mode", "passthrough", "-enc_time_base",
            "demux", "-f", "null", "-", output=stream)
    verify_decode(folder)
    run("-v", "error", "-i", master, "-map", "0:a", "-f", "null", "-")
    if stand:
        print("MIXED STAND PASS", master)
        return
    options = ["-fps_mode:v", "vfr", "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt",
               "yuv420p", "-c:a", "aac", "-movflags", "+faststart"]
    run("-v", "error", "-i", master, "-vf", "scale=960:540:flags=lanczos", *options,
        "-crf", "24", "-b:a", "96k", "review-small.mp4")
    chapters = {}
    for row in rows:
        chapters.setdefault(row["chapter"], (int(row["us"]) - int(rows[0]["us"]))/1e6)
    for begin, stop in [("workshop", "match"), ("match", "career"), ("career", "journey")]:
        run("-v", "error", "-ss", str(chapters[begin]), "-i", master,
            "-t", str(chapters[stop]-chapters[begin]), *options,
            "-crf", "20", "-b:a", "128k", begin+".mp4")
    print("MIXED REVIEW PASS", chapters)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--ffmpeg", type=Path, help="encode once from a fresh capture")
    parser.add_argument("--stand", action="store_true", help="two lighting studies including archive check")
    args = parser.parse_args()
    if args.ffmpeg:
        encode(args.folder, args.ffmpeg.resolve(), args.stand)
    else:
        clock(args.folder)
