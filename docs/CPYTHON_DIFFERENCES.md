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
4300-digit limit, `int()` and `float()` of text with underscores or outside ASCII, the
`ZeroDivisionError` messages, float truthiness, and `is` between equal ints.
Later that day Chow began to work out a float's text, `float()` of a string and `round()` itself,
and to handle indexes and range lengths past 32 bits. That removed the rows on float output (the
exponent letter, the digits on .NET Framework and Mono, 1e16, infinity and NaN), `float('inf')`,
`float()` past the float range, `round()` with digits, with `None` and with negative digits, int
with float above 2**53 in `==`, ordering and `/`, range lengths, list indexes and slice bounds
past 32 bits, a bool as an index or a `range()` argument, and `pop()` on an empty list. Each
removed example was run through both interpreters first, and float text, `float()` and `round()`
were compared with CPython on .NET 10, .NET Framework 4.8 and Unity's Mono. The rows on float `%`,
float `**` overflow and complex results were run again, because Chow now prints `nan` and `inf`.
On 2026-12-27 Chow got modules and packages. The `import` row was removed, and the rows that mention
modules were added and run that day, with modules that have no file in either interpreter.
The rows on float `//`, the last digit of a float `**`, and recursion between a script and the host
in a Unity player were added and run that day too, the last two in Windows players built with Unity 6000.5.
The row on range equality was removed the same day. Instances, classes and functions, which were never
equal to themselves and had no row, were corrected with it.
Later that day Chow got `+=` and the other nine augmented assignments, and began to raise an error for a
variable that is read before it is assigned. The rows on both were removed. The rows on class variables,
on `global` in an enclosing function, on enclosing functions with more than 64 variables, on a late
`global`, and on the `TypeError` for joining or repeating a sequence were added and run.
On 2026-12-28 the errors for a missing colon and for brackets that don't match became CPython's, and the
rows on scripts with more than one syntax error and on errors inside an f-string were added and run.
The same day a class body began to run as code, private names began to be mangled, and Chow got `type()`,
`__class__` and the names of classes. The rows on `+=` and `import` in a class body and on a class variable
set from a function's variable were removed, and `type` left the row on missing built-ins. These were added
and run: `type()` with three arguments, the types that can't be called, the type of a host's value,
attributes of functions, other attributes of a class, an `__init__` that isn't a function, `__class__` in a
method, a name in an f-string under a `global` declaration, assigning to an attribute of a literal, and a
private name's text in a set literal. Invalid `global` and `nonlocal` declarations are now reported as
CPython reports them: the same one when a program has several, on the same line, and a declaration
repeated after an assignment is an error. The row on `global x` after `x` was both assigned and read was
removed, and the row on the recursion limit now says how the count differs. Later that day the row on
an `__init__` that isn't a function was removed, because Chow now calls whatever a class holds there,
and the paragraph on a private name's text in a set literal was rewritten: Chow follows CPython there
except for text that only unreachable code holds.
Chow errors are shown the way the host receives them, as `ErrorName: message`. The `on line N` and
`in <module>` suffixes are left out.

## Status key

| Status | Meaning |
|---|---|
| **By design** | Deliberate. Matching CPython is impossible or not useful for an embedded interpreter. Not expected to change. |
| **Value model** | Follows from how Chow stores values: UTF-16 strings, 64-bit ranges, and the most a .NET string, list or `BigInteger` holds. Changing it means redesigning the type involved. |
| **Planned** | On the current roadmap. |
| **Not supported** | Missing for now. Could be added. |
| **Bug** | Chow gives the wrong result or message and should be fixed. |

## Syntax

`del` and `yield` aren't keywords in Chow, so it parses them as names. That's why they fail with
`NameError` rather than `SyntaxError`.

