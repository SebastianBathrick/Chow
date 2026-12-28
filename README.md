![Chow: a Python sublanguage for .NET](https://raw.githubusercontent.com/SebastianBathrick/Chow/master/branding/chow-banner.png)

[![NuGet](https://img.shields.io/nuget/v/Chow)](https://www.nuget.org/packages/Chow)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/SebastianBathrick/Chow/blob/master/LICENSE.md)
[![.NET Standard 2.0](https://img.shields.io/badge/.NET%20Standard-2.0-512BD4)](https://learn.microsoft.com/en-us/dotnet/standard/net-standard)

# Chow

**Lightweight Python-style scripting for .NET. One small DLL, no dependencies, works with Native AOT.**

A Python sublanguage interpreter written entirely in C# for embedding in .NET projects. It provides a scripting environment featuring OOP, LEGB-enforced scope, closures, and more. Chow targets .NET Standard 2.0 and has no external dependencies.

## Use Cases
- Run Python-style scripts in your .NET application that can only reach the .NET objects and functions you share with them.
- Mix native .NET objects and functions with Chow code.
- Support scripting in .NET applications, allowing users to customize their applications using Chow (e.g., Unity/Godot games).
- Write frontend Python code for your Blazor applications.
- Add functionality to an application after it's already built using Chow scripts (even AOT-compiled applications).

## Features
The following is a list of features already implemented in Chow.

### API

- Inline Chow code execution.
- Compile once, run many times (precompiled `ChowProgram`s).
- AOT compatibility.
- Interoperable .NET and Chow objects and variables.
- Separate, managed Chow scopes (e.g., variables, functions, etc.).
- .NET delegate calls in Chow.
- Modules and packages made in .NET, with no files needed, for Chow code to import.

### Data Types

- int (of any size, as in Python), float, bool, str, None
- list, dict, set, frozenset, range
- dict views (keys(), values()) and iterators
- functions (first-class objects)
- classes and their instances

### Literals

- Numbers: 42, 3.14
- Strings: "hello"
- F-strings: f"hi {name}"
- True, False, None
- List [1, 2, 3], dict {"a": 1}, and set {1, 2} literals
- Comments: # This is a comment

### Operators

- Arithmetic: +  -  *  /  //  %  **
- Comparison: ==  !=  <  <=  >  >=
- Logical: and  or  not (short-circuit)
- Identity/membership: is, in, not in
- Bitwise on ints and bools: &  |  ^
- Sets: |  &  -  ^, and subset comparisons <  <=  >  >=
- Dict merge: |
- Unary: -x, not x
- Augmented assignment: +=  -=  *=  /=  //=  %=  **=  |=  &=  ^= on variables, items and attributes.
  Lists, sets and dicts are changed in place, as in Python

### Variables & Scope

- Assignment, function-level scoping (LEGB lookup)
- Reading a function's variable before it is assigned raises UnboundLocalError, as in Python
- global and nonlocal declarations

### Control Flow

- if / elif / else
- while loops
- for ... in ... loops, with an optional else
- break, continue, pass

### Functions
- def with parameters and return
- Closures (capture enclosing variables live)
- First-class — pass and store functions as values

### Classes
- class declarations with an `__init__` constructor
- instance fields assigned through `self`
- methods (`self` is an explicit first parameter, as in Python)
- class-level variables, readable through the class or an instance
- a class body runs as code: it can hold any statement, and sees names by Python's rules
- private names: `__x` inside a class is stored as `_ClassName__x`
- `type(x)` and `x.__class__` for every value, and `__name__`, `__qualname__`, `__module__` and
  `__doc__` on classes
- Not supported: inheritance, `super()`, decorators such as `@classmethod`/`@staticmethod`, and
  dunder dispatch (`__str__`, `__eq__`, `__len__`)

### Modules
- import a.b as c, and from a import b as c, anywhere in the code
- Packages, packages in packages, and modules that import each other
- A module's code runs once, the first time it is imported
- Not supported: import *, relative imports, and Python's standard library

### Lists
- Indexing, negative indices, slicing (a[1:5:2]), assignment, iteration
- Methods: append, insert, pop, remove, reverse, clear
- Membership (in), structural equality, len()

### Dictionaries
- Key access/assignment, membership (in), structural equality, len(), merge (|)
- Iteration in insertion order (for k in d, list(d), etc.)
- Methods: clear, get, keys, pop, setdefault, update, values
- keys() and values() return live views of the dict
- keys() views work like sets: | & - ^ with any iterable, comparisons with sets, and isdisjoint
- Changing a dict while iterating it raises RuntimeError exactly when CPython does

### Sets
- set and frozenset, with membership (in), equality between the two, len(), and iteration
- Operators: union |, intersection &, difference -, symmetric difference ^, and subset
  comparisons < <= > >=
- Methods: add, clear, copy, difference, difference_update, discard, intersection,
  intersection_update, isdisjoint, issubset, issuperset, pop, remove, symmetric_difference,
  symmetric_difference_update, union, update (frozenset has only the non-mutating ones)
- frozensets are hashable, so they can be set elements and dict keys
- Iteration order matches CPython run with PYTHONHASHSEED=0

### Ranges
- range(stop), range(start, stop), range(start, stop, step)

### Iterators
- iter(), next(), and reversed() return and advance lazy, single-use iterator objects
  (list_iterator, range_iterator, dict_keyiterator, etc.), as in Python
- Lists, ranges, strings, dicts, and dict views can all be reversed

### Built-in Functions
- print, input, clear, len, abs, round, min, max, range, iter, next, reversed, type, and type
  constructors int, float, str, bool, list, dict, set, and frozenset.

## Getting Started

Install via NuGet:

```
dotnet add package Chow
```

**Run a snippet:**

```csharp
using Chow;

ChowObject result = ChowEngine.Run("1 + 2");
Console.WriteLine(result.ToString()); // 3
```

**Pass variables in via a scope:**

```csharp
using Chow;

var scope = new ChowScope();
scope["name"] = "world";

ChowEngine.Run("greeting = f'Hello, {name}!'", scope);

ChowObject greeting = scope["greeting"];
Console.WriteLine(greeting.ToString()); // Hello, world!
```

**Work with ints of any size:**

```csharp
using System.Numerics;
using Chow;

var scope = new ChowScope();
scope["n"] = BigInteger.Pow(10, 30);    // a BigInteger goes in as a Chow int

ChowObject result = ChowEngine.Run("n * n + 1", scope);

BigInteger big = result;                // any Chow int converts to a BigInteger
Console.WriteLine(big);                 // 1000000000000000000000000000000000000000000000000000000000001

long count = ChowEngine.Run("2 ** 40"); // an int that fits in 64 bits converts to a long
```

A Chow int grows as a Python int does and never wraps at 64 bits. Converting one that doesn't fit to a `long` raises `OverflowError: Python int too large to convert to C long`, so read a result that may be large as a `BigInteger`.

**Expose a .NET delegate to Chow code:**

```csharp
using Chow;

var scope = new ChowScope();
scope["greet"] = ChowObject.Create((object name) => $"Greetings {name}.");

ChowEngine.Run("print(greet(\"Linus\"))", scope); // Greetings Linus.
```

**Give Chow code modules to import:**

```csharp
using Chow;

var player = new ChowModule();
player["health"] = 100;

var unity = new ChowModule();
unity.AddFunction("log", text => Console.WriteLine(text.ToString()));

var combat = new ChowModule(ChowEngine.Compile("""
    import unity
    from game import player

    def attack(damage):
        player.health = player.health - damage
        unity.log(f'health is {player.health}')
    """));

var game = new ChowPackage("game");
game["player"] = player;    // game.player
game["combat"] = combat;    // game.combat

var scope = new ChowScope();
scope["game"] = game;
scope["unity"] = unity;

ChowEngine.Run("from game import combat\ncombat.attack(30)", scope); // health is 70
Console.WriteLine(player["health"].ToString());                     // 70
```

A module is a scope, so the host sets and reads its variables the same way, and scripts see them as attributes. Assigning a module to a variable of a scope or a package makes it available under that name. Scripts don't see it until they import it. An `import` looks in the outermost scope that the module it's in was added to, which is how `combat` finds `unity`.

A module's code runs the first time it is imported, and everything that imports the module shares its variables. For a separate copy, make another `ChowModule` from the same `ChowProgram`. Imported modules use the settings of the run that imports them first.

A package can also be a program. `ChowEngine.Run(package)` runs the package's own code and then its `__main__` module, as `python -m package` does:

```csharp
using Chow;

var game = new ChowPackage("game");
game["player"] = new ChowModule(ChowEngine.Compile("health = 100"));
game["__main__"] = new ChowModule(ChowEngine.Compile("from game import player\nplayer.health"));

Console.WriteLine(ChowEngine.Run(game).ToString()); // 100
```

**Compile once, run many times:**

```csharp
using Chow;

ChowProgram program = ChowEngine.Compile("total = price * quantity");

foreach (var (price, quantity) in new[] { (3L, 4L), (10L, 2L) })
{
    var scope = new ChowScope();
    scope["price"] = price;
    scope["quantity"] = quantity;

    ChowEngine.Run(program, scope);
    Console.WriteLine(scope["total"].ToString()); // 12, then 20
}
```

**Configure a run:**

```csharp
using Chow;

var settings = new ChowRunSettings()
    .WithExcludeBuiltIns()          // leave out print, len, range, etc.
    .WithMaxRecursionDepth(5000);   // defaults to 1000; 0 means no limit

ChowEngine.Run("x = 1 + 2", new ChowScope(), settings);
```

Exceeding the recursion limit raises `RecursionError: maximum recursion depth of 5000 exceeded`. A scope's first run decides whether it has built-ins, so later runs on the same scope must pass the same `ExcludeBuiltIns` value.

Built-ins aren't variables of the scope, so `scope["len"]` isn't set unless you set it. A value you do set takes the built-in's place in that scope. To allow only some built-ins, leave them all out and assign the ones you want:

```csharp
var scope = new ChowScope();
scope["len"] = ChowEngine.Run("len");

var settings = new ChowRunSettings().WithExcludeBuiltIns();
ChowEngine.Run("len([1, 2])", scope, settings);  // 2
ChowEngine.Run("max(1, 2)", scope, settings);    // raises NameError
```

**Redirect `print`, `input` and `clear`:**

```csharp
using Chow;

var output = new StringWriter();
var settings = new ChowRunSettings().WithConsole(ChowConsole.Create(output));

ChowEngine.Run("print('Hello', 'world')", new ChowScope(), settings);
Console.Write(output.ToString()); // Hello world
```

A run uses `ChowConsole.Default`, the process's `Console.Out` and `Console.In`, unless its settings name another console. `ChowConsole.Null` discards output, and `ChowConsole.Create` also accepts a `TextReader` for `input` to read. To send output somewhere of your own, such as a game's log or a web page, derive from `ChowConsole`:

```csharp
using Chow;

var console = new ListConsole();
var settings = new ChowRunSettings().WithConsole(console);

ChowEngine.Run("print('Hello', input('Name? '))", new ChowScope(), settings);
Console.WriteLine(console.Lines[0]); // Hello Linus

sealed class ListConsole : ChowConsole
{
    public List<string> Lines { get; } = new List<string>();

    // print passes its whole line in one call, ending with "\n".
    public override void Write(string text) => Lines.Add(text.TrimEnd('\n'));

    // Optional: what input() returns. Without it, input() writes its prompt and returns "".
    public override string ReadLine(string prompt) => "Linus";

    // Optional: what clear() does. Without it, clear() does nothing.
    public override void Clear() => Lines.Clear();
}
```

Everything a run prints goes to that run's console, including what a function defined in another scope prints.

**Handle errors:**

```csharp
using Chow;
using Chow.Interpreter.Exceptions;

try
{
    ChowEngine.Run("x = 1 / 0");
}
catch (CompileException ex)
{
    // The source code failed to compile, so none of it ran.
    Console.WriteLine(ex.Message);
}
catch (RuntimeException ex)
{
    Console.WriteLine(ex.Message); // ZeroDivisionError: division by zero on line 1
}
```

Both derive from `ChowException`, so catching it handles any Chow error. Each error also exposes its `ErrorName` (e.g. `ZeroDivisionError`) and `LineNumber`. If it occurred in an imported module, `ModuleName` says which, and the message ends like `on line 4 in game.combat`.

## Testing

Chow is fuzz tested against CPython 3.11, the standard Python interpreter. Each run generates 20,000 random programs using dicts, sets, ints, floats, augmented assignment, modules and classes, runs them through both, and requires the same results. More than 3,500 tests also cover over 90% of the library's code. Every known difference from CPython is listed in [CPython differences](https://github.com/SebastianBathrick/Chow/blob/master/docs/CPYTHON_DIFFERENCES.md).

## Benchmarks

Benchmarks live in [`benchmarks/`](https://github.com/SebastianBathrick/Chow/blob/master/benchmarks/README.md), with their own solution, `benchmarks/Chow.Benchmarks.slnx`. They are not part of `Chow.slnx` or of the NuGet package. They measure Chow on its own, and next to IronPython, MoonSharp and Jint.

Those three libraries and BenchmarkDotNet are referenced by the benchmark projects only. The Chow package itself still has no dependencies.

### Performance

Chow starts faster than all of them (IronPython, MoonSharp and Jint), and about 20 times faster than IronPython when compiling and running the same 65-line Python script. It keeps pace with or beats MoonSharp in longer-running scripts. For long, compute-heavy work, IronPython and often Jint are faster. See the [full results](https://github.com/SebastianBathrick/Chow/blob/master/benchmarks/RESULTS.md) and the [method](https://github.com/SebastianBathrick/Chow/blob/master/benchmarks/README.md#method).
