using System;
using Chow.SourceData;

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
        /// The number of variables defined in the scope. The built-in functions aren't among them, nor
        /// are modules that no script has imported yet. A module's <c>__name__</c> and the rest of its
        /// metadata are variables like any other.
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
        /// <para>
        /// Assigning a <see cref="ChowModule"/> makes it available for scripts to import under that name.
        /// They don't see it until they do, but the indexer returns it straight away.
        /// </para>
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

        /// <summary>
        /// Looks up the named variable, without the exception the indexer throws for one that isn't
        /// defined.
        /// </summary>
        /// <param name="name">The name of the variable to look up.</param>
        /// <param name="value">The value of the variable, or the Chow <c>None</c> object if there is no
        /// such variable.</param>
        /// <returns>Whether there is a variable called <paramref name="name"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
        public bool TryGetValue(string name, out ChowObject value)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            var scope = (SourceScope)ApiConverter.Convert(this).ToObject();

            if (scope.TryGetItem(name, out var sourceValue))
            {
                value = ApiConverter.ConvertToClass(sourceValue);
                return true;
            }

            value = ChowObject.None;
            return false;
        }

        #region Function Methods

        /// <summary>
        /// Defines a function that takes no arguments and returns a value, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Func<ChowObject> function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        /// <summary>
        /// Defines a function that takes no arguments and returns nothing, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Action function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        /// <summary>
        /// Defines a function that takes one argument and returns a value, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Func<ChowObject, ChowObject> function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        /// <summary>
        /// Defines a function that takes one argument and returns nothing, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Action<ChowObject> function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        /// <summary>
        /// Defines a function that takes two arguments and returns a value, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Func<ChowObject, ChowObject, ChowObject> function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        /// <summary>
        /// Defines a function that takes two arguments and returns nothing, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Action<ChowObject, ChowObject> function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        /// <summary>
        /// Defines a function that takes three arguments and returns a value, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Func<ChowObject, ChowObject, ChowObject, ChowObject> function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        /// <summary>
        /// Defines a function that takes three arguments and returns nothing, for scripts to call by
        /// <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the variable that holds the function.</param>
        /// <param name="function">The host code to run, which can be a lambda.</param>
        public void AddFunction(string name, Action<ChowObject, ChowObject, ChowObject> function)
        {
            this[name] = function ?? throw new ArgumentNullException(nameof(function));
        }

        #endregion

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
