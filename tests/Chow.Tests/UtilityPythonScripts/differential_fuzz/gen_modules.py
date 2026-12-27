"""Random programs of several modules: import forms, packages, circular imports, and failed ones.

Each program is a few modules and packages, and the scripts to run in one scope, in the format
runners.py describes. Every source logs what it sees through a list in the module `trace`: that it
ran, the variables, attributes and names of modules, and what their functions return. The error shows
how CPython words a missing module, name or attribute, and one that a circular import finds too early.

A program is one of two kinds. In the first, modules import each other in circles, and one script runs.
In the second, a module fails the first time it is imported, and later scripts import it again. The two
aren't mixed, because of a known difference: CPython makes a new module object for the second attempt,
so a module that got hold of the first one through a circle keeps it, where Chow has one object.
"""

from __future__ import annotations

import random

from runners import MODULE_MARK, PACKAGE_MARK, SCRIPT_MARK

PLAIN = ["a", "b", "c"]
PACKAGES = ["p", "q"]
CHILDREN = ["s", "t", "u"]
VARIABLES = ["x", "y", "z"]
METADATA = ["__name__", "__package__"]

# What a module can't do, each with its own error. Ordering is left out: its wording is a known difference.
MISUSES = ["{m}()", "{m}[0]", "{m} + 1", "len({m})", "1 in {m}", "-{m}", "{m}.x.y", "{m}[0:1]", "iter({m})"]


def tree(rng: random.Random) -> dict[str, bool]:
    """The modules of one program by full name, a package before what is in it. True marks a package."""
    modules = {name: False for name in rng.sample(PLAIN, rng.randint(1, 3))}

    for package in rng.sample(PACKAGES, rng.choice([0, 1, 1, 2])):
        modules[package] = True

        for child in rng.sample(CHILDREN, rng.randint(0, 3)):
            nested = rng.random() < 0.2
            modules[f"{package}.{child}"] = nested

            if nested:
                for grandchild in rng.sample(CHILDREN, rng.randint(1, 2)):
                    modules[f"{package}.{child}.{grandchild}"] = False

    return modules


