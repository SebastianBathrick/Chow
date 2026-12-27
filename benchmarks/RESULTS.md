# Benchmark results

Measured on one machine. Read [Method](README.md#method) first: it says what is and isn't being
compared.

- **Date:** 2026-12-26, and 2026-12-27 for the startup table.
- **Chow:** commit `ed55a88` (version 0.2.0-preview), with the benchmark projects and scripts as
  they were first committed in `38cdb83`.
- **Other libraries:** IronPython 3.4.2, MoonSharp 2.0.0, Jint 4.19.0, each with default options.
- **Machine:** AMD Ryzen 5 5600X, Windows 11, .NET 10.0.9 (x64, RyuJIT), BenchmarkDotNet 0.15.8.

## How far to trust these figures

- **The startup table is from BenchmarkDotNet's full default job. Everything else is from its short
  job** (three warm-up and three measured iterations, one launch). Both ran on a machine that was
  doing other work. In the short job several error bars were as wide as the mean.
  The same MoonSharp workload measured 28 ms in one run and 47 ms in another. Treat any two figures
  within about 1.3 times of each other as level.
- **IronPython runs the same source as Chow.** MoonSharp and Jint run the same algorithm written
  in Lua and JavaScript, which is a different program.
- **IronPython compiles scripts to .NET IL**, which the JIT turns into machine code. Chow,
  MoonSharp and Jint are interpreters.
- **MoonSharp's execution workloads were run twice**, because its port of `list_fill_sum` was
  corrected between the runs (see "No accidental slow paths" in the method). Its execution figures
  are the lower of the two runs, and for `list_fill_sum` the run of the corrected script. Everything
  else was run once.
- The scripts are small and were written for this repository. Corrections to any port are welcome.

In each table, the figure in brackets is that library's time as a multiple of Chow's: below 1.00x
it was faster than Chow, above it slower.

## Execution

Time for one run of a precompiled script.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `loop_sum` | 26.4 ms | 4.10 ms (0.16x) | 28.0 ms (1.06x) | 14.9 ms (0.56x) |
| `fib` | 10.9 ms | 2.51 ms (0.23x) | 10.9 ms (0.99x) | 10.4 ms (0.95x) |
| `closure_calls` | 20.2 ms | 3.30 ms (0.16x) | 24.5 ms (1.22x) | 39.9 ms (1.98x) |
| `list_fill_sum` | 12.6 ms | 6.59 ms (0.52x) | 48.6 ms (3.9x) | 10.3 ms (0.81x) |
| `dict_int_keys` | 6.12 ms | 3.25 ms (0.53x) | 16.0 ms (2.6x) | 5.01 ms (0.82x) |
| `dict_str_keys` | 9.20 ms | 4.15 ms (0.45x) | 11.8 ms (1.28x) | 4.49 ms (0.49x) |
| `string_build` | 11.9 ms | 7.41 ms (0.62x) | 10.1 ms (0.85x) | 3.58 ms (0.30x) |
| `sieve` | 17.4 ms | 4.52 ms (0.26x) | 60.8 ms (3.5x) | 16.5 ms (0.95x) |
| `method_calls` | 21.7 ms | 9.62 ms (0.44x) | 43.0 ms (1.98x) | 26.2 ms (1.21x) |
| `float_loop` | 20.5 ms | 2.56 ms (0.12x) | 20.3 ms (0.99x) | 12.2 ms (0.60x) |
| `collatz` | 46.5 ms | 4.30 ms (0.09x) | 62.3 ms (1.34x) | 11.2 ms (0.24x) |

Memory allocated by one run.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `loop_sum` | 1.05 KB | 18.3 MB | 54.9 MB | 18.1 MB |
| `fib` | 23.2 MB | 688 B | 35.4 MB | 3.07 MB |
| `closure_calls` | 20.6 MB | 6.81 MB | 50.4 MB | 7.19 MB |
| `list_fill_sum` | 6.82 MB | 7.28 MB | 36.3 MB | 7.53 MB |
| `dict_int_keys` | 2.58 MB | 3.94 MB | 15.8 MB | 5.41 MB |
| `dict_str_keys` | 3.41 MB | 3.11 MB | 10.9 MB | 3.72 MB |
| `string_build` | 5.86 MB | 4.00 MB | 14.3 MB | 2.97 MB |
| `sieve` | 3.79 MB | 4.48 MB | 46.4 MB | 3.54 MB |
| `method_calls` | 23.7 MB | 6.88 MB | 56.5 MB | 4.40 MB |
| `float_loop` | 2.05 KB | 9.24 MB | 57.3 MB | 11.5 MB |
| `collatz` | 1.21 MB | 2.42 MB | 124 MB | 343 KB |

## Host interop

Time for the whole loop: 50,000 calls from the script to a C# function (`call_host`), 10,000 calls
from C# to a script function (`call_script`), and 10,000 rounds of setting two variables, running
a precompiled snippet and reading the result (`set_run_get`).

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `call_host` | 12.3 ms | 3.10 ms (0.25x) | 17.4 ms (1.41x) | 8.46 ms (0.69x) |
| `call_script` | 3.66 ms | 0.66 ms (0.18x) | 3.61 ms (0.98x) | 3.50 ms (0.95x) |
| `set_run_get` | 4.12 ms | 3.80 ms (0.92x) | 3.89 ms (0.94x) | 3.47 ms (0.84x) |

Memory allocated by the whole loop.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `call_host` | 10.3 MB | 3.41 MB | 31.7 MB | 7.67 MB |
| `call_script` | 9.77 MB | 936 KB | 6.26 MB | 2.81 MB |
| `set_run_get` | 6.71 MB | 1.36 MB | 10.1 MB | 5.36 MB |

## Startup

Fresh globals, compile, run, read the result. `startup_program` is a 65-line script.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `startup_tiny` | 2.06 us | 26.8 us (13x) | 2,199 us (1,100x) | 3.60 us (1.75x) |
| `startup_program` | 55.9 us | 1,192 us (21x) | 2,988 us (53x) | 195 us (3.5x) |

Two costs are outside these figures or inside them in a way worth knowing:

- IronPython's process-wide engine is created once and is not counted. Creating it took about one
  second.
- MoonSharp's figures include creating a `Script` with its default modules, which is its unit of
  fresh globals. A host that keeps one `Script` and reuses it does not pay that on every run.

## Native AOT

Each library published in a console program with `PublishAot` and default settings, with no
trimmer configuration, then run on all 16 workloads. A library that fails here may work once the
host adds the configuration that library documents.

| Library | Published | Distinct trim and AOT warnings | Workloads giving the expected result |
|---|---|---:|---|
| Chow | yes | 0 | 16 of 16 |
| IronPython | yes | 26 | 0 of 16: the engine could not be created |
| MoonSharp | yes | 22 | 14 of 16: the two that use `setmetatable` failed with "attempt to call a nil value" |
| Jint | yes | 113 | 16 of 16 |

## Chow only

From `Chow.Benchmarks`. `Compile` compiles the `startup_program` script. `ScopeFirstRun` is the
first run of a new scope, which installs the built-ins. Each `Print` row is 1,000 calls to `print`
with two arguments. The rows in lower case are scripts that use features the shared workloads
can't.

| Benchmark | Mean | Allocated |
|---|---:|---:|
| `Compile` | 55.7 us | 107 KB |
| `ScopeFirstRun` | 1.01 us | 3.59 KB |
| `PrintToNullConsole` | 136 us | 95.9 KB |
| `PrintToWriterConsole` | 110 us | 95.9 KB |
| `PrintToHostConsole` | 132 us | 134 KB |
| `big_int` | 0.39 ms | 161 KB |
| `fstring` | 10.0 ms | 4.03 MB |
| `int_near_64_bits` | 18.2 ms | 7.63 MB |
| `iterate_dict` | 7.28 ms | 2.59 MB |
| `iterate_list` | 6.38 ms | 3.00 MB |
| `set_algebra` | 7.17 ms | 30.5 MB |
| `slices` | 1.17 ms | 1.10 MB |
