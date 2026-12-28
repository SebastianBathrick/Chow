# Chow for Unity

Python-style scripting for Unity games, built on the
[Chow](https://github.com/SebastianBathrick/Chow) interpreter. Scripts reach only the objects and
members you choose to share with them.

This is an early version. It needs Unity 6000.0 or later, and has been tested only on 6000.5.8f1,
in the Editor.

## How it fits together

- **You own the scope.** Scripts live in a `ChowScope` that you create, fill and keep. What you put
  in it, and the modules and packages you add to it, are everything a script can reach. The bridge
  has no manager object and keeps no state of its own, so you decide when and where Chow runs.
- **`ChowGameObject`** marks a GameObject as one scripts are allowed to see, and connects it to
  your scope with `Attach(scope)`.
- **`ChowMonoBehaviour`** runs a Chow class as a component. Unity's events reach the class as
  `awake`, `start`, `update` and so on.
- **`[ChowExposed]`** marks the C# fields, properties and methods that scripts may use.

The bridge never runs code in your scope by itself. It looks classes up and calls them, and that
is all.

## A first component

```csharp
using Chow;
using Chow.Unity;
using UnityEngine;

public class SpinnerSetup : MonoBehaviour
{
    const string Script = @"
class Spinner:
    def __init__(self):
        self.speed = 90.0

    def update(self):
        rotate(self.game_object, self.speed * delta_time())
";

    void Awake()
    {
        var scope = new ChowScope();
        scope.AddFunction("delta_time", () => (ChowObject)(double)Time.deltaTime);
        scope.AddFunction("rotate", (target, degrees) =>
            target.As<ChowGameObject>().transform.Rotate(0f, (float)(double)degrees, 0f));

        ChowEngine.Run(Script, scope);

        gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["Spinner"]);
    }
}
```

Adding a `ChowMonoBehaviour` adds the `ChowGameObject` marker too.

## Events

A class defines only the events it wants. The names are in `ChowEventNames`.

| Chow method | Unity event |
| --- | --- |
| `awake` | `Awake` |
| `on_enable` | `OnEnable` |
| `start` | `Start` |
| `update` | `Update` |
| `fixed_update` | `FixedUpdate` |
| `late_update` | `LateUpdate` |
| `on_gui` | `OnGUI` |
| `on_disable` | `OnDisable` |
| `on_destroy` | `OnDestroy` |

- Each component gets its own instance of the class. `__init__` takes no arguments.
- `self.game_object` is set as soon as `__init__` returns, so `awake` is the first method that can
  use it. Passed to one of your C# functions, it is the object's `ChowGameObject`.
- A class can be chosen after Unity has already called `Awake` and `OnEnable`. Its `awake` and
  `on_enable` then run straight away, and its `start` before its first frame, so it never misses
  the start of its life.
- The methods are found once, when the instance is made.

## Choosing the class

Give the component the class itself, from wherever you have it:

```csharp
behaviour.SetClass(scope["Door"]);
```

Or give it a name, in code or in the Inspector, to be looked up in the scope the object is
attached to:

```csharp
gameObject.GetComponent<ChowGameObject>().Attach(scope);
behaviour.ClassName = "doors.Door";   // Name, module.Name or package.module.Name
```

The order doesn't matter: a name set before `Attach` waits for it. Only a lookup happens, so a
class in a module is found once a script has imported that module. A class that isn't found is
logged as an error, and looked for again the next time you call `Attach` with the same scope.

A component runs one class for its whole life. To run another, destroy the component and add a
new one.

## Errors

An error raised by Chow code is logged to the console with the line it came from, with the
component as its context, and the component carries on. Override `OnScriptError` to do something
else:

```csharp
public class StrictBehaviour : ChowMonoBehaviour
{
    protected override void OnScriptError(ChowException error, string eventName)
    {
        base.OnScriptError(error, eventName);
        enabled = false;
    }
}
```

An exception thrown by one of your own C# functions is not caught. It reaches Unity like any
other.

## Writing part of a component in C#

Derive from `ChowMonoBehaviour` and override the `Begin…` and `End…` method of an event. They run
before and after the Chow method, and they run whether or not the component has a Chow class.

```csharp
public class Door : ChowMonoBehaviour
{
    [ChowExposed] public bool isOpen;

    protected override void BeginUpdate()
    {
        // Runs every frame, before the Chow class's update.
    }
}
```

Unity's own event methods (`Awake`, `Update` and the rest) belong to `ChowMonoBehaviour`. Use the
`Begin…` and `End…` methods instead of declaring them again.

## Not there yet

- Scripts can't use `[ChowExposed]` members yet. The marked members are found and named
  (`isOpen` becomes `is_open`), but Chow has no way for a script to read a C# object's members.
  Until it does, share what scripts need as functions in the scope.
- A `Transform` for scripts, the hierarchy of marked objects, `get_component`, and wrappers for
  Unity's own components such as `Rigidbody`.
- A time limit for scripts. A script that loops forever stops the game.
- Builds made with IL2CPP have not been tried.