class Writer:
    """Writes one source and keeps track of which modules its variables hold."""

    def __init__(self, rng: random.Random, name: str | None, modules: dict[str, bool], circular: bool, fails: bool):
        self.rng = rng
        self.name = name
        self.modules = modules
        self.circular = circular
        self.fails = fails
        self.lines: list[str] = []
        self.known: list[tuple[str, str]] = []
        self.assigned: list[str] = []
        self.counter = 0
        self.can_import = list(modules)

        if name is not None and not circular:
            # Only modules listed later, so that no import leads back here.
            self.can_import = self.can_import[self.can_import.index(name) + 1:]

    def fresh(self, stem: str) -> str:
        self.counter += 1
        return f"{stem}{self.counter}"

    def add(self, line: str, indent: str = "") -> None:
        self.lines.append(indent + line)

    def know(self, expression: str, module: str) -> None:
        self.known = [(old, name) for old, name in self.known
                      if old != expression and not old.startswith(expression + ".")]
        self.known.append((expression, module))

    def is_inside(self, module: str) -> bool:
        return self.name is not None and (self.name + ".").startswith(module + ".")

    def import_statement(self) -> tuple[str, list[tuple[str, str]]]:
        """An import, and the expressions that reach a module after it."""
        rng = self.rng
        module = rng.choice(self.can_import)
        parent, _, last = module.rpartition(".")
        # `import p.s` inside p.t would keep a reference to p, which may be what fails.
        plain = self.circular or not self.is_inside(module.split(".")[0])
        kind = rng.randrange(6)

        if kind <= 1 and plain:
            parts = module.split(".")
            return f"import {module}", [(".".join(parts[:i + 1]), ".".join(parts[:i + 1])) for i in range(len(parts))]
        if kind == 2:
            alias = self.fresh("m")
            return f"import {module} as {alias}", [(alias, module)]
        if kind <= 4 and parent:
            siblings = [name for name in self.can_import if name.rpartition(".")[0] == parent]
            chosen = rng.sample(siblings, rng.randint(1, len(siblings)))
            names, reached = [], []
            for name in chosen:
                short = name.rpartition(".")[2]
                alias = self.fresh("n") if rng.random() < 0.4 else short
                names.append(short if alias == short else f"{short} as {alias}")
                reached.append((alias, name))
            if rng.random() < 0.15:
                variable = self.variable()
                names.insert(rng.randint(0, len(names)), f"{variable} as {self.fresh('v')}")
            listed = ", ".join(names)
            return f"from {parent} import " + (f"({listed},)" if rng.random() < 0.3 else listed), reached
        if kind == 5:
            name = rng.choice(["bump"] * 6 + ["x"] * 6 + ["hits"] * 6 + ["later"])
            return f"from {module} import {name} as {self.fresh('f')}", []

        alias = self.fresh("m")
        return f"import {module} as {alias}", [(alias, module)]

    def write_import(self, indent: str = "") -> None:
        statement, reached = self.import_statement()
        self.add(statement, indent)
        for expression, module in reached:
            self.know(expression, module)

    def variable(self) -> str:
        """Mostly x, which every module sets. The others are often missing."""
        return "x" if self.rng.random() < 0.9 else self.rng.choice(VARIABLES)

    def attribute(self, module: str) -> str:
        # Only a few reads of a module in a package, because one that isn't imported yet ends the program.
        children = [name.rpartition(".")[2] for name in self.modules if name.rpartition(".")[0] == module]
        if children and self.rng.random() < 0.2:
            return self.rng.choice(children)
        return self.rng.choice([self.variable(), self.variable(), "hits"] + METADATA)

    def write_statement(self) -> None:
        rng = self.rng
        roll = rng.random()

        if roll < 0.12:
            variable = rng.choice(VARIABLES)
            self.add(f"{variable} = {rng.randint(0, 99)}")
            self.assigned.append(variable)
        elif roll < 0.18 and self.assigned:
            self.add(f"log.append({rng.choice(self.assigned)})")
        elif roll < 0.48 or not self.known:
            if self.can_import:
                self.write_import()
        elif roll < 0.66:
            expression, module = rng.choice(self.known)
            self.add(f"log.append(str({expression}.{self.attribute(module)}))")
        elif roll < 0.73:
            expression, _ = rng.choice(self.known)
            self.add(f"{expression}.{rng.choice(VARIABLES)} = {rng.randint(100, 199)}")
        elif roll < 0.80:
            expression, _ = rng.choice(self.known)
            self.add(f"log.append({expression}.{'later' if rng.random() < 0.1 else 'bump'}())")
        elif roll < 0.85:
            one, _ = rng.choice(self.known)
            other, _ = rng.choice(self.known)
            self.add(f"log.append([{one} == {other}, {one} is {other}, {one} != {other}, {one} in [{other}]])")
        elif roll < 0.88:
            self.add(f"log.append(str({rng.choice(self.known)[0]}))")
        elif roll < 0.91 and self.can_import:
            self.add("for i in [1, 2]:")
            self.write_import("    ")
            self.add("    log.append(i)")
        elif roll < 0.95 and self.can_import:
            self.write_function(self.fresh("local"), called=True)
        elif roll < 0.954:
            self.add(f"import {rng.choice(['nope', 'nope.s', 'p.nope', 'a.nope', 'q.s.nope', 's'])}")
        elif roll < 0.958 and self.can_import:
            self.add(f"from {rng.choice(self.can_import)} import nope")
        elif roll < 0.965:
            misuse = rng.choice(MISUSES).format(m=rng.choice(self.known)[0])
            self.add(f"log.append({misuse})")
        elif roll < 0.97:
            # Hides the module, or replaces it as an attribute of its package.
            self.add(f"{rng.choice(self.known)[0]} = {rng.randint(200, 299)}")
        else:
            self.add(f"log.append({len(self.lines)})")

    def write_function(self, name: str, called: bool) -> None:
        """A function that imports when it is called, into a local or through `global`."""
        known = list(self.known)
        self.add(f"def {name}():")

        statement, reached = self.import_statement()
        is_global = False
        if statement.startswith("import ") and self.rng.random() < 0.3:
            variable = statement.split(" as ")[-1].removeprefix("import ").split(".")[0]
            self.add(f"    global {variable}")
            is_global = True
        self.add(f"    {statement}")
        self.add(f"    return str({reached[-1][0]}.{self.rng.choice(['x', '__name__'])})" if reached else "    return 0")

        self.known = known
        if called:
            self.add(f"log.append({name}())")
            if is_global:
                for expression, module in reached:
                    self.know(expression, module)

    def source(self) -> str:
        rng = self.rng

        if self.name is not None:
            if rng.random() < 0.3:
                self.add(f"'about {self.name}'")
            self.add("from trace import log, failures")
            self.add(f"log.append('{self.name}')")
            self.add("hits = 0")
            self.add("def bump():\n    global hits\n    hits = hits + 1\n    return hits")
            if self.can_import and rng.random() < 0.5:
                self.write_function("later", called=False)
            if rng.random() < 0.95:
                self.add(f"x = {rng.randint(0, 99)}")
            if rng.random() < 0.3:
                self.add("log.append([__name__, __package__, __doc__])")
        else:
            self.add("from trace import log, failures")
            self.add("log.append(__name__)")

        length = rng.randint(1, 5) if self.name is not None else rng.randint(4, 14)
        failure_at = rng.randint(0, length) if self.fails else -1

        for i in range(length + 1):
            if i == failure_at:
                self.add(f"if '{self.name}' not in failures:\n    failures['{self.name}'] = 1\n    log.append(1 / 0)")
            if i < length:
                self.write_statement()

        return "\n".join(self.lines) + "\n"


def program(rng: random.Random) -> str:
    modules = tree(rng)
    circular = rng.random() < 0.6
    failing = set() if circular else set(rng.sample(list(modules), rng.randint(1, min(2, len(modules)))))
    parts = [f"{MODULE_MARK}trace\nlog = []\nfailures = {{}}\n"]

    for name, is_package in modules.items():
        source = Writer(rng, name, modules, circular, name in failing).source()
        parts.append(f"{PACKAGE_MARK if is_package else MODULE_MARK}{name}\n{source}")

    for _ in range(1 if circular else rng.randint(2, 4)):
        parts.append(f"{SCRIPT_MARK}\n{Writer(rng, None, modules, circular, False).source()}")

    return "".join(parts)


def programs(count: int, seed: int) -> list[str]:
    rng = random.Random(seed)
    return [program(rng) for _ in range(count)]
