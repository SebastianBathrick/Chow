using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Chow.Interpreter.Exceptions;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.SourceData
{
    /// <summary>
    /// An instance produced by calling a <see cref="SourceClass"/>. Fields assigned through
    /// <c>self</c> live in this object's own table; anything not found there falls through to the
    /// class, which is how methods and class variables are reached.
    /// </summary>
    sealed class SourceClassInstance : SourceObject
    {
        const string RepresentationFormat = "<{0} object>";

        // Attribute errors raised from the object itself have no instruction pointer to draw a line
        // number from; the Processor pre-checks with TryGetAttribute so its errors keep theirs.
        const int NoLineNumber = -1;

        readonly Dictionary<string, SourceValue> _fields = new Dictionary<string, SourceValue>();

        public override DataType Type => DataType.Instance;

        /// <summary>The class this instance was constructed from.</summary>
        public SourceClass Class { get; private set; }

        /// <summary>
        /// The name reported in error messages. Instances report their class, as in Python, so a
        /// missing attribute reads <c>'Counter' object has no attribute 'x'</c>.
        /// </summary>
        public override string TypeName => Class.Name;

        public SourceClassInstance(SourceClass sourceClass)
        {
            Class = sourceClass;
        }

        /// <summary>
        /// Resolves an attribute against this instance's fields, then its class. A class attribute
        /// holding a function is bound to this instance so the call site does not have to pass
        /// <c>self</c> explicitly. Returns <see langword="false"/> when the name is defined by
        /// neither, letting the caller raise the error with a source line number attached.
        /// </summary>
        public bool TryGetAttribute(string name, out SourceValue value)
        {
            if (_fields.TryGetValue(name, out value))
            {
                return true;
            }

            if (!Class.TryGetOwnAttribute(name, out var classAttribute))
            {
                return TryGetClass(name, out value);
            }

            // Bound fresh on every access rather than cached, because class attributes stay mutable
            // after the class is built — a cached binding would survive a later rebind of the name.
            // A method that is already bound keeps the object it was taken from.
            value = classAttribute.ToObject() is SourceFunction method && !method.HasReceiver
                ? new SourceValue(method.Bind(new SourceValue(this))) : classAttribute;

            return true;
        }

        // (CPython: object.__class__) Looked for last, so a class with an attribute of its own called
        // __class__ shows that one. In a method of its own so that the lookups before it, which every
        // read of a field or method runs, don't pay for the value it makes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool TryGetClass(string name, out SourceValue value)
        {
            if (name != TypeObjects.ClassAttribute)
            {
                value = default(SourceValue);
                return false;
            }

            value = new SourceValue(Class);
            return true;
        }

        public override SourceValue GetAttribute(SourceValue name)
        {
            var attrName = name.ToString();

            return TryGetAttribute(attrName, out var value)
                ? value
                : throw new AttributeException(TypeName, attrName, NoLineNumber);
        }

        public override void SetAttribute(SourceValue name, SourceValue value)
        {
            var attrName = name.ToString();

            // Checked by length and first character before the text is compared, because every
            // assignment to a field comes through here.
            if (attrName.Length == TypeObjects.ClassAttribute.Length
                && attrName[0] == '_'
                && TrySetClass(attrName, value))
            {
                return;
            }

            // Any other write lands on the instance, so assigning a name a class variable already
            // holds shadows it here and leaves the class untouched.
            _fields[attrName] = value;
        }

        // (CPython: object_set_class) Assigning __class__ makes the object an instance of another
        // class, unless its class has an attribute of that name.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool TrySetClass(string attrName, SourceValue value)
        {
            if (attrName != TypeObjects.ClassAttribute || Class.TryGetOwnAttribute(attrName, out _))
            {
                return false;
            }

            // A built-in type is a type too, and can't take the place of a user-defined class.
            if (value.DataType != DataType.Class || !(value.ToObject() is SourceClass newClass))
            {
                throw TypeObjects.CreateClassAssignmentError(value);
            }

            Class = newClass;
            return true;
        }

        public override List<string> Directory
        {
            get
            {
                var names = new List<string>(_fields.Keys);

                foreach (var classAttrName in Class.Directory)
                {
                    if (!_fields.ContainsKey(classAttrName))
                    {
                        names.Add(classAttrName);
                    }
                }

                return names;
            }
        }

        public override string ToRepresentation()
        {
            return string.Format(RepresentationFormat, Class.QualifiedName);
        }
    }
}
