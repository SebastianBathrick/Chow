# Differences from CPython

Chow runs a subset of Python 3. This file lists the known places where the same code gives a
different result under Chow than under CPython, whether Chow doesn't support something yet or
supports it but behaves differently.

Every example was run through both Chow and CPython 3.11.0 (64-bit, Windows) on 2026-10-17,
except the rows added or changed and run on 2026-12-25: `//` and `abs()` at the integer limit,
float `%`, repeating a sequence, the length of a range, and the rows that involve a built-in
function, type or method as a value (hashing one, its repr, attribute and subscript errors on a
type, `iter` with two arguments, `int` with a base and conversion error messages) and `input()`
at the end of input.
On 2026-12-26 ints stopped being limited to 64 bits. The rows that described wrapping were removed,
and these were added or changed and run that day: `**` and `range()` at their size limits, the
4300-digit limit, `int()` of underscored or non-ASCII digits, int with float in `==`, ordering and
`/`, `0 ** -1`, `round()` of a float with negative digits, range lengths, list indexes and slice
bounds past 32 bits, a bool as an index, `pop()` on an empty list, and `is` between equal ints.
The rows on float output and on `float()` of a string past the float range were run on .NET 10,
.NET Framework 4.8 and Unity's Mono that day, and `round()` of a float with `None` on .NET 10.
Chow errors are shown the way the host receives them, as `ErrorName: message`. The `on line N`
suffix is left out.

## Status key

| Status | Meaning |
|---|---|
| **By design** | Deliberate. Matching CPython is impossible or not useful for an embedded interpreter. Not expected to change. |
| **Value model** | Follows from how Chow stores values: UTF-16 strings, 64-bit ranges, and the most a .NET string, list or `BigInteger` holds. Changing it means redesigning the type involved. |
| **Planned** | On the current roadmap. |
| **Not supported** | Missing for now. Could be added. |
| **Bug** | Chow gives the wrong result or message and should be fixed. |

## Syntax

`del`, `import` and `yield` aren't keywords in Chow, so it parses them as names. That's why they
fail with `NameError` rather than `SyntaxError`.

| Feature | Example | Chow | Status |
|---|---|---|---|
| Conditional expressions | `1 if c else 2` | `SyntaxError` | Not supported |
| `lambda` | `lambda x: x` | `SyntaxError` | Not supported |
| Comprehensions | `[x for x in y]` | `SyntaxError` | Not supported |
| Tuples and unpacking | `(1, 2)`, `a, b = 1, 2` | `SyntaxError` | Not supported |
| Augmented assignment | `x += 1` | `SyntaxError` | Not supported |
| Chained assignment | `a = b = 1` | `SyntaxError` | Not supported |
| Default parameters, keyword arguments, `*args`, `**kwargs` | `def f(x=1)`, `f(x=1)` | `SyntaxError` | Not supported |
| Exceptions: `try`/`except`/`finally`, `raise`, `assert` | `try:` | `SyntaxError` (the keywords are reserved but not parsed) | Not supported |
| `with` | `with open('x') as f:` | `SyntaxError` (reserved keyword) | Not supported |
| `del` | `del d['a']` | `NameError: name 'del' is not defined` | Not supported |
| `import` | `import math` | `NameError: name 'import' is not defined` | Not supported |
| Generators | `yield 1` | `NameError: name 'yield' is not defined` | Not supported |
| Decorators | `@d` | `SyntaxError: Unexpected character '@'` | Not supported |
| `while`/`else` | `while c: ... else: ...` | `SyntaxError` (`for`/`else` works) | Not supported |
| Assignment expressions | `(n := 3)` | `SyntaxError` | Not supported |
| Semicolons | `a = 1; b = 2` | `SyntaxError: Unexpected character ';'` | Not supported |
| Statements on one line with nothing between them | `x = 1 y = 2`, `x = 1 2` | runs each statement. CPython raises `SyntaxError: invalid syntax` | Bug |
| Backslash line continuation | `1 + \` | `SyntaxError: Unexpected character '\'` (lines continue fine inside brackets) | Not supported |
| Unary `+` | `+1` | `SyntaxError` | Not supported |
| `~`, `<<`, `>>` | `~5`, `1 << 2` | `SyntaxError` | Not supported |
| Slice assignment | `a[0:1] = [9]` | `SyntaxError: slice assignment is not supported` | Not supported |
| `for` targets other than a plain name | `for p.x in items:` | `SyntaxError` | Not supported |
| Class inheritance | `class B(A):` | `SyntaxError` | Not supported |

