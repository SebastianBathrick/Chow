using System.Collections.Generic;

namespace Chow.SourceData
{
    /// <summary>
    /// A type: what <c>type(x)</c> answers with. It is either a user-defined class, which a
    /// <c>class</c> statement makes (<see cref="SourceClass"/>), or a built-in type such as
    /// <c>int</c> (<see cref="SourceBuiltInType"/>). (CPython: <c>PyTypeObject</c>)
    /// </summary>
    abstract class SourceType : SourceObject
    {
        /// <summary>
        /// The length of the shortest of <c>__name__</c>, <c>__qualname__</c>, <c>__module__</c>
        /// and <c>__class__</c>: the names a type may answer itself, ahead of its table. Testing a
        /// name's length and first character first keeps every other lookup away from them.
        /// </summary>
        protected const int ShortestTypeAttributeLength = 8;

        /// <summary>
        /// Every type has this tag and no other value has it, so the tag alone says that a value
        /// is a type.
        /// </summary>
        public sealed override DataType Type => DataType.Class;

        /// <summary>(CPython: <c>__name__</c>) The type's name.</summary>
        public abstract string Name { get; }

        /// <summary>
        /// (CPython: <c>tp_dict</c>) The type's own attributes by name. For a user-defined class
        /// these are its methods and class variables.
        /// </summary>
        protected Dictionary<string, SourceValue> Attributes { get; }

        protected SourceType(Dictionary<string, SourceValue> attributes)
        {
            Attributes = attributes;
        }

        /// <summary>
        /// Looks up an attribute of the type itself, as <c>Point.x</c> and <c>int.__name__</c> do.
        /// Returns <see langword="false"/> when the type has none of that name, which lets the
        /// caller raise the error with a source line number attached.
        /// </summary>
        /// <remarks>
        /// Not virtual on purpose: the VM calls it for every attribute read from a type, and as a
        /// virtual call that read measured 5% slower on .NET 10.
        /// </remarks>
        public bool TryGetAttribute(string name, out SourceValue value)
        {
            // (CPython: type_getattro) What every type has comes first, so a class variable of the
            // same name doesn't hide it.
            if (name.Length >= ShortestTypeAttributeLength && name[0] == '_' && TryGetTypeAttribute(name, out value))
            {
                return true;
            }

            return Attributes.TryGetValue(name, out value);
        }

        /// <summary>
        /// Looks up one of the attributes the type answers itself, such as <c>__name__</c>. Only
        /// called with a name of at least <see cref="ShortestTypeAttributeLength"/> characters
        /// that starts with an underscore.
        /// </summary>
        protected abstract bool TryGetTypeAttribute(string name, out SourceValue value);
    }
}
