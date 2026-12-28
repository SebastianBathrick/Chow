# Differential fuzzing against CPython

Chow reproduces CPython 3.11's dict and set internals, so iteration order, which element of two
equal ones survives, and when a mutation during iteration raises, all match CPython exactly. Its
ints grow to any size as CPython's do, and are held in two different ways either side of 64 bits.
It works out a float's text, `float()` of a string and `round()` itself, so that they match
CPython on every runtime. Its imports load, bind and fail as CPython's do, and
`+=` changes a list, set or dict in place where CPython's does. A class body runs as code, and each
name in it is found where CPython finds it.
Unit tests check chosen cases. These scripts check random ones: they generate thousands of
programs, run each through CPython and through Chow, and compare the results.

## Running

```
python tests/Chow.Tests/UtilityPythonScripts/differential_fuzz/fuzz.py
```

This builds `src/Chow` in Release into a temporary folder, runs every gated suite with 2,000
programs each (about a minute and a half), prints a line per suite, and exits with 1 if any program's results
differ. It isn't part of CI.

Requirements:
- **CPython 3.11.** Other versions can legitimately disagree, and the script warns if it finds one.
  It uses the Python that runs it; pass `--python PATH` to use another.
- **PowerShell 7** (`pwsh`) on PATH, which loads Chow and runs the programs.
- **The .NET SDK**, for the build. Pass `--dll PATH` to test an existing `Chow.dll` instead.

Useful options:

| Option | Effect |
|---|---|
| `fuzz.py sets set-algebra` | Run only the named suites |
| `--list` | List the suites |
| `--count N` | Programs per random suite (default 2000) |
| `--seed S` | Repeat a run. Each run prints its seed; by default a new seed is picked |
| `--show N` | Mismatching programs to print per suite (default 2) |
| `--save DIR` | Write each suite's mismatching programs to `DIR/<suite>.txt` |

## Suites

| Suite | What it covers |
|---|---|
| `dicts` | Dict layout and iteration order through literals, `dict()`, `\|`, inserts, pops and `clear()`; views and `reversed()`; `RuntimeError` when the dict changes during iteration |
| `dict-layouts` | Every small case of two layout details: chunked building of literals with 16+ pairs, and the switch from the str-only table kind. Fixed, so `--count` and `--seed` don't apply |
| `sets` | `set()` and `frozenset()` without literals: CPython's hashes (SipHash-1-3 for strings), the table, every non-algebra method, `pop()` order, `RuntimeError` on a size change |
| `set-literals` | Set displays: constant folding, the frozenset constant and its rebuilds, sharing between equal literals, `for` loops over a literal |
| `set-literals-names` | Set displays with strings that CPython may already have interned: names in the program, and single characters |
| `set-literals-classes` | Set displays in programs with classes, holding the text of private names (`_A__x`), class names and names a `from` statement imports. Whether CPython has interned such a string depends on which function, class body or module used the name first and how: as a name, a string constant or a variable |
| `set-algebra` | `\| & - ^` and `< <= > >=` on sets, their methods, `dict_keys` set operations from either side, and `& \| ^` on ints and bools |
| `ints` | Ints near the 64-bit edge and far past it: `+ - * // % **`, `& \| ^`, comparison with ints and floats, `/` and `float()` rounding, `int()` and `str()`, `round()`, ints as dict keys and set members (CPython hashes them modulo 2**61 - 1), constant folding in set displays, slices, and the `OverflowError`, `IndexError` and `ValueError` an int too large for its use raises |
| `floats` | A float's text in `str()`, lists and f-strings; `float()` of decimal text of any length, of text exactly halfway between two floats, and of the names for infinity and NaN; `round()` to a number of digits, with ties; an int beside a float above 2**53 in comparison and `/`; list indexes, slice bounds, `insert` and `pop` positions past 32 bits; ranges of up to 2**64 values in `len()`, `iter()` and `reversed()`; bools as indexes, digit counts and `range()` arguments; the errors each of these raises |
| `modules` | Programs of several modules and packages: every form of `import`, in and out of functions; modules that import each other in circles; importing again after a module failed; what each error says; attributes, identity and names of modules |
| `augmented` | `+=` and the other nine on variables, items and attributes, at module level and in functions, with `global`, `nonlocal` and more than 64 locals; which values change in place; targets worked out once; the errors for values an operator doesn't take; variables and enclosing variables read before they are assigned |
| `classes` | Class bodies with assignments, `+=`, loops, conditions, methods, nested classes and `global` and `nonlocal` declarations, over a few names that are also module variables, variables of the function around the class and a built-in, so that each read shows which variable it reached; private names from inside and outside their class; `__init__` and what it returns, also when it is a built-in, a class or a value that can't be called; `__name__`, `__qualname__`, `__module__` and `__doc__`; `type()` and `__class__` of every kind of value, comparing, calling and assigning them |
| `set-literals-startup` | **Not gated.** Set displays with longer names CPython interns at startup, which Chow can't know about. Reports its match rate (about 97%); see `CPYTHON_DIFFERENCES.md` |

