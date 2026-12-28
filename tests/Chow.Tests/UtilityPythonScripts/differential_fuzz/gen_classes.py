"""Programs for classes: what a class body may hold, where its names come from, private names,
construction (with an `__init__` that is a function, a built-in, a class or a value that can't be
called), and the type of every kind of value.

A class body is given assignments, loops, conditions, methods, nested classes and `global` and
`nonlocal` declarations over a handful of names, which are also module variables, variables of the
function around the class, and a built-in. So one name is often several variables, and the program
shows which of them each read and assignment reached.

Left out are things whose result or message is a listed difference: the repr of a class or an
instance, a missing attribute read from a class itself, a call with the wrong number of arguments
to a function, names inside f-strings, attributes of functions, and calling the types of functions
and methods. A `global` or `nonlocal` declaration comes first in its scope, because the fuzzer
compares errors without their line and CPython words a `SyntaxError` with one.
"""

from __future__ import annotations

import random

PLAIN_NAMES = ["x", "y", "z", "n"]
PRIVATE_NAMES = ["__p", "__q"]
NAMES = PLAIN_NAMES + PRIVATE_NAMES + ["len"]
CLASS_NAMES = ["A", "B", "_C", "D_", "__E"]
NESTED_CLASS_NAMES = ["Inner", "__Hid"]
# What a class body sets by itself, which a script can also assign or declare.
IMPLICIT_NAMES = ["__qualname__", "__module__", "__doc__"]
# What a class can hold as `__init__` besides a function it defines. Python calls any of them, with
# the arguments alone unless it is a function. `show` is one, and takes the instance. `Counted`
# has an `__init__` of its own, which then runs, and `Chained` has `Counted` as its `__init__`.
INIT_VALUES = ["5", "None", "'text'", "[1]", "len", "abs", "list", "int", "bool", "type", "range", "log.append",
               "[3].pop", "{1: 2}.get", "{1}.add", "Other", "Other", "Counted", "Chained", "show"]
INIT_ARGUMENTS = ["", "", "1", "[1, 2]", "'7'", "None", "1, 2"]

# A program is one script in the format of the modules suite, whose runner gives the script the
# `__name__` of a main script. A class takes its `__module__` from that.
SETUP = """\
#### script
log = []
def show(value):
    name = type(value).__name__
    if name in ['int', 'str', 'bool', 'NoneType']:
        return value
    return name
class Other:
    tag = 'other'
class Counted:
    def __init__(self):
        log.append('counted')
class Chained:
    __init__ = Counted
"""


def mangle(class_name: str | None, name: str) -> str:
    """The name CPython stores for `name` written inside the class."""
    stripped = (class_name or "").lstrip("_")
    if not stripped or not name.startswith("__") or name.endswith("__"):
        return name
    return f"_{stripped}{name}"


class Writer:
    def __init__(self, rng: random.Random) -> None:
        self.rng = rng
        self.lines: list[str] = []
        self.count = 0

    def add(self, text: str, depth: int = 0) -> None:
        self.lines += ["    " * depth + line for line in text.split("\n")]

    def number(self) -> int:
        self.count += 1
        return self.count


class ClassInfo:
    """What the generator knows about a class it wrote."""

    def __init__(self, name: str) -> None:
        self.name = name
        self.sure: list[str] = []      # assigned on every path, as written in the body
        self.maybe: list[str] = []     # assigned in a branch or a loop
        self.methods: list[str] = []
        self.declared: set[str] = set()
        self.has_init = False
        self.init_value: str | None = None  # what `__init__` is, when it isn't a function written here
        self.init_is_sure = True  # False once an `__init__` is written where a branch or loop may skip it
        self.sets_doc = False
        self.nested: list[tuple[str, ClassInfo]] = []


def expression(rng: random.Random, likely: list[str], depth: int = 0) -> str:
    """Ints, and names that hold one more often than not."""
    roll = rng.random()
    if roll < .3 or (not likely and roll < .8):
        return str(rng.randrange(10))
    if roll < .8:
        return rng.choice(likely)
    if roll < .85:
        return rng.choice(NAMES)
    if roll < .9:
        return "len([1, 2])"
    if depth > 1:
        return str(rng.randrange(10))
    return f"{expression(rng, likely, depth + 1)} {rng.choice(['+', '*', '-'])} {expression(rng, likely, depth + 1)}"