## Literals

| Feature | Example | Chow | Status |
|---|---|---|---|
| Float exponents | `1e3` | `NameError: name 'e3' is not defined` (read as `1` followed by a name) | Not supported |
| Hex, octal and binary integers | `0x1F`, `0b101` | `NameError: name 'x1F' is not defined` | Not supported |
| Underscores in numbers | `1_000` | `NameError: name '_000' is not defined` | Not supported |
| Triple-quoted strings | `'''a'''` | `''`, with no error: read as the adjacent literals `''`, `'a'` and `''` (see the next row). Across lines, `SyntaxError: Unterminated string literal` | Not supported |
| Adjacent string literals | `x = 'a' 'b'` | `x` is `'a'`, with no error. The later literals run as separate statements (see "Statements on one line" below), so CPython's `'ab'` never forms | Bug |
| Raw and bytes strings | `r'a\n'`, `b'a'` | `NameError: name 'r' is not defined` | Not supported |
| `\x`, `\u`, `\U`, `\N{...}` and octal escapes | `'\x41'` | `SyntaxError: Unknown escape sequence '\x'`. Only `\n \t \r \\ \' \" \0 \a \b \f \v` are supported. | Not supported |
| Unrecognized escapes | `'\d'` | `SyntaxError`. CPython keeps the backslash and warns. | Not supported |
| Non-ASCII identifiers | `café = 1` | `SyntaxError: Unexpected character 'é'` | Not supported |
| f-string format specs and conversions | `f'{x:.2f}'`, `f'{x!r}'` | `SyntaxError` | Not supported |

## Numbers

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| `**` whose result could pass 2**31 - 1 bits (256 MB), the most a .NET `BigInteger` holds | `2 ** 1073741824 > 0` | `True`, after building a 128 MB int | `MemoryError`, raised before computing anything whenever the base's bit length times the exponent passes that size | Value model |
| The 4300-digit limit on converting between int and str can't be raised | `str(10 ** 4300)` | `ValueError: Exceeds the limit (4300) for integer string conversion; use sys.set_int_max_str_digits() to increase the limit`, unless the program raised the limit | the same `ValueError`, always. There is no `sys`, though the message names it | By design |
| Float `%` adds the divisor and reduces again, which loses precision | `0.1 % 3.0`, `5.0 % (10.0 ** 308 * 10.0)` | `0.1`, `5.0` | `0.10000000000000009`, `NaN.0` | Bug |
| `int()` of a string with underscores or non-ASCII digits | `int('1_000')`, `int('٣')` | `1000`, `3` | `ValueError: invalid literal for int() with base 10: '1_000'`, and the same for `'٣'` | Not supported |
| `==` and ordering between a 64-bit int and a float above 2**53 convert the int to float | `9007199254740993 == 9007199254740992.0`, `9007199254740993 > 9007199254740992.0` | `False`, `True` | `True`, `False` (an int past 64 bits compares exactly, and so do dict keys) | Bug |
| `/` between two 64-bit ints divides them as floats, which rounds twice above 2**53 | `9007199254740993 / 3` | `3002399751580331.0` | `3002399751580330.5` (correctly rounded when either int is past 64 bits) | Bug |
| Exponent letter in float output | `str(10.0 ** 17)` | `1e+17` | `1E+17` | Bug |
| Float output has 15 significant digits on .NET Framework and Unity's Mono | `str(0.1 + 0.2)`, `str(-0.0)`, `str(1000000000000000.0)` | `0.30000000000000004`, `-0.0`, `1000000000000000.0` | The same on .NET 10. On .NET Framework 4.8 and Unity's Mono: `0.3`, `0.0`, `1E+15`. Only the text differs: `0.1 + 0.2 == 0.3` is `False` on each | Bug |
| Floats from 1e16 up to 1e17 | `str(10.0 ** 16)` | `1e+16` | `10000000000000000.0` | Bug |
| Infinity and NaN output | `str(10.0 ** 308 * 10.0)`, `str(float('nan'))` | `inf`, `nan` | `Infinity.0`, `NaN.0` | Bug |
| Parsing infinity | `float('inf')` | `inf` | `ValueError: could not convert string to float: 'inf'` | Bug |
| `float()` of a string of digits past the float range | `float('1' * 400)` | `inf` | `Infinity.0` on .NET 10. On .NET Framework 4.8 and Unity's Mono: `ValueError: could not convert string to float: '111…'` | Bug |
| Float overflow in `**` | `10.0 ** 400` | `OverflowError` | `Infinity.0` | Bug |
| Complex numbers | `(-8) ** (1 / 3)` | a `complex` | `NaN.0` | Not supported |
| `ZeroDivisionError` messages | `1 // 0`, `1 % 0`, `1.0 // 0.0`, `0 ** -1` | `integer division or modulo by zero`, `integer modulo by zero`, `float floor division by zero`, `0.0 cannot be raised to a negative power` | `division by zero` for all | Bug |
| `round()` with digits | `round(2.675, 2)` | `2.67` (2.675 is stored as 2.67499…) | `2.68` | Bug |
| `round()` of a float with `None` for the digits | `round(2.5, None)` | `2` | `TypeError: Cannot convert NoneType to int` (`round(2, None)`, of an int, is `2`) | Bug |
| `round()` of a float with negative digits | `round(1234.5, -2)` | `1200.0` | The host gets a .NET `System.ArgumentOutOfRangeException`, not a Chow error. (`round()` of an int with negative digits works: `round(1234, -2)` is `1200`.) | Bug |
| Attributes on numbers | `(1).real` | `1` | `AttributeError` | Not supported |

