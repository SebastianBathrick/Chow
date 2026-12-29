# Chow Use Case Examples

This folder contains example projects demonstrating how developers can implement Chow for a variety of use cases.

**Note:** These examples are not intended to be production-ready. Some projects may not use the latest features or patterns.

## Projects

- [`Chow.Examples.Blazor/Chow.Examples.Blazor.csproj`](Chow.Examples.Blazor/Chow.Examples.Blazor.csproj) — A Blazor WebAssembly code editor for writing and running Chow source in the browser. Shows a `ChowConsole` that sends `print` to the page, `input` to a native browser prompt popup and `clear` to the page's console, and surfacing Chow exceptions. A checkbox makes the console report how long each run took.