def write_method(writer: Writer, info: ClassInfo, depth: int, likely: list[str], function_locals: list[str]) -> None:
    rng = writer.rng
    name = f"m{writer.number()}"
    writer.add(f"def {name}(self):", depth)
    declared: list[str] = []
    # A private name would be mangled here, and the function around the class has no such variable.
    plain_locals = [n for n in function_locals if n in PLAIN_NAMES + ["len"]]
    if plain_locals and rng.random() < .2:
        declared.append(rng.choice(plain_locals))
        writer.add(f"nonlocal {declared[0]}", depth + 1)
        writer.add(f"{declared[0]} = {declared[0]} + 100", depth + 1)
    elif rng.random() < .15:
        declared.append(rng.choice(NAMES))
        writer.add(f"global {declared[0]}", depth + 1)
        writer.add(f"{declared[0]} = {rng.randrange(1000, 1010)}", depth + 1)

    names = likely + [f"self.{n}" for n in info.sure + info.maybe + rng.sample(NAMES, 2)]
    if rng.random() < .3:
        # Makes the name the method's own, so reading it first is an UnboundLocalError.
        own = rng.choice([n for n in NAMES if n not in declared])
        writer.add(f"{own} = {expression(rng, names)}", depth + 1)
    writer.add(f"return {expression(rng, names)}", depth + 1)
    info.methods.append(name)


def write_initializer(writer: Writer, info: ClassInfo, depth: int, likely: list[str], nested: bool) -> None:
    rng = writer.rng
    info.has_init = True
    # One in a branch or a loop may not run, and then an earlier `__init__` or none is the class's.
    info.init_is_sure = not nested
    if rng.random() < .3:
        # Now and then a name of the body, which holds an int or a nested class.
        info.init_value = rng.choice(INIT_VALUES + likely[-2:])
        writer.add(f"__init__ = {info.init_value}", depth)
        return
    info.init_value = None
    writer.add("def __init__(self):", depth)
    for _ in range(rng.randrange(1, 3)):
        writer.add(f"self.{rng.choice(NAMES)} = {expression(rng, likely)}", depth + 1)
    if rng.random() < .25:
        writer.add(f"return {rng.choice(['None', 'None', '5', 'self', '[1]', 'False'])}", depth + 1)


def write_statement(writer: Writer, info: ClassInfo, depth: int, likely: list[str], function_locals: list[str],
                    level: int, nested: bool) -> None:
    """One statement of a class body. `nested` is true inside an `if` or a loop."""
    rng = writer.rng
    assigned = info.maybe if nested else info.sure
    kind = rng.choice(["assign"] * 5 + ["augment", "log", "log", "method", "call", "if", "for", "while", "class",
                                        "init", "implicit", "pass"])

    if kind == "assign":
        target = rng.choice(NAMES)
        writer.add(f"{target} = {expression(rng, likely)}", depth)
        assigned.append(target)
    elif kind == "augment":
        target = rng.choice(NAMES)
        writer.add(f"{target} += {expression(rng, likely)}", depth)
        assigned.append(target)
    elif kind == "log":
        writer.add(f"log.append(show({expression(rng, likely)}))", depth)
    elif kind == "method":
        write_method(writer, info, depth, likely, function_locals)
    elif kind == "call" and info.methods:
        target = rng.choice(NAMES)
        writer.add(f"{target} = {rng.choice(info.methods)}{rng.choice(['(None)', ''])}", depth)
        assigned.append(target)
    elif kind == "if" and not nested:
        writer.add(f"if ({expression(rng, likely)}) % 2 == 0:", depth)
        for _ in range(rng.randrange(1, 3)):
            write_statement(writer, info, depth + 1, likely, function_locals, level, True)
        if rng.random() < .5:
            writer.add("else:", depth)
            write_statement(writer, info, depth + 1, likely, function_locals, level, True)
    elif kind == "for" and not nested:
        target = rng.choice(NAMES)
        writer.add(f"for {target} in range({rng.randrange(4)}):", depth)
        info.maybe.append(target)
        for _ in range(rng.randrange(1, 3)):
            write_statement(writer, info, depth + 1, likely + [target], function_locals, level, True)
    elif kind == "while" and not nested:
        writer.add(f"n = 0\nwhile n < {rng.randrange(4)}:\n    log.append(n)\n    n += 1", depth)
        assigned.append("n")
    elif kind == "class" and level < 2 and not nested:
        # One class per name: a second would replace the first, and what the first had would be
        # missing from a class, which Chow words differently.
        unused = [n for n in NESTED_CLASS_NAMES if n not in info.sure]
        if unused:
            name = rng.choice(unused)
            info.nested.append((name, write_class(writer, name, depth, level + 1, function_locals, likely)))
            info.sure.append(name)
    elif kind == "init":
        write_initializer(writer, info, depth, likely, nested)
    elif kind == "implicit" and not nested:
        target = rng.choice(IMPLICIT_NAMES)
        writer.add(f"{target} = '{target.strip('_')} of {info.name}'", depth)
        info.sets_doc |= target == "__doc__"
    else:
        writer.add("pass", depth)