## Strings

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| String methods | `'abc'.upper()` | `'ABC'` | `AttributeError` (strings have no methods) | Not supported |
| Indexing and slicing | `'abc'[0]`, `'abc'[0:2]` | `'a'`, `'ab'` | `TypeError: 'str' object is not subscriptable` | Not supported |
| Substring `in` | `'a' in 'abc'` | `True` | `TypeError: argument of type 'str' is not iterable` | Not supported |
| `%` formatting and `.format()` | `'%d' % 5` | `'5'` | `TypeError` / `AttributeError` | Not supported |
| Length and iteration count UTF-16 units, not code points | `len('😀')` | `1` | `2` | Value model |
| Ordering compares UTF-16 units | `'😀' > '！'` | `True` | `False` (only characters above U+FFFF compared with U+E000–U+FFFF differ) | Value model |

## Collections

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| Ordering comparisons on lists | `[1] < [2]` | `True` | `TypeError` | Not supported |
| List methods beyond append, clear, insert, pop, remove, reverse | `a.sort()`, `a.index(x)`, `a.count(x)`, `a.extend(b)`, `a.copy()` | works | `AttributeError` | Not supported |
| Dict methods beyond clear, get, keys, pop, setdefault, update, values | `d.items()`, `d.copy()`, `d.popitem()`, `dict.fromkeys(k)` | works | `AttributeError` (`items()` needs tuples) | Not supported |
| `dict_keys.mapping`, `dict_values.mapping` | `d.keys().mapping` | a `mappingproxy` | `AttributeError` | Not supported |
| Sets holding `None` or NaN | `str(set([None, 1, 2, 9]))` | `{1, 2, None, 9}` (CPython 3.11 hashes `None` and NaN by memory address, so this can vary) | `{None, 1, 2, 9}` | By design |
| Constant set literals with strings CPython had already interned (see below) | `str({'count', 'zork', 'plugh', 'xyzzy'})` | `{'count', 'plugh', 'xyzzy', 'zork'}` | `{'count', 'zork', 'xyzzy', 'plugh'}` | By design |
| Range indexing, slicing and `in` | `range(5)[2]`, `2 in range(5)` | `2`, `True` | `TypeError` | Not supported |
| Range equality | `range(3) == range(3)` | `True` | `False` (compares identity) | Bug |
| A range holds 64-bit ints | `range(2 ** 64)` | `range(0, 18446744073709551616)` | `OverflowError: Python int too large to convert to C ssize_t` | Value model |
| Length of a range with more than 2**31 - 1 values is cut to 32 bits | `len(range(2 ** 31))`, `len(range(2 ** 32 + 5))`, `len(range(-9223372036854775807 - 1, 0, 1))` | `2147483648`, `4294967301`, `OverflowError: Python int too large to convert to C ssize_t` | `-2147483648`, `5`, `0` | Bug |
| A list index or slice bound from 2**31 to 2**63 - 1 is cut to 32 bits | `[1, 2, 3][4294967296]`, `[1, 2, 3][4294967296:]`, `[1, 2, 3][::4294967296]` | `IndexError: list index out of range`, `[]`, `[1]` | `1`, `[1, 2, 3]`, `ValueError: slice step cannot be zero` (an int past 64 bits is handled as in CPython) | Bug |
| A bool as a list index or a `range()` argument | `[1, 2, 3][True]`, `range(True)` | `2`, `range(0, 1)` | `TypeError: list indices must be integers, not bool`, `TypeError: 'bool' object cannot be interpreted as an integer` | Bug |
| `pop()` on an empty list reports that before a bad argument | `[].pop('a')`, `[].pop(2 ** 64)` | `TypeError: 'str' object cannot be interpreted as an integer`, `OverflowError: Python int too large to convert to C ssize_t` | `IndexError: pop from empty list` for both | Bug |
| Repeating a string or list past 2**31 - 1 items, the most a .NET string or list holds | `'a' * 3000000000`, `'ab' * 9223372036854775807` | a 3 GB string when there is memory for it, `OverflowError: repeated string is too long` | `MemoryError` for both | Value model |
| Hashing ranges, functions, classes, instances and built-ins | `{range(3): 1}`, `{f: 1}`, `{P(): 1}`, `{len: 1}`, `{int: 1}`, `{[].append: 1}` | works | `TypeError: unhashable type` | Not supported |
| Containers check identity before `==` | `x = float('nan')` then `[x] == [x]`, `x in [x]` | `True`, `True` | `False`, `False` | Bug |
| Self-referencing containers | `a = [1]` then `a.append(a)` then `str(a)` or `a == a` | `[1, [...]]`, `True` | **Crashes the host process** with an uncatchable `StackOverflowException`. A dict holding its own `values()` view does the same. | Bug |

