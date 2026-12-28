# Chow for Unity

This folder holds the Unity bridge for Chow: a Unity package that runs Chow classes as components
and lets a game choose what its scripts can reach.

It is kept apart from the interpreter. Nothing here is part of `Chow.slnx`, the NuGet package or
CI, and the bridge uses only Chow's public API.

| Path | What it is |
| --- | --- |
| `com.sebastianbathrick.chow/` | The Unity package. Its own README describes the API. |
| `build-chow-dll.ps1` | Builds `src/Chow` and copies `Chow.dll` into the package. |

## Setting up

1. Build Chow into the package. Do this once after cloning, and again after changing anything
   under `src/Chow`:

   ```powershell
   ./unity/build-chow-dll.ps1
   ```

2. Add the package to a Unity project: **Window > Package Manager > + > Install package from
   disk**, and pick `unity/com.sebastianbathrick.chow/package.json`.

3. To run the package's tests from that project, add this to the project's
   `Packages/manifest.json`, next to `dependencies`:

   ```json
   "testables": ["com.sebastianbathrick.chow"]
   ```

Build the DLL before Unity opens the project. `Chow.dll`, `Chow.pdb` and `Chow.xml` are not
committed, but their `.meta` files are, and Unity removes a `.meta` file whose asset is missing.

## Running the tests

In the Editor: **Window > General > Test Runner**.

From the command line, with the [Unity CLI](https://docs.unity.com/en-us/unity-cli) and the project
closed in the Editor:

```powershell
unity test <project> --mode EditMode
unity test <project> --mode PlayMode
```

The EditMode tests cover the logic that needs no scene. The PlayMode tests run Chow classes as
components inside Unity.

One PlayMode fixture, `CostMeasurement`, is not a test. It logs what a thousand components cost
each frame, and runs only when asked for by name:

```powershell
unity test <project> --mode PlayMode --filter CostMeasurement
```

## Committing

Unity writes a `.meta` file beside every file and folder in the package. Commit them with the
files they belong to: they hold the ids Unity uses to tell assets apart.