def write_class(writer: Writer, name: str, depth: int, level: int, function_locals: list[str],
                outer_names: list[str]) -> ClassInfo:
    """Writes a class statement at `depth`. `function_locals` are what a function around it has assigned."""
    rng = writer.rng
    info = ClassInfo(name)
    writer.add(f"class {name}{rng.choice(['', '', '()'])}:", depth)
    body = depth + 1

    if rng.random() < .3:
        writer.add(f"'doc of {name}'", body)
        info.sets_doc = True

    # Declarations come first. A private name is left out of nonlocal: the class would need a
    # variable of the mangled name in the function around it. `len` is left out of both: a method
    # assigned to it would be what the method itself calls, without end.
    if rng.random() < .25:
        target = rng.choice(PLAIN_NAMES + PRIVATE_NAMES + IMPLICIT_NAMES)
        writer.add(f"global {target}", body)
        info.declared.add(target)
    plain_locals = [n for n in function_locals if n in PLAIN_NAMES and n not in info.declared]
    if plain_locals and rng.random() < .25:
        target = rng.choice(plain_locals)
        writer.add(f"nonlocal {target}", body)
        info.declared.add(target)

    likely = list(outer_names)
    for _ in range(rng.randrange(2, 9) if level == 1 else rng.randrange(1, 5)):
        write_statement(writer, info, body, likely + info.sure, function_locals, level, False)

    # A name the body declared global or nonlocal isn't the class's.
    info.sure = [n for n in info.sure if n not in info.declared]
    info.maybe = [n for n in info.maybe if n not in info.declared]
    return info