Changing a dict while iterating it matches CPython exactly: when it raises
`RuntimeError: dictionary changed size during iteration` (or `keys changed`), and which keys are
yielded first. Chow models CPython 3.11's dict internals as built on 64-bit platforms. Other
CPython versions, or 32-bit builds, may size tables differently and so give different results in
those edge cases. (By design.)

Sets are ordered exactly as in 64-bit CPython 3.11 run with `PYTHONHASHSEED=0`. Chow uses
CPython's hash functions, including SipHash-1-3 for strings, and models its set table. By default
CPython randomizes string hashes, so there a set of strings is ordered differently from run to run.
Sets of numbers are ordered the same either way. (By design.)

A set literal of three or more constants, such as `{'a', 'b', 'c'}`, is one exception. CPython
compiles it to a frozenset constant and rebuilds that constant once more when any of its strings
had already been interned, which can change the order. Only strings made of ASCII letters, digits
and underscores are interned. Chow knows which strings are interned in two cases: names used in the
program, and the single characters CPython interns at startup. It doesn't know about the many longer
names CPython interns at startup, such as `count` or `name`. Nor does it know about strings interned
by code that ran earlier in the same CPython process, such as an earlier input in the REPL. (By design.)

## Built-in functions

Chow has `print`, `input`, `len`, `abs`, `round`, `min`, `max`, `range`, `iter`, `next`,
`reversed` and the type constructors `int`, `float`, `str`, `bool`, `list`, `dict`, `set` and
`frozenset`. Any other built-in raises `NameError`.

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| Other built-ins | `type`, `isinstance`, `sum`, `sorted`, `enumerate`, `zip`, `map`, `filter`, `any`, `all`, `chr`, `ord`, `repr`, `hash`, `id`, `open` | available | `NameError` | Not supported |
| Keyword arguments to built-ins | `print(1, 2, sep='-')`, `min(a, key=abs)` | works | `SyntaxError` (no keyword arguments anywhere) | Not supported |
| `iter(callable, sentinel)` | `iter(f, None)`, `iter()` | a `callable_iterator`, `TypeError: iter expected at least 1 argument, got 0` | `TypeError: iter expected 1 argument, got 2`, `TypeError: iter expected 1 argument, got 0` | Not supported |
| `int(x, base)` and `str(bytes, encoding)` | `int('ff', 16)`, `str(1, 2)` | `255`, `TypeError: str() argument 'encoding' must be str, not int` | `TypeError: int() takes at most 1 argument (2 given)`, `TypeError: str() takes at most 1 argument (2 given)` | Not supported |
| `clear()` | `clear()` | `NameError` | clears the run's console | By design (Chow-only) |
| `input()` at the end of input | `input()` with nothing left to read | `EOFError: EOF when reading a line` | returns `''` | By design |
| Conversion error messages | `int([])`, `float([])` | `int() argument must be a string, a bytes-like object or a real number, not 'list'`, `float() argument must be a string or a real number, not 'list'` | `Cannot convert list to int`, `Cannot convert list to float` | Bug (wording) |

