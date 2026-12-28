using System.Collections.Generic;
using Chow.Bytecode;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.SourceData
{
    /// <summary>
    /// A class object produced by a <c>class</c> declaration. Methods and class-level variables
    /// share a single attribute table, as they do in Python: a method is just a class attribute that
    /// happens to hold a <see cref="SourceFunction"/>.
    /// </summary>
    sealed class SourceClass : SourceObject
    {
        const string RepresentationFormat = "<class '{0}'>";
        const string QualifiedNameTypeErrorFormat = "type __qualname__ must be a str, not {0}";
        const string NameAssignmentTypeErrorFormat = "can only assign string to {0}.{1}, not '{2}'";
        const string NameWithNullError = "type name must not contain null characters";

        // The shortest of __name__, __qualname__ and __class__, which every class answers itself.
        const int ShortestTypeAttributeLength = 8;

        // Attribute errors raised from the object itself have no instruction pointer to draw a line
        // number from; the Processor pre-checks with TryGetAttribute so its errors keep theirs.
        const int NoLineNumber = -1;

        /// <summary>The method name the VM calls when constructing an instance.</summary>
        public const string InitializerName = "__init__";

        readonly Dictionary<string, SourceValue> _attributes;

        public override DataType Type => DataType.Class;

        /// <summary>
        /// (CPython: <c>__name__</c>) The class name as written in source, until a script assigns
        /// another. Used for diagnostics. Attribute errors name the class itself, so a missing
        /// attribute reads <c>'Counter' object has no attribute 'x'</c>; anywhere else a class's
        /// type is <c>type</c>.
        /// </summary>
        public string Name { get; private set; }

        /// <summary>
        /// (CPython: <c>__qualname__</c>) The path to the class from the top of its module, such as
        /// <c>outer.&lt;locals&gt;.Point</c>. The reprs of the class and of its instances show it.
        /// </summary>
        public string QualifiedName { get; private set; }

        public SourceClass(string name, Dictionary<string, SourceValue> attributes)
            : this(name, name, attributes)
        {
        }

        SourceClass(string name, string qualifiedName, Dictionary<string, SourceValue> attributes)
        {
            Name = name;
            QualifiedName = qualifiedName;
            _attributes = attributes;
        }

        /// <summary>
        /// (CPython: type_new) Makes the class <paramref name="definition"/> describes of the
        /// variables its body assigned. Looks for the body's <c>__qualname__</c> and <c>__doc__</c>
        /// only where the definition says the body could have set them.
        /// </summary>
        /// <param name="definition">The class statement.</param>
        /// <param name="bodyVariables">What the body assigned. The class keeps this dictionary.</param>
        public static SourceClass FromBody(ClassDefinition definition, Dictionary<string, SourceValue> bodyVariables)
        {
            if (definition.IsSetByInstructions || definition.BodyNamesQualifiedName)
            {
                return FromBody(definition.Name, bodyVariables);
            }

            // A docstring was set when the body began, and nothing can take a variable out again.
            if (definition.Docstring == null
                && !(definition.BodyNamesDoc && bodyVariables.ContainsKey(SourceObjectConsts.ModuleDocVariable)))
            {
                bodyVariables.Add(SourceObjectConsts.ModuleDocVariable, SourceValue.None);
            }

            return new SourceClass(definition.Name, definition.QualifiedName, bodyVariables);
        }

        /// <summary>
        /// (CPython: type_new) Makes a class of the variables its body assigned. The body's
        /// <c>__qualname__</c> is taken out of them, and a body with no docstring gets a
        /// <c>__doc__</c> of <c>None</c>.
        /// </summary>
        /// <param name="name">The class name as written in source.</param>
        /// <param name="bodyVariables">What the body assigned. The class keeps this dictionary.</param>
        public static SourceClass FromBody(string name, Dictionary<string, SourceValue> bodyVariables)
        {
            var qualifiedName = name;

            if (bodyVariables.TryGetValue(SourceObjectConsts.QualifiedNameAttribute, out var qualifiedNameValue))
            {
                if (qualifiedNameValue.DataType != DataType.Str)
                {
                    throw new DataTypeException(
                        string.Format(QualifiedNameTypeErrorFormat, DataTypeNames.GetTypeName(qualifiedNameValue)));
                }

                qualifiedName = qualifiedNameValue.ToString();
                bodyVariables.Remove(SourceObjectConsts.QualifiedNameAttribute);
            }

            if (!bodyVariables.ContainsKey(SourceObjectConsts.ModuleDocVariable))
            {
                bodyVariables.Add(SourceObjectConsts.ModuleDocVariable, SourceValue.None);
            }

            return new SourceClass(name, qualifiedName, bodyVariables);
        }

        /// <summary>
        /// Looks up an attribute of the class itself, as <c>Point.x</c> does: its name, qualified
        /// name or type, or else a method or class variable. Returns <see langword="false"/> when
        /// the name is not defined, letting the caller raise the error with a source line number
        /// attached.
        /// </summary>
        public bool TryGetAttribute(string name, out SourceValue value)
        {
            // (CPython: type_getattro) What every class has comes first, so a class variable of the
            // same name doesn't hide it.
            if (name.Length >= ShortestTypeAttributeLength && name[0] == '_' && TryGetTypeAttribute(name, out value))
            {
                return true;
            }

            return _attributes.TryGetValue(name, out value);
        }

        /// <summary>
        /// Looks up a method or class variable and nothing else, which is what an instance finds
        /// through its class. An instance has no <c>__name__</c>.
        /// </summary>
        public bool TryGetOwnAttribute(string name, out SourceValue value)
        {
            return _attributes.TryGetValue(name, out value);
        }

        bool TryGetTypeAttribute(string name, out SourceValue value)
        {
            switch (name)
            {
                case SourceObjectConsts.ModuleNameVariable:
                    value = new SourceValue(Name);
                    return true;
                case SourceObjectConsts.QualifiedNameAttribute:
                    value = new SourceValue(QualifiedName);
                    return true;
                case TypeObjects.ClassAttribute:
                    value = TypeObjects.Type;
                    return true;
                default:
                    value = default(SourceValue);
                    return false;
            }
        }

        // (CPython: type_set_name, type_set_qualname)
        bool TrySetTypeAttribute(string name, ref SourceValue value)
        {
            switch (name)
            {
                case SourceObjectConsts.ModuleNameVariable:
                    ThrowIfNotText(name, ref value);

                    if (value.ToString().IndexOf('\0') >= 0)
                    {
                        throw new ValueException(NameWithNullError);
                    }

                    Name = value.ToString();
                    return true;
                case SourceObjectConsts.QualifiedNameAttribute:
                    ThrowIfNotText(name, ref value);
                    QualifiedName = value.ToString();
                    return true;
                case TypeObjects.ClassAttribute:
                    throw TypeObjects.CreateClassAssignmentError(value);
                default:
                    return false;
            }
        }

        void ThrowIfNotText(string attrName, ref SourceValue value)
        {
            if (value.DataType != DataType.Str)
            {
                throw new DataTypeException(
                    string.Format(NameAssignmentTypeErrorFormat, Name, attrName, DataTypeNames.GetTypeName(value)));
            }
        }

        /// <summary>
        /// Retrieves what the class holds as <c>__init__</c>, or returns <see langword="false"/>
        /// when it holds nothing. That is any value: Python calls whatever is there.
        /// </summary>
        public bool TryGetInitializer(out SourceValue initializer)
        {
            return _attributes.TryGetValue(InitializerName, out initializer);
        }

        public override SourceValue GetAttribute(SourceValue name)
        {
            var attrName = name.ToString();

            return TryGetAttribute(attrName, out var value)
                ? value
                : throw new AttributeException(Name, attrName, NoLineNumber);
        }

        public override void SetAttribute(SourceValue name, SourceValue value)
        {
            var attrName = name.ToString();

            if (attrName.Length >= ShortestTypeAttributeLength
                && attrName[0] == '_'
                && TrySetTypeAttribute(attrName, ref value))
            {
                return;
            }

            _attributes[attrName] = value;
        }

        public override List<string> Directory => new List<string>(_attributes.Keys);

        public override string ToRepresentation()
        {
            return string.Format(RepresentationFormat, QualifiedName);
        }
    }
}
