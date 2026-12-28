using System;

namespace Chow.Unity
{
    /// <summary>
    /// Marks a field, property or method as one that Chow scripts are allowed to use, or gives a class
    /// the name scripts know it by. Members without it stay out of scripts' reach.
    /// <para>
    /// Scripts see a member under its Python-style name: <c>isOpen</c> and <c>IsOpen</c> both become
    /// <c>is_open</c>, and <c>Open()</c> becomes <c>open()</c>. Pass a name to choose another one.
    /// </para>
    /// </summary>
    [AttributeUsage(
        AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method | AttributeTargets.Class,
        Inherited = true)]
    public sealed class ChowExposedAttribute : Attribute
    {
        /// <summary>
        /// The name scripts use, or <see langword="null"/> to derive it from the member's own name.
        /// </summary>
        public string Name { get; }

        /// <summary>Exposes the member under a name derived from its own.</summary>
        public ChowExposedAttribute()
        {
        }

        /// <summary>Exposes the member under <paramref name="name"/>, used exactly as written.</summary>
        /// <param name="name">The name scripts use for the member.</param>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
        public ChowExposedAttribute(string name)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
        }
    }
}