| Feature | Example | Chow | Status |
|---|---|---|---|
| Conditional expressions | `1 if c else 2` | `SyntaxError` | Not supported |
| `lambda` | `lambda x: x` | `SyntaxError` | Not supported |
| Comprehensions | `[x for x in y]` | `SyntaxError` | Not supported |
| Tuples and unpacking | `(1, 2)`, `a, b = 1, 2` | `SyntaxError` | Not supported |
| Chained assignment | `a = b = 1` | `SyntaxError` | Not supported |
| Default parameters, keyword arguments, `*args`, `**kwargs` | `def f(x=1)`, `f(x=1)` | `SyntaxError` | Not supported |
| Exceptions: `try`/`except`/`finally`, `raise`, `assert` | `try:` | `SyntaxError` (the keywords are reserved but not parsed) | Not supported |
| `with` | `with open('x') as f:` | `SyntaxError` (reserved keyword) | Not supported |
| `del` | `del d['a']` | `NameError: name 'del' is not defined` | Not supported |
| `import *` | `from m import *` | `SyntaxError: 'import *' is not supported` | Not supported |
| Relative imports | `from . import m` | `SyntaxError: relative imports are not supported` | Not supported |
| Generators | `yield 1` | `NameError: name 'yield' is not defined` | Not supported |
| Decorators | `@d` | `SyntaxError: Unexpected character '@'` | Not supported |
| `while`/`else` | `while c: ... else: ...` | `SyntaxError` (`for`/`else` works) | Not supported |
| Assignment expressions | `(n := 3)` | `SyntaxError` | Not supported |
| Semicolons | `a = 1; b = 2` | `SyntaxError: Unexpected character ';'` | Not supported |
| Statements on one line with nothing between them | `x = 1 y = 2`, `x = 1 2` | runs each statement. CPython raises `SyntaxError: invalid syntax` | Bug |
| Backslash line continuation | `1 + \` | `SyntaxError: Unexpected character '\'` (lines continue fine inside brackets) | Not supported |
| Unary `+` | `+1` | `SyntaxError` | Not supported |
| `~`, `<<`, `>>` | `~5`, `1 << 2` | `SyntaxError` | Not supported |
| Slice assignment | `a[0:1] = [9]`, `a[0:1] += [9]` | `SyntaxError: slice assignment is not supported` | Not supported |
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
| Float `%` adds the divisor and reduces again, which loses precision | `0.1 % 3.0`, `5.0 % (10.0 ** 308 * 10.0)` | `0.1`, `5.0` | `0.10000000000000009`, `nan` | Bug |
| Float `//` floors the rounded quotient | `1.0 // 0.1`, `47.5 // 0.1` | `9.0`, `474.0` | `10.0`, `475.0` | Bug |
| `int()` and `float()` of a string with underscores, or with digits or white space outside ASCII | `int('1_000')`, `int('٣')`, `float('1_000.5')`, `float('１２')`, and `float()` of `1.5` after a no-break space | `1000`, `3`, `1000.5`, `12.0`, `1.5` | `ValueError: invalid literal for int() with base 10: '1_000'`, and the same for `'٣'`. `ValueError: could not convert string to float: '1_000.5'`, and the same for the other two | Not supported |
| Float overflow in `**` | `10.0 ** 400` | `OverflowError` | `inf` | Bug |
| The last digit of a float `**` | `5.5640042243811685 ** -1` | `0.17972667878612555` on Windows | The same on .NET 10, `0.17972667878612558` in a Unity Mono player. Both interpreters use the platform's math library, so CPython can differ between platforms too | By design |
| Complex numbers | `(-8) ** (1 / 3)` | a `complex` | `nan` | Not supported |
| `ZeroDivisionError` messages | `1 // 0`, `1 % 0`, `1.0 / 0`, `1.0 // 0.0`, `0 ** -1` | `integer division or modulo by zero`, `integer modulo by zero`, `float division by zero`, `float floor division by zero`, `0.0 cannot be raised to a negative power` | `division by zero` for all | Bug |
| A float within 1e-15 of zero is false | `bool(0.0000000000000001)`, `bool(float('1e-300'))` | `True`, `True` | `False`, `False` (`0.0000000000000001 == 0.0` is `False` in both) | Bug |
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
| A range holds 64-bit ints | `range(2 ** 64)` | `range(0, 18446744073709551616)` | `OverflowError: Python int too large to convert to C ssize_t` | Value model |
| Repeating a string or list past 2**31 - 1 items, the most a .NET string or list holds | `'a' * 3000000000`, `'ab' * 9223372036854775807` | a 3 GB string when there is memory for it, `OverflowError: repeated string is too long` | `MemoryError` for both | Value model |
| Hashing ranges, functions, classes, instances, modules and built-ins | `{range(3): 1}`, `{f: 1}`, `{P(): 1}`, `{m: 1}`, `{len: 1}`, `{int: 1}`, `{[].append: 1}` | works | `TypeError: unhashable type` | Not supported |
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

