"""Confirms each workload's expected result by running its Python script in CPython.

Run it with Python 3.11, the version Chow is checked against:

    python benchmarks/scripts/check_expected.py

It plays the host's part for each driver exactly as the harnesses do (see WorkloadDriver in
Chow.Benchmarks.Workloads/Workload.cs), prints one line per workload and exits with 1 if any
result differs from manifest.txt.
"""
import os
import sys

WORKLOADS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Chow.Benchmarks.Workloads")


def read_manifest():
    rows = []
    with open(os.path.join(WORKLOADS, "manifest.txt"), encoding="utf-8") as manifest:
        for line in manifest:
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            name, category, driver, iterations, expected = line.split()
            rows.append((name, driver, int(iterations), int(expected)))
    return rows


def run(name, driver, iterations):
    with open(os.path.join(WORKLOADS, "Scripts", name + ".py"), encoding="utf-8") as script:
        code = compile(script.read(), name + ".py", "exec")

    scope = {}

    if driver in ("Script", "Startup"):
        exec(code, scope)
        return scope["result"]

    if driver == "HostAdd":
        scope["add"] = lambda a, b: a + b
        exec(code, scope)
        return scope["result"]

    if driver == "CallStep":
        exec(code, scope)
        value = 1
        for _ in range(iterations):
            value = scope["step"](value)
        return value

    if driver == "SetRunGet":
        total = 0
        for i in range(iterations):
            scope["price"] = i
            scope["quantity"] = 3
            exec(code, scope)
            total += scope["total"]
        return total

    if driver in ("ListIn", "DictIn"):
        exec(code, scope)
        fields = ["health", "armor", "speed", "x", "y"]
        numbers = list(range(100 if driver == "ListIn" else len(fields)))
        total = 0
        for i in range(iterations):
            numbers[i % len(numbers)] = i % 1000
            if driver == "ListIn":
                total += scope["total"](list(numbers))
            else:
                total += scope["score"](dict(zip(fields, numbers)))
        return total

    if driver == "ListOut":
        exec(code, scope)
        return sum(sum(scope["make"](start)) for start in range(iterations))

    raise ValueError("unknown driver " + driver)


def main():
    failed = 0
    for name, driver, iterations, expected in read_manifest():
        actual = run(name, driver, iterations)
        ok = actual == expected and type(actual) is int
        failed += not ok
        print("%-16s %-9s %12s  %s" % (name, driver, actual, "ok" if ok else "MISMATCH, manifest says %s" % expected))
    print("Python %s: %s" % (sys.version.split()[0], "all expected values confirmed" if not failed else "%d mismatches" % failed))
    return 1 if failed else 0


sys.exit(main())
