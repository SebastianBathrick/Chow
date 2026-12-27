"""Publishes the AOT check once per library with Native AOT, runs each, and prints a table.

    python benchmarks/scripts/aot_check.py [library ...]

For each of Chow, IronPython, MoonSharp and Jint it reports whether the publish succeeded, how
many distinct trim and AOT warnings the library caused, and how many workloads gave the expected
result when the published program ran. Nothing is timed.

Everything it builds goes under benchmarks/results/aot/, which git ignores. The full publish and
run output of each library is kept there as <library>.log.

On Windows the Native AOT linker needs the Visual Studio C++ build tools. If publishing fails at
the link step, the folder holding vswhere.exe is probably missing from PATH; this script adds its
usual location when it exists.
"""
import os
import re
import subprocess
import sys

ENGINES = ["Chow", "IronPython", "MoonSharp", "Jint"]
BENCHMARKS = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
PROJECT = os.path.join(BENCHMARKS, "Chow.Benchmarks.AotCheck")
OUT = os.path.join(BENCHMARKS, "results", "aot")
VSWHERE = r"C:\Program Files (x86)\Microsoft Visual Studio\Installer"


def check(engine, env):
    artifacts = os.path.join(OUT, engine)
    publish = subprocess.run(
        ["dotnet", "publish", PROJECT, "-c", "Release", "-p:Engine=" + engine,
         "--artifacts-path", artifacts, "-nologo"],
        capture_output=True, text=True, env=env)
    log = publish.stdout + publish.stderr
    # The same warning is printed for the project and again in the summary: count each once.
    warnings = set(re.findall(r"warning (?:IL|AOT)\d+: [^\[\r\n]*", log))
    row = {"engine": engine, "published": publish.returncode == 0, "warnings": len(warnings),
           "ran": "not run", "note": ""}

    exe = None
    for folder, _, files in os.walk(os.path.join(artifacts, "publish")):
        for name in files:
            if name in ("AotCheck.exe", "AotCheck"):
                exe = os.path.join(folder, name)

    if row["published"] and exe:
        try:
            run = subprocess.run([exe], capture_output=True, text=True, timeout=300)
            output = run.stdout + run.stderr
        except subprocess.TimeoutExpired:
            output = "timed out after 300 seconds"
        log += "\n--- run ---\n" + output
        result = re.search(r"^RESULT \S+ (\d+/\d+)", output, re.M)
        row["ran"] = result.group(1) if result else "crashed"
        failures = [line for line in output.splitlines() if "FAILED" in line or "could not start" in line]
        if failures:
            row["note"] = failures[0].strip()[:110]
        elif not result:
            row["note"] = (output.strip().splitlines() or [""])[-1][:110]

    with open(os.path.join(OUT, engine + ".log"), "w", encoding="utf-8") as file:
        file.write(log)
    return row


def main():
    engines = sys.argv[1:] or ENGINES
    os.makedirs(OUT, exist_ok=True)
    env = dict(os.environ, MSBUILDDISABLENODEREUSE="1")
    if os.path.isdir(VSWHERE):
        env["PATH"] = env["PATH"] + os.pathsep + VSWHERE

    rows = [check(engine, env) for engine in engines]

    print("%-11s %-10s %-9s %-10s %s" % ("library", "published", "warnings", "workloads", "first failure"))
    for row in rows:
        print("%-11s %-10s %-9s %-10s %s" % (
            row["engine"], "yes" if row["published"] else "NO", row["warnings"], row["ran"], row["note"]))
    print("Logs: " + OUT)
    return 0


sys.exit(main())