A private name is a third case. Inside `class A`, `__kv` stands for `_A__kv`, a text that no line of
the source holds, so CPython interns it only when it finishes the first function, class body or module
that uses it. Chow does the same, and also knows the two kinds of name that CPython's code holds as
constants, a class's name and a name that a `from` statement imports: a string of the same text written
after one is never rebuilt. One part is missing. CPython drops a constant that only unreachable code
uses, so a private name's text written only after a `return` is not interned there. Take `def early():`
with `return 1` and then `x = '_A__kv'`, followed by a class `A` whose method reads `self.__kv`. In a
function after the class, `list({3, '_A__kv', 11})` is `[11, 3, '_A__kv']` in CPython and
`[3, 11, '_A__kv']` in Chow. (Bug.)

## Built-in functions

Chow has `print`, `input`, `len`, `abs`, `round`, `min`, `max`, `range`, `iter`, `next`,
`reversed`, `type` and the type constructors `int`, `float`, `str`, `bool`, `list`, `dict`, `set` and
`frozenset`. Any other built-in raises `NameError`.

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| Other built-ins | `isinstance`, `issubclass`, `sum`, `sorted`, `enumerate`, `zip`, `map`, `filter`, `any`, `all`, `chr`, `ord`, `repr`, `hash`, `id`, `open` | available | `NameError` | Not supported |
| Keyword arguments to built-ins | `print(1, 2, sep='-')`, `min(a, key=abs)` | works | `SyntaxError` (no keyword arguments anywhere) | Not supported |
| `iter(callable, sentinel)` | `iter(f, None)`, `iter()` | a `callable_iterator`, `TypeError: iter expected at least 1 argument, got 0` | `TypeError: iter expected 1 argument, got 2`, `TypeError: iter expected 1 argument, got 0` | Not supported |
| `int(x, base)` and `str(bytes, encoding)` | `int('ff', 16)`, `str(1, 2)` | `255`, `TypeError: str() argument 'encoding' must be str, not int` | `TypeError: int() takes at most 1 argument (2 given)`, `TypeError: str() takes at most 1 argument (2 given)` | Not supported |
| `clear()` | `clear()` | `NameError` | clears the run's console | By design (Chow-only) |
| `input()` at the end of input | `input()` with nothing left to read | `EOFError: EOF when reading a line` | returns `''` | By design |
| Conversion error messages | `int([])`, `float([])` | `int() argument must be a string, a bytes-like object or a real number, not 'list'`, `float() argument must be a string or a real number, not 'list'` | `Cannot convert list to int`, `Cannot convert list to float` | Bug (wording) |