## Results

Each program records what it observes in a global list, `log`. A result is `str(log)`, then `|||`,
then the error that ended the program as `Name: message`, or nothing. So a mismatch can be in the
values, in their order, or in when and how a program fails. A raw .NET exception from Chow shows as
`INTERNAL …` and never matches.

A program of the `classes` suite is one script in the format described next, because that format's
runner gives a script the `__name__` of a main script, which a class takes its `__module__` from.

A program of the `modules` suite is several sources in one text, each under a line such as
`#### module a`, `#### package p`, `#### module p.s` or `#### script`. The scripts run one after another
in one scope, and the result holds each one's error, separated by `; `. `runners.py` imports the
modules from memory in CPython, and `run_chow.ps1` makes a `ChowModule` or `ChowPackage` of each.

## Investigating a mismatch

`--save` writes the mismatching programs to a file. `minimize.py` then shrinks one: it keeps
deleting lines, blocks and list elements while Chow and CPython still disagree.

```
python tests/Chow.Tests/UtilityPythonScripts/differential_fuzz/fuzz.py set-algebra --seed 123 --save fuzz-out
python tests/Chow.Tests/UtilityPythonScripts/differential_fuzz/minimize.py fuzz-out/set-algebra.txt 0
```

The index picks a program in the file (default 0).

## Pitfalls these scripts handle, and why

- **Hash randomization.** CPython randomizes string hashes unless `PYTHONHASHSEED` is set. Chow
  orders sets as CPython does with `PYTHONHASHSEED=0`, so the runner sets it. Never add `-I` or `-E`:
  both make CPython ignore `PYTHONHASHSEED`. Both quietly change every string set's order.
- **One process per program.** CPython interns strings for the life of a process. That decides
  whether it rebuilds a constant frozenset, which can change a set literal's order. Programs that
  share a process, through `exec` for example, can change each other's results. The runner's own
  variables are single letters, which never affect interning.
- **Whole programs.** Each program compiles as one module, as Chow compiles it. Compiling parts
  separately would stop CPython sharing constants between them.
- **Documented differences are avoided, not matched.** The generators don't produce `**`, `%` or
  `//` between floats, ordering comparisons between unorderable types, or wrong method arity.
  Chow differs from CPython on each of these, as `CPYTHON_DIFFERENCES.md` lists.
- **Ints that are too large to print.** CPython won't convert an int of more than 4300 digits to
  text, and a result is the log as text. The `ints` generator runs each assignment itself as it
  writes it, so it knows every variable's value and keeps each one small enough.
- **Floats are compared through their text.** A logged float prints as the shortest digits that
  read back as that float, so two floats that differ at all print differently. The `floats`
  generator also works out each value it writes: it never divides by zero, and never puts a NaN in
  a set or a dict, where CPython hashes it by its address.

- **Modules without a file or a loader.** CPython shows both in a module's repr and in the text of an
  `ImportError`, and Chow's modules have neither. So the runner's modules have no file, and it clears
  the loader once that has done its work.
- **A failed module is not mixed with circular imports.** CPython makes a new module object for the
  next attempt and Chow uses the same one, which shows only if a module got hold of the first object.

## Adding a suite

Write a `gen_<name>.py` module with a `programs(count, seed)` function that returns program source
strings. Each program should start with `log = []` and append what it observes. Then add a `Suite`
for it in `fuzz.py`. Keep generated programs within what Chow supports and away from its documented
differences. Otherwise every program mismatches for a reason that's already known.
