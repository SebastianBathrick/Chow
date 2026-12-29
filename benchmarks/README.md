# Chow benchmarks

Benchmarks for Chow on its own, and next to three other scripting libraries for .NET: IronPython,
MoonSharp and Jint.

This folder has its own solution, `Chow.Benchmarks.slnx`. Nothing here is part of `Chow.slnx`, CI
or the NuGet package, and `src/Chow` still has no dependencies: the packages listed under
[Dependencies](#dependencies) are referenced by these projects only.

[`RESULTS.md`](RESULTS.md) has the figures from one run. Raw output from a run goes to
`benchmarks/results/`, which git ignores.

## Projects

| Project | What it is for |
|---|---|
| `Chow.Benchmarks.Workloads` | The workloads: each one's script in Python, Lua and JavaScript, and the result all of them must give. Data only, references nothing. |
| `Chow.Benchmarks` | Chow only, with BenchmarkDotNet: the workloads, Chow features the workloads can't use, and what a host pays around a run. |
| `Chow.Benchmarks.Comparison` | The workloads on Chow, IronPython, MoonSharp and Jint, with BenchmarkDotNet. Also the `verify` and `memory` commands. |
| `Chow.Benchmarks.Portable` | A Stopwatch harness with no packages, for .NET Framework and Unity's Mono, and for comparing two builds of Chow. `Chow.Benchmarks.Portable.Aot` and `Chow.Benchmarks.Portable.Wasm` build the same source for Native AOT and WebAssembly. |
| `Chow.Benchmarks.AotCheck` | Whether each library runs at all in a host published with Native AOT. Nothing is timed. |
| `Shared/` | Source the projects above compile in: the small interface every library is measured through, and Chow's implementation of it. |
| `scripts/` | `check_expected.py`, `compare.py` and `aot_check.py`, described below. |

## Running

From the repository root. Build in Release: BenchmarkDotNet refuses a Debug build.

```
dotnet build benchmarks/Chow.Benchmarks.slnx -c Release

# Do the ports agree? Every workload once on every library, checked against the expected result.
dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- verify

# Does CPython agree with the expected results? Use Python 3.11.
python benchmarks/scripts/check_expected.py

# Chow on its own.
dotnet run -c Release --project benchmarks/Chow.Benchmarks -- --filter "*" --artifacts benchmarks/results/chow

# Chow next to the other libraries, one category at a time.
dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- --filter "*Execution*" --artifacts benchmarks/results/comparison
dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- --filter "*Interop*" --artifacts benchmarks/results/comparison
dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- --filter "*Startup*" --artifacts benchmarks/results/comparison

# How much memory each library holds for every set of globals a host keeps.
dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- memory

# Which libraries run under Native AOT.
python benchmarks/scripts/aot_check.py
```

Add `--job short` for a quick pass with wider error bars. Without `--artifacts`, BenchmarkDotNet
writes to `BenchmarkDotNet.Artifacts` in the current folder, which git also ignores.

## Workloads

Each workload is one algorithm written three times, in `Chow.Benchmarks.Workloads/Scripts`, with a
line in `manifest.txt` giving its category, how the host runs it, and its expected result.

| Category | Workloads |
|---|---|
| Execution | `loop_sum`, `fib`, `closure_calls`, `list_fill_sum`, `dict_int_keys`, `dict_str_keys`, `string_build`, `sieve`, `method_calls`, `float_loop`, `collatz`, `top_level_loop` (a loop outside any function), `simulation` (a small battle between two teams: classes, lists, dictionaries and function calls together) |
| Interop | `call_host` (the script calls a C# function), `call_script` (C# calls a script function), `set_run_get` (set two variables, run a precompiled snippet, read the result), `list_in` and `dict_in` (C# builds a list of 100 numbers or a record of five fields and passes it to a script function), `list_out` (C# reads the list of 100 numbers a script function returns) |
| Startup | `startup_tiny` and `startup_program`: fresh globals, compile, run, read the result |

The Python scripts are run by both Chow and IronPython, so they stay inside what both accept: no
augmented assignment, string methods, tuples or inheritance (Chow), and no f-strings (IronPython
implements Python 3.4). Every value stays below 2**53, because Lua 5.2 and JavaScript numbers are
doubles.

## Method

- **Pinned versions.** Every package version is in `Directory.Packages.props`, and `verify` prints
  the versions it loaded.
- **Verified results.** A workload is only timed on a library after that library has returned the
  expected result for it. The expected results are confirmed with CPython by `check_expected.py`.
- **Default options, documented usage.** Each library runs with its default options. Scripts are
  precompiled where the library supports it: a `ChowProgram`, IronPython's `CompiledCode`, a
  loaded MoonSharp chunk, a prepared Jint script.
- **Fresh globals** means the smallest unit each library offers for keeping scripts apart: a Chow
  scope, an IronPython scope, a MoonSharp `Script`, a Jint `Engine`. IronPython's process-wide
  engine is created once and is not part of any measurement; `verify` prints how long it takes.
- **Host functions** are registered as plain .NET delegates, the way each library's documentation
  shows first. MoonSharp and Jint also have lower-level callback types that skip argument
  conversion. Those are not used.
- **Lists and records** are passed as the type the library's own scripts create, filled from the
  host's numbers on every call: `ChowList` and `ChowDict`, IronPython's `PythonList` and
  `PythonDictionary`, a MoonSharp `Table`, Jint's `JsArray` and `JsObject`. IronPython scripts can
  also use a C# list directly, and Jint shows a C# array as a live view by default. Both skip the
  copy, but the script gets a different type, and changing it changes the host's data, so neither
  is used.
- **Memory held** (`memory`) is how much the managed heap grows for each of 250 sets of globals
  that are all kept. `empty` ones have run `startup_tiny` and `loaded` ones `startup_program`. The
  compiled script is shared between them where the library allows it, which MoonSharp doesn't.
  Machine code generated for a script isn't on the managed heap, so it isn't counted.
- **Different languages.** IronPython runs the same source as Chow. MoonSharp and Jint run the
  same algorithm in Lua and JavaScript, which is not the same program: read those rows as "this
  task in that library's language", not as one interpreter against another.
- **Same path for everyone.** Every library is driven through the same small interface
  (`Shared/EngineAdapter.cs`), so each pays the same cost for the indirection.
- **No accidental slow paths.** Where one idiom hits a slow path particular to a library and an
  equally ordinary idiom doesn't, the script uses the second, and a comment in the script says
  so. `list_fill_sum.lua` appends by index for that reason: MoonSharp recomputes `#items` on
  every append. `simulation` is loaded once and then called, because running the whole script again
  redefines its class, and IronPython then has to work out every use of the class again.
  Corrections to any port are welcome.
- **Report losses.** A workload stays in the catalog whichever library wins it.

## Dependencies

Referenced only by the projects in this folder.

| Package | Version | Licence | Used by |
|---|---|---|---|
| [BenchmarkDotNet](https://github.com/dotnet/BenchmarkDotNet) | 0.15.8 | MIT | `Chow.Benchmarks`, `Chow.Benchmarks.Comparison` |
| [IronPython](https://ironpython.net/) | 3.4.2 | Apache-2.0 | `Chow.Benchmarks.Comparison`, `Chow.Benchmarks.AotCheck` |
| [MoonSharp](http://www.moonsharp.org/) | 2.0.0 | BSD 3-Clause ([licence file](https://github.com/xanathar/moonsharp/blob/master/LICENSE)) | `Chow.Benchmarks.Comparison`, `Chow.Benchmarks.AotCheck` |
| [Jint](https://github.com/sebastienros/jint) | 4.19.0 | BSD-2-Clause | `Chow.Benchmarks.Comparison`, `Chow.Benchmarks.AotCheck` |

`Chow.Benchmarks.Workloads` and the portable harness reference no packages.

## The portable harness

`Chow.Benchmarks.Portable` times Chow with a `Stopwatch`, so the same source runs where
BenchmarkDotNet doesn't. It prints one line per row: a set of one-operation loops, `print` to each
kind of console, a scope's first run, every workload (`wl_` rows, per run), and the bytes one small
list, set or dict still holds after its script has finished.

```
dotnet build benchmarks/Chow.Benchmarks.Portable -c Release

benchmarks/Chow.Benchmarks.Portable/bin/Release/net10.0/Bench.exe           # CoreCLR
benchmarks/Chow.Benchmarks.Portable/bin/Release/net48/Bench.exe             # .NET Framework, 32-bit
mono benchmarks/Chow.Benchmarks.Portable/bin/Release/net48/Bench.exe        # Mono, Unity's included

dotnet publish benchmarks/Chow.Benchmarks.Portable.Aot -c Release -o <folder>     # then <folder>/Bench.exe
dotnet publish benchmarks/Chow.Benchmarks.Portable.Wasm -c Release -o <folder>    # then node <folder>/wwwroot/main.mjs
```

`Bench [n] [reps]` sets the loop length and how many times each measurement is repeated (the
fastest is reported). `BENCH_ONLY=name,name` in the environment runs only those rows. For steadier
CoreCLR timings set `DOTNET_TieredCompilation=0`, and say so beside any figure: ratios differ
between JIT settings.

### Comparing two builds of Chow

Build the harness once against a `Chow.dll` saved earlier and once against the current source, each
into its own folder, then let `compare.py` run them alternately:

```
dotnet build benchmarks/Chow.Benchmarks.Portable -c Release -p:ChowDll=<path to the saved Chow.dll> --artifacts-path <before folder>
dotnet build benchmarks/Chow.Benchmarks.Portable -c Release --artifacts-path <after folder>

python benchmarks/scripts/compare.py "<label>" 4 200000 20 -- <before folder>/bin/Chow.Benchmarks.Portable/release_net10.0/Bench.exe -- <after folder>/bin/Chow.Benchmarks.Portable/release_net10.0/Bench.exe
```

The ratio column is before / after, so above 1.00x means the newer build is faster. The harness
prints an id for the `Chow.dll` it loaded, and `compare.py` stops if both sides report the same
one.

## The Native AOT check

`aot_check.py` publishes `Chow.Benchmarks.AotCheck` four times with Native AOT, once per library,
runs each, and prints whether it published, how many distinct trim and AOT warnings the library
caused, and how many of the workloads gave the expected result. It uses default publish settings
with no trimmer hints, so it shows what a host gets before any library-specific configuration.

## Adding a workload

1. Write `Scripts/<name>.py`, `.lua` and `.js` in `Chow.Benchmarks.Workloads`. A script that is
   run by the `Script` driver leaves its result in the global `result`, and is run many times in
   the same globals. `WorkloadDriver` in `Workload.cs` says what each other driver expects.
2. Add its line to `manifest.txt` with an expected result of 0, run
   `python benchmarks/scripts/check_expected.py`, and put the value CPython prints in the manifest.
3. Run `verify`. Every library has to give that value.