## Functions, scope and classes

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| A variable that an enclosing function declares `global` | `x = 0`, then `def a():` with `x = 1` and a `def b():` that runs `global x` and returns the result of an inner function that reads `x` | reads the global `x` (`0`) | reads the `x` of `a` (`1`) | Bug |
| Reading a variable that has no value yet, from a function inside one with more than 64 variables | an inner function that reads `x` before the function around it assigns `x`, when a function further out has an `x` too | `NameError: cannot access free variable 'x' where it is not associated with a value in enclosing scope` | reads the `x` further out. With 64 variables or fewer it raises the same error as CPython | Bug |
| Assigning a `nonlocal` name before the enclosing function has | `def outer():` with an `inner()` that runs `nonlocal n` and `n = 7`, called before `outer` runs `n = 1` | assigns it | `NameError: name 'n' is not defined` | Bug |
| Chained comparisons evaluate the middle operand twice | `1 < f() < 3` | calls `f()` once | calls `f()` twice, so its side effects happen twice | Bug |
| Missing-argument message | `f(1)` for `def f(a, b)` | `f() missing 1 required positional argument: 'b'` | `f() takes 2 positional arguments but 1 were given` | Bug (wording) |
| Recursion limit | runaway recursion | `RecursionError: maximum recursion depth exceeded` | `RecursionError: maximum recursion depth of 1000 exceeded`. Default limit 1000, as in CPython; configurable through `ChowRunSettings`, and host callbacks count toward it. A limit of 1000 allows 1000 nested calls, where a script run by CPython gets 999 because its module counts as one. A class body counts as one call. In CPython each of the first 7 runs of a `class` statement counts as two, so recursion through a class body stops a few calls earlier there | By design |
| Endless recursion between a script and the host, in a Unity IL2CPP player | a script function that calls a host delegate that calls the function again | has no host | **Crashes the host process** after roughly 700 nested calls on Windows, before the default limit of 1000. IL2CPP doesn't report how much stack is left, which is what stops this elsewhere. A lower `WithMaxRecursionDepth` raises `RecursionError` first, but not if the host calls `ChowEngine.Run` again and that code calls no script function: nested runs alone don't count toward the limit | Bug |
| Reprs leave out memory addresses and the module | `str(f)`, `str(P())`, `str(P)`, `str(iter([]))`, `str([].append)` | `<function f at 0x…>`, `<__main__.P object at 0x…>`, `<class '__main__.P'>`, `<list_iterator object at 0x…>`, `<built-in method append of list object at 0x…>` | `<function f>`, `<P object>`, `<class 'P'>`, `<list_iterator object>`, `<built-in method append of list object>`. A class made inside a function or another class shows the rest of its qualified name, as CPython does: `<class 'outer.<locals>.P'>` | By design |
| Dunder methods aren't called | `__str__`, `__eq__`, `__len__`, … | used | ignored: `str(P())` gives `<P object>` | Not supported |
| Inheritance, `super()`, decorators such as `@classmethod` | `class B(A):`, `super()`, `@classmethod` | works | `SyntaxError` (`super()` raises `NameError`). `class B():` with nothing in the brackets works | Not supported |
| `__class__` as a variable in a method | `def m(self):` with `return __class__` | the class the method was written in | `NameError: name '__class__' is not defined`. `self.__class__` and `type(self)` work. `nonlocal __class__` in a method, which CPython accepts, is `SyntaxError: no binding for nonlocal '__class__' found` | Not supported |
| Making a class with `type()` | `type('A', bases, namespace)` | makes a class when `bases` is a tuple | `TypeError: type() with 3 arguments, which makes a class, is not supported` | Not supported |
| Calling the type of a function, a method or a module | `type(f)()`, `type(a.m)()`, `type(m)('n')` | `TypeError: function() missing required argument 'code' (pos 1)`, `TypeError: method expected 2 arguments, got 0`, a new module | `TypeError: cannot create 'function' instances`, and the same with `'method'` and `'module'` | Not supported |
| The type of a value the host passed in | `type(v)` for a .NET object or delegate, and for a `ChowScope` that isn't a module | has no host | `<class 'object'>` and `<class 'scope'>`. Calling one raises `TypeError: cannot create 'object' instances`, or the same with `'scope'` | By design |
| Attributes of functions, methods and built-in functions | `f.__name__`, `f.__qualname__`, `f.__doc__`, `a.m.__self__`, `len.__name__`, `f.x = 1` | available | `AttributeError: 'function' object has no attribute '__name__'`. Each has `__class__` and nothing else | Not supported |
| Other attributes of a class, a type or an instance | `A.__dict__`, `A.__bases__`, `A.__mro__`, `a.__dict__`, `int.__doc__` | available | `AttributeError`. A class has `__name__`, `__qualname__`, `__module__`, `__doc__` and `__class__`. A built-in type has those without `__doc__`. An instance has `__class__`, and `__module__` and `__doc__` through its class | Not supported |
| A name in an f-string that its function declares `global` | `x = 1`, then `def outer():` with `x = 2` and an inner function that runs `global x` and returns `f'{x}'` | `'1'` | `'2'`: the declaration is ignored for names in an f-string. For the same reason a `global x` after `f'{x}'` is no error, where CPython raises `SyntaxError: name 'x' is used prior to global declaration` | Bug |
| Assigning to an attribute of a literal | `None.x = 1`, `(1).x = 1`, `[].x = 1` | `AttributeError: 'NoneType' object has no attribute 'x'`, and so on for each type | `SyntaxError: expected 'Name'` | Bug |
| Class attribute error message | `P.x`, `int.x` | `type object 'P' has no attribute 'x'`, `type object 'int' has no attribute 'x'` | `'P' object has no attribute 'x'`, `'type' object has no attribute 'x'` | Bug (wording) |
| Subscripting a class | `P[0]`, `int[0]` | `type 'P' is not subscriptable`, `type 'int' is not subscriptable` | `'type' object is not subscriptable` for both | Bug (wording) |
| `is` on numbers and bools compares values | `a = int('1000')` then `a is 1000`; `x = 2 ** 64` then `x is x + 0` | `False` for both (int caching is a CPython detail) | `True` for both | By design |

