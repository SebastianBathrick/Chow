"""Compares two builds of the portable harness, back to back, and prints the best of each.

usage: compare.py <label> <rounds> <n> <reps> -- <before command...> -- <after command...>

Each command is one way of starting the harness, for example a Bench.exe, "mono Bench.exe" or
"node main.mjs". Both get <n> and <reps> as arguments, and both inherit this process's environment
(DOTNET_TieredCompilation, BENCH_ONLY, ...). The two are run alternately for <rounds> rounds and
each row keeps its fastest time, since a whole run can be disturbed.

The ratio column is before / after: above 1.00x means the "after" build is faster.

The harness prints the build id of the Chow.dll it loaded. If both commands report the same id,
they measured the same build and this script stops: that mistake is easy to make and silent.
"""
import re
import subprocess
import sys


def parse(out):
    rows, header = {}, ""
    for line in out.splitlines():
        if line.startswith("#"):
            header = line
            continue
        parts = line.strip().split(";")
        if len(parts) == 4 and parts[1] != "retained_bytes_per_object":
            rows[parts[0]] = ("loop", float(parts[1]), float(parts[2]), parts[3])
        elif len(parts) == 3:
            rows[parts[0]] = ("retained", float(parts[2]))
    return header, rows


def build_id(header):
    match = re.search(r"chow=(\S+)", header)
    return match.group(1) if match else "unknown"


def main():
    args = sys.argv[1:]
    if len(args) < 7 or args[4] != "--" or "--" not in args[5:]:
        print(__doc__)
        return 2
    label, rounds, n, reps = args[0], int(args[1]), args[2], args[3]
    rest = args[5:]
    split = rest.index("--")
    commands = (("before", rest[:split]), ("after", rest[split + 1:]))
    best = {"before": {}, "after": {}}
    headers = {}
    order = []
    for _ in range(rounds):
        for name, command in commands:
            run = subprocess.run(command + [n, reps], capture_output=True, text=True)
            if run.returncode != 0:
                print("FAILED", name, run.stdout[-500:], run.stderr[-1500:])
                return 1
            headers[name], rows = parse(run.stdout)
            for key, value in rows.items():
                if key not in order:
                    order.append(key)
                current = best[name].get(key)
                index = 2 if value[0] == "loop" else 1
                if current is None or value[index] < current[index]:
                    best[name][key] = value
    ids = build_id(headers["before"]), build_id(headers["after"])
    if ids[0] == ids[1] and ids[0] != "unknown":
        print("SAME BUILD: both commands loaded Chow build %s" % ids[0])
        return 1
    print("## %s   rounds=%d" % (label, rounds))
    print("before: %s" % headers["before"])
    print("after:  %s" % headers["after"])
    print("%-26s %12s %12s %7s   %12s %12s" % ("row", "before ns", "after ns", "ratio", "before B", "after B"))
    for key in order:
        before, after = best["before"].get(key), best["after"].get(key)
        if before is None or after is None:
            only = before or after
            if only[0] == "loop":
                print("%-26s %12s %12s %7s   only in %s" % (key, "", "%.1f" % only[2], "", "before" if before else "after"))
            continue
        if before[0] == "loop":
            print("%-26s %12.1f %12.1f %6.2fx   %12s %12s" % (key, before[2], after[2], before[2] / after[2], before[3], after[3]))
        else:
            print("%-26s %12s %12s %7s   %12.1f %12.1f" % (key, "", "", "", before[1], after[1]))
    return 0


sys.exit(main())
