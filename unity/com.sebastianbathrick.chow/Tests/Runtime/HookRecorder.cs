using System;
using System.Collections.Generic;

namespace Chow.Unity.Tests
{
    /// <summary>A C# component built on ChowMonoBehaviour that records every hook it is given.</summary>
    class HookRecorder : ChowMonoBehaviour
    {
        [NonSerialized] public List<string> Calls = new List<string>();

        protected override void BeginAwake() => Calls.Add(nameof(BeginAwake));

        protected override void EndAwake() => Calls.Add(nameof(EndAwake));

        protected override void BeginOnEnable() => Calls.Add(nameof(BeginOnEnable));

        protected override void EndOnEnable() => Calls.Add(nameof(EndOnEnable));

        protected override void BeginStart() => Calls.Add(nameof(BeginStart));

        protected override void EndStart() => Calls.Add(nameof(EndStart));

        protected override void BeginUpdate() => Calls.Add(nameof(BeginUpdate));

        protected override void EndUpdate() => Calls.Add(nameof(EndUpdate));

        protected override void BeginFixedUpdate() => Calls.Add(nameof(BeginFixedUpdate));

        protected override void EndFixedUpdate() => Calls.Add(nameof(EndFixedUpdate));

        protected override void BeginLateUpdate() => Calls.Add(nameof(BeginLateUpdate));

        protected override void EndLateUpdate() => Calls.Add(nameof(EndLateUpdate));

        protected override void BeginOnGUI() => Calls.Add(nameof(BeginOnGUI));

        protected override void EndOnGUI() => Calls.Add(nameof(EndOnGUI));

        protected override void BeginOnDisable() => Calls.Add(nameof(BeginOnDisable));

        protected override void EndOnDisable() => Calls.Add(nameof(EndOnDisable));

        protected override void BeginOnDestroy() => Calls.Add(nameof(BeginOnDestroy));

        protected override void EndOnDestroy() => Calls.Add(nameof(EndOnDestroy));
    }
}