## Modules

The host makes modules in .NET and adds them to a scope or a package. There is no module search path,
and a module has no file unless the host sets its `__file__`.

| Behavior | Example | CPython | Chow | Status |
|---|---|---|---|---|
| Python's standard library | `import math`, `import sys` | works | `ModuleNotFoundError: No module named 'math'` | Not supported |
| `__import__` and `importlib` | `__import__('m')`, `import importlib` | works | `NameError: name '__import__' is not defined`, `ModuleNotFoundError: No module named 'importlib'` | Not supported |
| Other attributes of a module | `m.__dict__`, `m.__spec__`, `m.__loader__`, `m.__builtins__` | available | `AttributeError: module 'm' has no attribute '__dict__'`. A module has `__name__`, `__package__`, `__doc__`, `__class__` and, for a package, `__path__` | Not supported |
| A module's own `__getattr__` | `def __getattr__(name):` in `m`, then `m.anything` or `from m import anything` | calls it | `AttributeError: module 'm' has no attribute 'anything'`, and an `ImportError` for `from` | Not supported |
| Importing the main script | `import __main__` | gives the script's own module | `ModuleNotFoundError: No module named '__main__'` | Not supported |
| `__doc__` and `__package__` in the main script | `__doc__`, `__package__` | set | `NameError`. `__name__` is `'__main__'` in both | Not supported |
| Importing a module again after it failed | a module that another one kept a reference to before the failure | makes a new module object, so the kept reference is a different module | runs the code again in the same module, with the variables it had before the first import | By design |
| `__file__` set by the module's own code | `__file__ = 'a.py'` in `m`, then `str(m)` | `<module 'm'>`: the repr goes by `__spec__` | `<module 'm' from 'a.py'>` | By design |
| A package without a `__main__` module, run as a program | `python -m p`, `ChowEngine.Run(p)` | refuses: `No module named p.__main__; 'p' is a package and cannot be directly executed` | runs the package's own code | By design |

## Errors

| Behavior | CPython | Chow | Status |
|---|---|---|---|
| Handling errors in a script | `try`/`except` | none: every error ends the script and reaches the host as a `ChowException` | Not supported |
| `next()` on an exhausted iterator | raises a catchable `StopIteration` | raises `StopIteration`, which a script can't catch. Use `next(it, default)`. | Not supported |
| Error format | traceback | `ErrorName: message on line N` | By design |
| Syntax error messages | describe the code, e.g. `invalid syntax. Perhaps you forgot a comma?` for `[1 2]`; indentation problems raise `IndentationError` | mostly name Chow's token types, e.g. `expected 'SymbolRightBracket'`; indentation problems raise `SyntaxError: expected 'Indent'` | Bug (wording) |
| Script with more than one syntax error | usually the first one, so `expected ':'` for `if x` followed by `y = (` in the block | unknown characters, inconsistent indentation and brackets that don't match are found first, in the whole script: `'(' was never closed` | Bug |
| Error inside an f-string | on the f-string's line. A syntax error there starts with `f-string: `. | always `on line 1`, and without `f-string: `. A bracket left open in `f'{(1}'` is `'(' was never closed`, where CPython says that `}` doesn't match it. | Bug |
| Ordering `TypeError` message | `'<' not supported between instances of 'int' and 'str'` | `unsupported operand type(s) for <: 'int' and 'str'` | Bug (wording) |
| Joining or repeating a sequence with the wrong type | `can only concatenate str (not "int") to str` for `'a' + 1`, `can't multiply sequence by non-int of type 'float'` for `[1] * 1.5` | `unsupported operand type(s) for +: 'str' and 'int'`, `unsupported operand type(s) for *: 'list' and 'float'`. The same goes for `+=` and `*=`. | Bug (wording) |
| Warnings | e.g. `SyntaxWarning` for `x is 1` | none | Not supported |
