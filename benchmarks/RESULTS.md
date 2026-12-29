# Benchmark results

Measured on one machine. Read [Method](README.md#method) first: it says what is and isn't being
compared.

- **Date:** 2026-12-27.
- **Chow:** commit `abf1cae` (version 0.2.0), with the benchmark projects and scripts as they were
  committed with this file.
- **Other libraries:** IronPython 3.4.2, MoonSharp 2.0.0, Jint 4.19.0, each with default options.
- **Machine:** AMD Ryzen 5 5600X, Windows 11, .NET 10.0.9 (x64, RyuJIT), BenchmarkDotNet 0.15.8.
- **Job:** `--launchCount 3 --warmupCount 5 --iterationCount 8 --iterationTime 200`, except where
  the next section says otherwise.

## How far to trust these figures

- **Treat two figures within about 1.4 times of each other as level.** That is the most that any
  one library's time for the same script moved between two runs on the same day, startup aside.
- **The startup figures are the least steady.** For `startup_program` the same library measured 1.5
  to 2.2 times apart between runs, Chow included. They were measured three times, the third time
  with `--warmupCount 25 --iterationCount 10`, because IronPython was still getting faster after
  five warm-up iterations.
- **`dict_str_keys` and `string_build` were measured twice**, because they were among the noisiest
  rows. Everything else outside the startup table was measured once.
- **Where a row was measured more than once, each library gets its lowest figure**, and all four
  were measured the same number of times.
- **Most standard deviations were under 10% of the mean.** Those above 15%: IronPython on
  `dict_str_keys` (18%), Jint on `simulation` (17%), MoonSharp on `startup_program` (16%), and
  Chow's own `int_near_64_bits` in the last table (22%).
- **IronPython runs the same source as Chow.** MoonSharp and Jint run the same algorithm written in
  Lua and JavaScript, which is a different program.
- **IronPython compiles scripts to .NET IL**, which the JIT turns into machine code. Chow,
  MoonSharp and Jint are interpreters.
- The scripts are small and were written for this repository. Corrections to any port are welcome.

In each table of times, the figure in brackets is that library's time as a multiple of Chow's:
below 1.00x it was faster than Chow, above it slower.

## Execution

Time for one run of a precompiled script. For `simulation`, one call of a function in a script that
has already been loaded.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `loop_sum` | 21.3 ms | 4.60 ms (0.22x) | 33.8 ms (1.58x) | 15.6 ms (0.73x) |
| `fib` | 10.0 ms | 2.45 ms (0.25x) | 11.6 ms (1.16x) | 10.7 ms (1.07x) |
| `closure_calls` | 19.0 ms | 3.50 ms (0.18x) | 20.7 ms (1.09x) | 22.1 ms (1.16x) |
| `list_fill_sum` | 10.8 ms | 6.12 ms (0.57x) | 42.0 ms (3.9x) | 11.2 ms (1.04x) |
| `dict_int_keys` | 5.33 ms | 2.87 ms (0.54x) | 15.3 ms (2.9x) | 5.57 ms (1.04x) |
| `dict_str_keys` | 4.67 ms | 4.55 ms (0.97x) | 11.5 ms (2.5x) | 4.69 ms (1.00x) |
| `string_build` | 6.45 ms | 5.09 ms (0.79x) | 7.20 ms (1.12x) | 2.97 ms (0.46x) |
| `sieve` | 13.3 ms | 3.27 ms (0.25x) | 40.9 ms (3.1x) | 9.93 ms (0.75x) |
| `method_calls` | 16.0 ms | 8.60 ms (0.54x) | 27.0 ms (1.69x) | 15.7 ms (0.98x) |
| `float_loop` | 15.6 ms | 3.16 ms (0.20x) | 22.6 ms (1.45x) | 13.2 ms (0.84x) |
| `collatz` | 40.2 ms | 4.89 ms (0.12x) | 56.7 ms (1.41x) | 11.9 ms (0.29x) |
| `top_level_loop` | 17.9 ms | 12.3 ms (0.68x) | 21.1 ms (1.18x) | 12.5 ms (0.70x) |
| `simulation` | 7.97 ms | 2.92 ms (0.37x) | 17.2 ms (2.2x) | 11.5 ms (1.44x) |

Memory allocated by one run.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `loop_sum` | 904 B | 18.3 MB | 54.9 MB | 18.1 MB |
| `fib` | 12.7 MB | 688 B | 35.4 MB | 3.07 MB |
| `closure_calls` | 15.3 MB | 6.81 MB | 50.4 MB | 7.19 MB |
| `list_fill_sum` | 6.82 MB | 7.28 MB | 36.3 MB | 7.53 MB |
| `dict_int_keys` | 2.58 MB | 3.94 MB | 15.8 MB | 5.41 MB |
| `dict_str_keys` | 3.41 MB | 3.11 MB | 10.9 MB | 3.72 MB |
| `string_build` | 5.86 MB | 4.00 MB | 14.3 MB | 2.97 MB |
| `sieve` | 3.79 MB | 4.48 MB | 46.4 MB | 3.54 MB |
| `method_calls` | 15.6 MB | 6.88 MB | 56.5 MB | 4.40 MB |
| `float_loop` | 944 B | 9.24 MB | 57.3 MB | 11.5 MB |
| `collatz` | 751 KB | 2.42 MB | 124 MB | 343 KB |
| `top_level_loop` | 640 B | 6.07 MB | 36.6 MB | 5.00 MB |
| `simulation` | 4.28 MB | 309 KB | 38.6 MB | 529 KB |

## Host interop

Time for the whole loop: 50,000 calls from the script to a C# function (`call_host`), 10,000 calls
from C# to a script function (`call_script`), 10,000 rounds of setting two variables, running a
precompiled snippet and reading the result (`set_run_get`), 1,000 lists of 100 numbers built in C#
and passed to a script function (`list_in`), 1,000 lists of 100 numbers returned by a script
function and read in C# (`list_out`), and 10,000 records of five fields built in C# and passed to a
script function (`dict_in`).

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `call_host` | 7.08 ms | 1.85 ms (0.26x) | 15.0 ms (2.1x) | 8.99 ms (1.27x) |
| `call_script` | 2.49 ms | 0.37 ms (0.15x) | 2.27 ms (0.91x) | 2.34 ms (0.94x) |
| `set_run_get` | 2.87 ms | 3.56 ms (1.24x) | 3.20 ms (1.12x) | 3.18 ms (1.11x) |
| `list_in` | 11.8 ms | 1.97 ms (0.17x) | 24.9 ms (2.1x) | 7.97 ms (0.67x) |
| `list_out` | 15.3 ms | 3.13 ms (0.20x) | 21.3 ms (1.39x) | 8.58 ms (0.56x) |
| `dict_in` | 6.52 ms | 2.76 ms (0.42x) | 6.32 ms (0.97x) | 3.07 ms (0.47x) |

Memory allocated by the whole loop.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `call_host` | 10.3 MB | 3.41 MB | 31.7 MB | 7.67 MB |
| `call_script` | 7.93 MB | 936 KB | 6.26 MB | 2.81 MB |
| `set_run_get` | 6.71 MB | 1.36 MB | 10.1 MB | 5.36 MB |
| `list_in` | 26.7 MB | 5.79 MB | 87.2 MB | 3.27 MB |
| `list_out` | 23.8 MB | 4.68 MB | 52.6 MB | 2.33 MB |
| `dict_in` | 16.6 MB | 11.0 MB | 22.9 MB | 2.75 MB |

## Startup

Fresh globals, compile, run, read the result. `startup_program` is a 65-line script.

| Workload | Chow | IronPython | MoonSharp | Jint |
|---|---:|---:|---:|---:|
| `startup_tiny` | 1.42 us | 18.3 us (13x) | 1,820 us (1,300x) | 2.39 us (1.68x) |
| `startup_program` | 37.9 us | 1,042 us (27x) | 1,566 us (41x) | 143 us (3.8x) |

Two costs are outside these figures or inside them in a way worth knowing:

- IronPython's process-wide engine is created once and is not counted. Creating it took about half
  a second.
- MoonSharp's figures include creating a `Script` with its default modules, which is its unit of
  fresh globals. A host that keeps one `Script` and reuses it does not pay that on every run.

## Memory held

Managed memory held for each set of globals a host keeps, from the `memory` command. `Empty` ones
have run a one-line script, `Loaded` ones the 65-line `startup_program`. Chow, IronPython and Jint
share one compiled script between all of them, and MoonSharp loads it into each. Machine code that
IronPython generates for a script is not on the managed heap and is not counted.

| Library | Empty | Loaded |
|---|---:|---:|
| Chow | 1.95 KB | 2.88 KB |
| IronPython | 1.25 KB | 7.25 KB |
| MoonSharp | 2.20 MB | 2.25 MB |
| Jint | 8.38 KB | 50.8 KB |

## Native AOT

Each library published in a console program with `PublishAot` and default settings, with no trimmer
configuration, then run on all 21 workloads. A library that fails here may work once the host adds
the configuration that library documents. The warnings depend on which parts of a library the
benchmark uses: passing lists and records raised IronPython's count from 26 and left the others
unchanged.

| Library | Published | Distinct trim and AOT warnings | Workloads giving the expected result |
|---|---|---:|---|
| Chow | yes | 0 | 21 of 21 |
| IronPython | yes | 342 | 0 of 21: the engine could not be created |
| MoonSharp | yes | 22 | 17 of 21: the three that use `setmetatable` and `list_in`, which uses `ipairs`, failed with "attempt to call a nil value" |
| Jint | yes | 113 | 21 of 21 |

## Chow only

From `Chow.Benchmarks`. `Compile` compiles the `startup_program` script. `ScopeFirstRun` is the
first run of a new scope, which installs the built-ins. Each `Print` row is 1,000 calls to `print`
with two arguments. The rows in lower case are scripts that use features the shared workloads
can't.

| Benchmark | Mean | Allocated |
|---|---:|---:|
| `Compile` | 33.1 us | 108 KB |
| `ScopeFirstRun` | 0.57 us | 3.62 KB |
| `PrintToNullConsole` | 102 us | 95.9 KB |
| `PrintToWriterConsole` | 99.0 us | 95.9 KB |
| `PrintToHostConsole` | 108 us | 134 KB |
| `big_int` | 297 us | 161 KB |
| `fstring` | 5.94 ms | 4.03 MB |
| `int_near_64_bits` | 11.3 ms | 7.63 MB |
| `iterate_dict` | 3.78 ms | 2.58 MB |
| `iterate_list` | 3.79 ms | 3.00 MB |
| `set_algebra` | 5.23 ms | 30.5 MB |
| `slices` | 703 us | 1.10 MB |