def observe(writer: Writer, reference: str, info: ClassInfo, depth: int) -> None:
    """Logs what can be seen of a class from outside it. `reference` is an expression for the class."""
    rng = writer.rng
    name = info.name

    for attribute in sorted(set(info.sure)):
        writer.add(f"log.append(show({reference}.{mangle(name, attribute)}))", depth)
    writer.add(f"log.append([{reference}.__name__, {reference}.__qualname__, {reference}.__module__, "
               f"{reference}.__doc__, type({reference}) is type, {reference}.__class__ is type])", depth)

    for nested_name, nested_info in info.nested:
        if rng.random() < .7:
            observe(writer, f"{reference}.{mangle(name, nested_name)}", nested_info, depth)

    instance = f"i{writer.number()}"
    # A call with the wrong number of arguments to a function is worded differently, so one that
    # ends in a function gets none. A name of the body may hold a class with such an `__init__`.
    arguments = ""
    if info.init_value == "int" and info.init_is_sure:
        # Chow's int() takes no base and words a value it can't convert differently, both listed.
        arguments = rng.choice(["", "1", "'7'"])
    elif (info.init_is_sure and info.init_value in INIT_VALUES
          and info.init_value not in ["show", "Counted", "Chained"]):
        arguments = rng.choice(INIT_ARGUMENTS)
    writer.add(f"{instance} = {reference}({arguments})", depth)
    writer.add(f"log.append([type({instance}) is {reference}, {instance}.__class__ is {reference}, "
               f"type({instance}).__name__])", depth)
    # One that a branch or a loop may have assigned, and now and then one that nothing did.
    for attribute in info.maybe[:2] + rng.sample(NAMES, 1):
        if rng.random() < (.4 if attribute in info.maybe else .1):
            writer.add(f"log.append(show({instance}.{mangle(name, attribute)}))", depth)
    for method in info.methods:
        if rng.random() < .7:
            writer.add(f"log.append(show({instance}.{method}()))", depth)

    roll = rng.random()
    if roll < .1:
        new_name = rng.choice(["'Renamed'", "'Renamed'", "5", "None"])
        writer.add(f"{reference}.__name__ = {new_name}", depth)
        writer.add(f"log.append([{reference}.__name__, {reference}.__qualname__, type({instance}).__name__])", depth)
    elif roll < .2:
        new_name = rng.choice(["'Q.R'", "5"])
        writer.add(f"{reference}.__qualname__ = {new_name}", depth)
        writer.add(f"log.append([{reference}.__name__, {reference}.__qualname__])", depth)
    elif roll < .3:
        new_class = rng.choice(["Other", "Other", "5", "int", "None", reference])
        writer.add(f"{instance}.__class__ = {new_class}", depth)
        writer.add(f"log.append([type({instance}).__name__, type({instance}) is {reference}])", depth)
        writer.add(f"log.append(show({instance}.tag))", depth)
    elif roll < .35 and not info.has_init:
        writer.add(f"{reference}({rng.randrange(3)})", depth)
    elif roll < .4:
        # From outside the class the name isn't mangled, so it isn't the private attribute.
        writer.add(f"log.append(show({instance}.{rng.choice(PRIVATE_NAMES)}))", depth)


def body_program(rng: random.Random) -> str:
    writer = Writer(rng)
    writer.add(SETUP.rstrip("\n"))
    class_name = rng.choice(CLASS_NAMES)

    module_names = rng.sample(PLAIN_NAMES, rng.randrange(len(PLAIN_NAMES) + 1))
    for index, name in enumerate(module_names):
        writer.add(f"{name} = {10 + index}")
    # What a private name in the class reads when nothing nearer has it.
    mangled_globals = [mangle(class_name, n) for n in PRIVATE_NAMES if rng.random() < .3]
    for index, name in enumerate(mangled_globals):
        if name not in PRIVATE_NAMES:
            writer.add(f"{name} = {70 + index}")
            module_names.append(name)

    in_function = rng.random() < .5
    depth = 1 if in_function else 0
    function_locals: list[str] = []

    if in_function:
        writer.add("def outer(a):")
        # A private name here is a different variable from the one the class body means by it.
        function_locals = rng.sample(PLAIN_NAMES + ["len"], rng.randrange(1, 4))
        if rng.random() < .2:
            function_locals.append(rng.choice(PRIVATE_NAMES))
        for index, name in enumerate(function_locals):
            writer.add(f"{name} = {20 + index} + a", 1)

    info = write_class(writer, class_name, depth, 1, function_locals, module_names + function_locals)
    observe(writer, class_name, info, depth)

    if in_function:
        # A method sees the function's variables as they are when it is called.
        changed = rng.choice(NAMES)
        writer.add(f"{changed} = 500", 1)
        if info.methods and rng.random() < .7:
            writer.add(f"log.append(show({class_name}().{rng.choice(info.methods)}()))", 1)
        writer.add(f"log.append([show({', show('.join(n + ')' for n in function_locals)}])", 1)
        writer.add(f"return {class_name}", 1)
        writer.add("first = outer(1)\nlog.append([first.__name__, first.__qualname__])")
        if rng.random() < .4:
            writer.add("log.append(first is outer(2))")

    for name in module_names:
        writer.add(f"log.append(show({name}))")
    # The main script has no __doc__ of its own in Chow, so that one is read only if the class set it.
    for name in IMPLICIT_NAMES:
        if name in info.declared and (name != "__doc__" or info.sets_doc):
            writer.add(f"log.append(show({name}))")
    return "\n".join(writer.lines) + "\n"


