using System;
using System.Collections.Generic;
using Chow.Interpreter.Exceptions;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.SourceData
{
    /// <summary>
    /// A built-in type: one CPython defines as a class, such as <c>int</c> or <c>list</c>, or one
    /// with no built-in name, such as <c>NoneType</c>. Its repr is <c>&lt;class 'int'&gt;</c>.
    /// </summary>
    /// <remarks>
    /// Calling one runs the type's own code and no Chow code, as calling a
    /// <see cref="SourceBuiltIn"/> does, so the VM calls it directly as well.
    /// </remarks>
    abstract class SourceBuiltInType : SourceType
    {
        const string ReprFormat = "<class '{0}'>";
        const string BuiltInModuleName = "builtins";
        const string ImmutableTypeErrorFormat = "cannot set '{0}' attribute of immutable type '{1}'";

        // Attribute errors raised from the object itself have no instruction pointer to draw a line
        // number from; the Processor pre-checks with TryGetAttribute so its errors keep theirs.
        const int NoLineNumber = -1;

        // A built-in type has nothing in its table yet and can't be assigned to, so every built-in
        // type shares this one. Nothing writes to it, which is what lets any number of threads
        // read it.
        static readonly Dictionary<string, SourceValue> NoAttributes = new Dictionary<string, SourceValue>();

        protected SourceBuiltInType() : base(NoAttributes)
        {
        }

        /// <summary>The type's name and the argument counts a call of it accepts.</summary>
        public abstract BuiltInSignature Signature { get; }

        /// <inheritdoc/>
        public sealed override string Name => Signature.Name;

        /// <summary>
        /// (Python: <c>__call__</c>) Checks the argument count, then runs the type's own code. A
        /// null <paramref name="args"/> is a call with no arguments.
        /// </summary>
        public sealed override SourceValue Call(params SourceValue[] args)
        {
            args = args ?? Array.Empty<SourceValue>();
            Signature.ThrowIfArityMismatch(args.Length);

            return Invoke(args);
        }

        public sealed override SourceValue Call(SourceValue arg1, SourceValue arg2, params SourceValue[] args)
        {
            return Call(SourceBuiltIn.JoinArguments(arg1, arg2, args));
        }

        /// <summary>
        /// Runs the call for a caller that has already checked the argument count against
        /// <see cref="Signature"/>, as the VM has. <paramref name="args"/> must not be null.
        /// </summary>
        public SourceValue CallChecked(SourceValue[] args)
        {
            return Invoke(args);
        }

        /// <summary>
        /// Runs the call. <paramref name="args"/> is never null, and its length is already within
        /// the limits of <see cref="Signature"/>.
        /// </summary>
        protected abstract SourceValue Invoke(SourceValue[] args);

        /// <summary>
        /// Looks up one of the attributes every type has: its name, its qualified name, which for a
        /// built-in is the same, and the module it is from.
        /// </summary>
        protected override bool TryGetTypeAttribute(string name, out SourceValue value)
        {
            switch (name)
            {
                case SourceObjectConsts.ModuleNameVariable:
                case SourceObjectConsts.QualifiedNameAttribute:
                    value = new SourceValue(Signature.Name);
                    return true;
                case SourceObjectConsts.ClassModuleAttribute:
                    value = new SourceValue(BuiltInModuleName);
                    return true;
                case TypeObjects.ClassAttribute:
                    value = TypeObjects.Type;
                    return true;
                default:
                    value = default(SourceValue);
                    return false;
            }
        }

        /// <inheritdoc/>
        public override SourceValue GetAttribute(SourceValue name)
        {
            var attrName = name.ToString();

            return TryGetAttribute(attrName, out var value)
                ? value
                : throw new AttributeException(TypeName, attrName, NoLineNumber);
        }

        /// <summary>(CPython: type_setattro) A built-in type can't be changed.</summary>
        public override void SetAttribute(SourceValue name, SourceValue value)
        {
            throw new DataTypeException(string.Format(ImmutableTypeErrorFormat, name.ToString(), Signature.Name));
        }

        /// <inheritdoc/>
        public override string ToRepresentation()
        {
            return string.Format(ReprFormat, Signature.Name);
        }
    }
}
