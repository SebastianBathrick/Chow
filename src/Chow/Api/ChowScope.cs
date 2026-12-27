namespace Chow
{
    /// <summary>
    /// Represents a Chow scope, a named collection of variable bindings. A scope can be supplied to
    /// either <see cref="ChowEngine"/> <c>Run</c> overload to carry variable state across separate
    /// executions.
    /// </summary>
    public class ChowScope : IChowObject
    {
        /// <summary>
        /// The number of variables defined in the scope. The built-in functions aren't among them.
        /// </summary>
        public int Length => WrappedObject.Length;

        /// <inheritdoc/>
        public bool IsNone => WrappedObject.IsNone;

        /// <inheritdoc/>
        public bool IsList => WrappedObject.IsList;

        /// <inheritdoc/>
        public bool IsDictionary => WrappedObject.IsDictionary;

        /// <inheritdoc/>
        public bool IsScope => WrappedObject.IsScope;

        /// <inheritdoc/>
        public bool IsString => WrappedObject.IsString;

        /// <inheritdoc/>
        public bool IsClass => WrappedObject.IsClass;

        /// <inheritdoc/>
        public bool IsClassInstance => WrappedObject.IsClassInstance;

        internal ChowObject WrappedObject
        {
            get;
        }

        /// <summary>
        /// Gets or sets the value of the named variable, defining it if absent. A variable with the name
        /// of a built-in function, such as <c>max</c>, takes its place in this scope. The built-in
        /// functions themselves aren't variables of the scope: run a built-in's name, as in
        /// <c>ChowEngine.Run("max")</c>, to get it.
        /// </summary>
        /// <param name="key">The name of the variable to look up or assign.</param>
        /// <returns>The value of the named variable.</returns>
        public ChowObject this[ChowObject key]
        {
            get => WrappedObject[key];
            set => WrappedObject[key] = value;
        }

        /// <summary>Creates a new, empty Chow scope.</summary>
        public ChowScope()
        {
            WrappedObject = (ChowObject)ChowObjectFactory.CreateScope();
        }

        internal ChowScope(ChowObject wrappedObject)
        {
            WrappedObject = wrappedObject;
        }

        /// <summary>Converts a <see cref="ChowScope"/> to a <see cref="ChowObject"/>.</summary>
        public static implicit operator ChowObject(ChowScope scope)
        {
            return scope.WrappedObject;
        }

        /// <summary>Converts a <see cref="ChowObject"/> to a <see cref="ChowScope"/>.</summary>
        public static implicit operator ChowScope(ChowObject obj)
        {
            return new ChowScope(obj);
        }

        /// <summary>Returns the Chow string representation of this scope.</summary>
        /// <returns>The string representation of this scope.</returns>
        public override string ToString()
        {
            return WrappedObject.ToString();
        }
    }
}