TYPE_SETUP = SETUP + """\
class A:
    def m(self):
        return 1
class B:
    tag = 'b'
def f():
    pass
a = A()
b = B()
d = {1: 2}
"""

# Each value, and whether its type is one a script made, whose repr is a listed difference.
VALUES = [
    ("1", False), ("2 ** 70", False), ("True", False), ("None", False), ("1.5", False), ("'s'", False),
    ("[1]", False), ("d", False), ("{1}", False), ("frozenset([1])", False), ("range(3)", False),
    ("d.keys()", False), ("d.values()", False), ("len", False), ("[].append", False), ("f", False),
    ("a.m", False), ("A.m", False), ("A", False), ("B", False), ("int", False), ("str", False), ("list", False),
    ("type", False), ("type(None)", False), ("type(f)", False), ("iter([1])", False), ("iter('s')", False),
    ("iter({1})", False), ("iter(d)", False), ("iter(range(2))", False), ("iter(d.values())", False),
    ("reversed([1])", False), ("reversed('ab')", False), ("reversed(range(2))", False), ("reversed(d)", False),
    ("reversed(d.values())", False), ("a", True), ("b", True), ("A()", True),
]
# Calling the type of one of these with no arguments gives the same value or message in both.
CALLABLE_TYPES = ["1", "True", "None", "1.5", "'s'", "[1]", "d", "{1}", "frozenset([1])", "range(3)", "d.keys()",
                  "d.values()", "len", "[].append", "A", "int", "type", "iter([1])", "iter('s')", "iter(d)",
                  "reversed([1])", "a", "b", "A()"]


def type_program(rng: random.Random) -> str:
    writer = Writer(rng)
    writer.add(TYPE_SETUP.rstrip("\n"))
    chosen = rng.sample(VALUES, rng.randrange(3, 8))
    variables = []
    for index, (source, scripted) in enumerate(chosen):
        writer.add(f"v{index} = {source}")
        variables.append((f"v{index}", source, scripted))

    for _ in range(rng.randrange(5, 12)):
        name, source, scripted = rng.choice(variables)
        other = rng.choice(variables)[0]
        kind = rng.choice(["name", "name", "qualname", "module", "same", "equal", "class", "meta", "text", "call",
                           "set class", "set name", "read name"])
        if kind == "name":
            writer.add(f"log.append(type({name}).__name__)")
        elif kind == "qualname":
            writer.add(f"log.append(type({name}).__qualname__)")
        elif kind == "module":
            writer.add(f"log.append(type({name}).__module__)")
        elif kind == "same":
            writer.add(f"log.append([type({name}) is type({other}), {name}.__class__ is {other}.__class__])")
        elif kind == "equal":
            writer.add(f"log.append([type({name}) == type({other}), type({name}) != type({other})])")
        elif kind == "class":
            writer.add(f"log.append({name}.__class__ is type({name}))")
        elif kind == "meta":
            writer.add(f"log.append([type(type({name})) is type, type({name}).__class__ is type, "
                       f"type(type({name})).__name__])")
        elif kind == "text" and not scripted:
            writer.add(f"log.append(str(type({name})))")
        elif kind == "call" and source in CALLABLE_TYPES and rng.random() < .5:
            writer.add(f"log.append(show(type({name})()))")
        elif kind == "set class" and rng.random() < .4:
            value = rng.choice(["A", "B", "int", "5", "None", f"type({other})", "'s'", "len"])
            writer.add(f"{name}.__class__ = {value}")
            writer.add(f"log.append(type({name}).__name__)")
        elif kind == "set name" and rng.random() < .4:
            new_name = rng.choice(["'Zed'", "5"])
            writer.add(f"type({name}).__name__ = {new_name}")
            writer.add(f"log.append(type({name}).__name__)")
        elif kind == "read name" and rng.random() < .2 and source in ("1", "None", "[1]", "d", "a", "b", "'s'"):
            writer.add(f"log.append({name}.__name__)")
    return "\n".join(writer.lines) + "\n"


def programs(count: int, seed: int) -> list[str]:
    rng = random.Random(seed)
    return [type_program(rng) if rng.random() < .25 else body_program(rng) for _ in range(count)]