## Functions, scope and classes

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| Reading a local before it's assigned | `x = 1`, then `def f(): y = x; x = 2` | `UnboundLocalError` | reads the global `x` | Bug |
| Chained comparisons evaluate the middle operand twice | `1 < f() < 3` | calls `f()` once | calls `f()` twice, so its side effects happen twice | Bug |
| Missing-argument message | `f(1)` for `def f(a, b)` | `f() missing 1 required positional argument: 'b'` | `f() takes 2 positional arguments but 1 were given` | Bug (wording) |
| Recursion limit | runaway recursion | `RecursionError: maximum recursion depth exceeded` | `RecursionError: maximum recursion depth of 1000 exceeded`. Default limit 1000, as in CPython; configurable through `ChowRunSettings`, and host callbacks count toward it. | By design |
| Reprs leave out memory addresses and the module | `str(f)`, `str(P())`, `str(P)`, `str(iter([]))`, `str([].append)` | `<function f at 0x…>`, `<__main__.P object at 0x…>`, `<class '__main__.P'>`, `<list_iterator object at 0x…>`, `<built-in method append of list object at 0x…>` | `<function f>`, `<P object>`, `<class 'P'>`, `<list_iterator object>`, `<built-in method append of list object>` | By design |
| Dunder methods aren't called | `__str__`, `__eq__`, `__len__`, … | used | ignored: `str(P())` gives `<P object>` | Not supported |
| Inheritance, `super()`, decorators such as `@classmethod` | `class B(A):`, `super()`, `@classmethod` | works | `SyntaxError` (`super()` raises `NameError`) | Not supported |
| Class attribute error message | `P.x`, `int.x` | `type object 'P' has no attribute 'x'`, `type object 'int' has no attribute 'x'` | `'P' object has no attribute 'x'`, `'type' object has no attribute 'x'` | Bug (wording) |
| Subscripting a class | `P[0]`, `int[0]` | `type 'P' is not subscriptable`, `type 'int' is not subscriptable` | `'type' object is not subscriptable` for both | Bug (wording) |
| `is` on numbers and bools compares values | `a = int('1000')` then `a is 1000`; `x = 2 ** 64` then `x is x + 0` | `False` for both (int caching is a CPython detail) | `True` for both | By design |

## Errors

| Behavior | CPython | Chow | Status |
|---|---|---|---|
| Handling errors in a script | `try`/`except` | none: every error ends the script and reaches the host as a `ChowException` | Not supported |
| `next()` on an exhausted iterator | raises a catchable `StopIteration` | raises `StopIteration`, which a script can't catch. Use `next(it, default)`. | Not supported |
| Error format | traceback | `ErrorName: message on line N` | By design |
| Syntax error messages | describe the code, e.g. `expected ':'`; indentation problems raise `IndentationError` | name Chow's token types, e.g. `expected 'SymbolColon'`; indentation problems raise `SyntaxError: expected 'Indent'` | Bug (wording) |
| Ordering `TypeError` message | `'<' not supported between instances of 'int' and 'str'` | `unsupported operand type(s) for <: 'int' and 'str'` | Bug (wording) |
| Warnings | e.g. `SyntaxWarning` for `x is 1` | none | Not supported |
