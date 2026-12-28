namespace Chow.Unity
{
    /// <summary>
    /// The names of the methods a Chow class can define to be told about Unity's events. Each is
    /// Unity's own name in Python style.
    /// </summary>
    public static class ChowEventNames
    {
        /// <summary>Called once, before any other event.</summary>
        public const string Awake = "awake";

        /// <summary>Called each time the component becomes enabled and active.</summary>
        public const string OnEnable = "on_enable";

        /// <summary>Called once, before the first <see cref="Update"/>.</summary>
        public const string Start = "start";

        /// <summary>Called every frame.</summary>
        public const string Update = "update";

        /// <summary>Called on every physics step.</summary>
        public const string FixedUpdate = "fixed_update";

        /// <summary>Called every frame, after every <see cref="Update"/>.</summary>
        public const string LateUpdate = "late_update";

        /// <summary>Called for each of Unity's immediate mode GUI events, often several times a frame.</summary>
        public const string OnGui = "on_gui";

        /// <summary>Called each time the component becomes disabled or inactive.</summary>
        public const string OnDisable = "on_disable";

        /// <summary>Called once, when the component is destroyed.</summary>
        public const string OnDestroy = "on_destroy";
    }
}
