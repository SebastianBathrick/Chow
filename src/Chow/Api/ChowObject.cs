using System;
using System.Numerics;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow
{
    /// <summary>
    /// Represents a single Chow object, such as an <c>int</c>, <c>float</c>, <c>str</c>, <c>bool</c>,
    /// <c>None</c>, <c>list</c>, <c>dict</c>, or <c>scope</c>.
    /// <para>
    /// A Chow object can be created from and converted to common .NET types, and provides access to
    /// the items, attributes, and methods of Chow collections and callables.
    /// </para>
    /// </summary>
    public sealed class ChowObject : IChowObject
    {
        // Errors raised by a host call have no line of Chow source behind them.
        const int NoLineNumber = -1;

        ISourceObject _srcObj;

        /// <summary>The Chow <c>None</c> object, representing the absence of a value.</summary>
        public static ChowObject None { get; }
            = (ChowObject)ApiConverter.Convert(SourceValue.None);

        internal SourceValue SourceValue { get; }

        /// <inheritdoc/>
        public bool IsNone => SourceValue.IsNone;

        /// <inheritdoc/>
        public bool IsList => SourceValue.IsList;

        /// <inheritdoc/>
        public bool IsDictionary => SourceValue.IsDictionary;

        /// <inheritdoc/>
        public bool IsScope => SourceValue.IsScope;

        /// <inheritdoc/>
        public bool IsString => SourceValue.IsString;

        /// <inheritdoc/>
        public bool IsClass => SourceValue.IsClass && SourceValue.ToObject() is SourceClass;

        /// <inheritdoc/>
        public bool IsClassInstance => SourceValue.IsClassInstance;

        /// <summary>
        /// The name of the Chow class this object belongs to: the declaring class for an instance,
        /// or its own name for a class. <c>null</c> for every other kind of object.
        /// </summary>
        public string ClassName
        {
            get
            {
                switch (SourceValue.ToObject())
                {
                    case SourceClassInstance instance:
                        return instance.TypeName;
                    case SourceClass sourceClass:
                        return sourceClass.Name;
                    default:
                        return null;
                }
            }
        }

        ISourceObject SourceObject => _srcObj ?? (_srcObj = SourceValue.ToISourceObject());

        /// <summary>
        /// The number of items in this object, for collection-like objects such as lists,
        /// dictionaries, strings, and ranges.
        /// </summary>
        public int Length => SourceObject.Length;

        /// <summary>
        /// Gets or sets the item associated with <paramref name="key"/>, for indexable objects such
        /// as lists and dictionaries. For lists, the key is the integer index; for dictionaries, it
        /// is the entry's key.
        /// </summary>
        /// <param name="key">The index or key identifying the item to read or write.</param>
        /// <returns>The object stored at <paramref name="key"/>.</returns>
        public ChowObject this[ChowObject key]
        {
            get => new ChowObject(SourceObject.GetItem(key.SourceValue));
            set => SourceObject.SetItem(key.SourceValue, value.SourceValue);
        }
        
        // This is primarily for testing. Avoid using internally if possible
        internal ChowObject(SourceValue srcVal)
        {
            SourceValue = srcVal;
        }

        internal ChowObject(ref SourceValue srcVal)
        {
            SourceValue = srcVal;
        }
        
        /// <summary>Retrieves a named attribute from this object.</summary>
        /// <param name="name">The name of the attribute to retrieve.</param>
        /// <returns>The requested attribute.</returns>
        /// <exception cref="RuntimeException">
        /// This object has no attribute called <paramref name="name"/>, or its type does not support
        /// attributes at all.
        /// </exception>
        public ChowObject GetAttribute(ChowObject name)
        {
            try
            {
                var attr = SourceObject.GetAttribute(name.SourceValue);
                var chowVal = new ChowObject(attr);
                return chowVal;
            }
            catch (NotSupportedException)
            {
                // Types with no attribute protocol fall through to the SourceObject base, which
                // signals that with a plain .NET exception. Reading an attribute they do not have is
                // an AttributeError from the host's point of view, same as any missing name.
                throw AttributeNotSupported(name);
            }
        }

        /// <summary>
        /// Assigns <paramref name="value"/> to a named attribute of this object, adding the
        /// attribute if it does not already exist. Supported by Chow classes and their instances.
        /// </summary>
        /// <param name="name">The name of the attribute to assign.</param>
        /// <param name="value">The value to assign to the attribute.</param>
        /// <exception cref="RuntimeException">
        /// This object's type does not support attribute assignment.
        /// </exception>
        public void SetAttribute(ChowObject name, ChowObject value)
        {
            try
            {
                SourceObject.SetAttribute(name.SourceValue, value.SourceValue);
            }
            catch (NotSupportedException)
            {
                throw AttributeNotSupported(name);
            }
        }

        AttributeException AttributeNotSupported(ChowObject name)
        {
            return new AttributeException(
                DataTypeNames.GetTypeName(SourceValue),
                name.ToString(),
                NoLineNumber);
        }


        /// <summary>
        /// Invokes a named method on this object, passing the supplied arguments.
        /// </summary>
        /// <param name="methodName">The name of the method to invoke.</param>
        /// <param name="args">The arguments to pass to the method.</param>
        /// <returns>The object returned by the method.</returns>
        public ChowObject CallMethod(string methodName, params ChowObject[] args)
        {
            return InvokeMethod(methodName, ApiConverter.Convert(args));
        }

        /// <summary>
        /// Invokes a named method on this object, passing native .NET values as the arguments. A
        /// <see langword="null"/> argument is passed as the Chow <c>None</c> object.
        /// </summary>
        /// <param name="methodName">The name of the method to invoke.</param>
        /// <param name="args">The arguments to pass to the method.</param>
        /// <returns>The object returned by the method.</returns>
        public ChowObject CallMethod(string methodName, params object[] args)
        {
            return InvokeMethod(methodName, ApiConverter.ConvertHostArguments(args));
        }

        /// <summary>
        /// Invokes this object itself, passing the supplied arguments. Calling a class constructs an
        /// instance of it, the same as calling the class from Chow source.
        /// </summary>
        /// <param name="args">The arguments to pass to the call.</param>
        /// <returns>
        /// The object the call returned, or the Chow <c>None</c> object when it returned nothing.
        /// </returns>
        public ChowObject CallSelf(params ChowObject[] args)
        {
            return InvokeSelf(ApiConverter.Convert(args));
        }

        /// <summary>
        /// Invokes this object itself, passing native .NET values as the arguments. A
        /// <see langword="null"/> argument is passed as the Chow <c>None</c> object. Calling a class
        /// constructs an instance of it, the same as calling the class from Chow source.
        /// </summary>
        /// <param name="args">The arguments to pass to the call.</param>
        /// <returns>
        /// The object the call returned, or the Chow <c>None</c> object when it returned nothing.
        /// </returns>
        public ChowObject CallSelf(params object[] args)
        {
            return InvokeSelf(ApiConverter.ConvertHostArguments(args));
        }

        ChowObject InvokeMethod(string methodName, SourceValue[] args)
        {
            var methodAttr = SourceObject.GetAttribute(methodName);

            return (ChowObject)ChowEngine.Call(ref methodAttr, args);
        }

        ChowObject InvokeSelf(SourceValue[] args)
        {
            var callee = SourceValue;

            return (ChowObject)ChowEngine.Call(ref callee, args);
        }

        /// <summary>Returns this object as the requested host type.</summary>
        /// <typeparam name="T">The host type to return the object as.</typeparam>
        /// <returns>This object as <typeparamref name="T"/>.</returns>
        public T As<T>()
        {
            return (T)SourceValue.ToObject();
        }


        /// <summary>
        /// Returns the Chow string representation of this object, matching how Chow's <c>str</c>
        /// renders it.
        /// </summary>
        /// <returns>The string representation of this object.</returns>
        public override string ToString()
        {
            return SourceValue;
        }

        #region Create Methods

        /// <summary>Creates a Chow object from a native .NET value.</summary>
        /// <param name="netVal">The .NET value to wrap, such as a primitive, string, collection, or
        /// delegate, that the resulting Chow object represents.</param>
        /// <returns>A Chow object representing <paramref name="netVal"/>.</returns>
        public static ChowObject Create(object netVal)
        {
            return (ChowObject)ChowObjectFactory.CreateObject(netVal);
        }

        /// <summary>Creates a new, empty Chow list.</summary>
        /// <returns>An empty Chow list.</returns>
        public static ChowObject CreateList()
        {
            // Cast, because IChowObject has no public API or implicit operators for the client
            return (ChowObject)ChowObjectFactory.CreateList();
        }

        /// <summary>Creates a new, empty Chow dictionary.</summary>
        /// <returns>An empty Chow dictionary.</returns>
        public static ChowObject CreateDictionary()
        {
            // Cast, because IChowObject has no public API or implicit operators for the client
            return (ChowObject)ChowObjectFactory.CreateDict();
        }

        /// <summary>
        /// Creates a new, empty Chow scope, which can be passed to the engine to share state across
        /// executions.
        /// </summary>
        /// <returns>An empty Chow scope.</returns>
        public static ChowObject CreateScope()
        {
            // Cast, because IChowObject has no public API or implicit operators for the client
            return (ChowObject)ChowObjectFactory.CreateScope();
        }

        #endregion

        #region Implicit Operators

        /// <summary>Converts a host <see cref="bool"/> to a Chow <c>bool</c>.</summary>
        public static implicit operator ChowObject(bool value)
        {
            return new ChowObject(new SourceValue(value));
        }

        /// <summary>Converts this object to a host <see cref="bool"/>.</summary>
        public static implicit operator bool(ChowObject @object)
        {
            return @object.SourceValue.ToBool();
        }

        /// <summary>Converts a host <see cref="long"/> to a Chow <c>int</c>.</summary>
        public static implicit operator ChowObject(long value)
        {
            return new ChowObject(value);
        }

        /// <summary>Converts this object to a host <see cref="long"/>.</summary>
        /// <exception cref="RuntimeException">
        /// This object is an <c>int</c> too large for a <see cref="long"/>: an
        /// <c>OverflowError</c>. Convert to a <see cref="BigInteger"/> to receive an <c>int</c> of
        /// any size.
        /// </exception>
        public static implicit operator long(ChowObject @object)
        {
            return @object.SourceValue.ToLong();
        }

        /// <summary>
        /// Converts a host <see cref="BigInteger"/> to a Chow <c>int</c>. A Chow <c>int</c> has no
        /// size limit, so every value converts.
        /// </summary>
        public static implicit operator ChowObject(BigInteger value)
        {
            return new ChowObject(new SourceValue(value));
        }

        /// <summary>
        /// Converts this object to a host <see cref="BigInteger"/>, as Chow's <c>int()</c> converts
        /// it: an <c>int</c> of any size keeps its value, a <c>float</c> loses its fraction, and a
        /// <c>str</c> is read as decimal digits.
        /// </summary>
        public static implicit operator BigInteger(ChowObject @object)
        {
            return @object.SourceValue.ToInteger().ToBigInteger();
        }

        /// <summary>Converts a host <see cref="double"/> to a Chow <c>float</c>.</summary>
        public static implicit operator ChowObject(double value)
        {
            return new ChowObject(value);
        }

        /// <summary>Converts this object to a host <see cref="double"/>.</summary>
        public static implicit operator double(ChowObject @object)
        {
            return @object.SourceValue.ToDouble();
        }

        /// <summary>Converts a host <see cref="string"/> to a Chow <c>str</c>.</summary>
        public static implicit operator ChowObject(string value)
        {
            return new ChowObject(value);
        }

        // ---- Host delegates taking native .NET values ----

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes no arguments and returns
        /// nothing.
        /// </summary>
        public static implicit operator ChowObject(Action value)
        {
            SourceValue Wrapper(SourceValue[] _)
            {
                value();
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes no arguments and returns an
        /// object.
        /// </summary>
        public static implicit operator ChowObject(Func<object> value)
        {
            SourceValue Wrapper(SourceValue[] _)
            {
                return ApiConverter.ConvertHostValue(value());
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes a single argument and returns
        /// nothing.
        /// </summary>
        public static implicit operator ChowObject(Action<object> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(ArgAt(args, 0));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes two arguments and returns
        /// nothing.
        /// </summary>
        public static implicit operator ChowObject(Action<object, object> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(ArgAt(args, 0), ArgAt(args, 1));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes three arguments and returns
        /// nothing.
        /// </summary>
        public static implicit operator ChowObject(Action<object, object, object> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(ArgAt(args, 0), ArgAt(args, 1), ArgAt(args, 2));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes a single argument and returns an
        /// object.
        /// </summary>
        public static implicit operator ChowObject(Func<object, object> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ApiConverter.ConvertHostValue(value(ArgAt(args, 0)));
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes two arguments and returns an
        /// object.
        /// </summary>
        public static implicit operator ChowObject(Func<object, object, object> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ApiConverter.ConvertHostValue(value(ArgAt(args, 0), ArgAt(args, 1)));
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes three arguments and returns an
        /// object.
        /// </summary>
        public static implicit operator ChowObject(Func<object, object, object, object> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ApiConverter.ConvertHostValue(
                    value(ArgAt(args, 0), ArgAt(args, 1), ArgAt(args, 2)));
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes multiple arguments and returns
        /// nothing.
        /// </summary>
        public static implicit operator ChowObject(Action<object[]> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(SourceValue.ToObjects(args ?? Array.Empty<SourceValue>()));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes multiple arguments and returns
        /// an object.
        /// </summary>
        public static implicit operator ChowObject(Func<object[], object> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ApiConverter.ConvertHostValue(
                    value(SourceValue.ToObjects(args ?? Array.Empty<SourceValue>())));
            }

            return ToCallable(Wrapper);
        }

        // ---- Host delegates taking Chow objects ----

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes no arguments and returns a Chow
        /// object.
        /// </summary>
        public static implicit operator ChowObject(Func<ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] _)
            {
                return ToSourceValue(value());
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes a single Chow object and returns
        /// nothing. A call that supplies no argument passes the Chow <c>None</c> object.
        /// </summary>
        public static implicit operator ChowObject(Action<ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(ChowArgAt(args, 0));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes two Chow objects and returns
        /// nothing.
        /// </summary>
        public static implicit operator ChowObject(Action<ChowObject, ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(ChowArgAt(args, 0), ChowArgAt(args, 1));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes three Chow objects and returns
        /// nothing.
        /// </summary>
        public static implicit operator ChowObject(Action<ChowObject, ChowObject, ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(ChowArgAt(args, 0), ChowArgAt(args, 1), ChowArgAt(args, 2));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes a single Chow object and returns
        /// a Chow object.
        /// </summary>
        public static implicit operator ChowObject(Func<ChowObject, ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ToSourceValue(value(ChowArgAt(args, 0)));
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes two Chow objects and returns a
        /// Chow object.
        /// </summary>
        public static implicit operator ChowObject(Func<ChowObject, ChowObject, ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ToSourceValue(value(ChowArgAt(args, 0), ChowArgAt(args, 1)));
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes three Chow objects and returns a
        /// Chow object.
        /// </summary>
        public static implicit operator ChowObject(
            Func<ChowObject, ChowObject, ChowObject, ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ToSourceValue(
                    value(ChowArgAt(args, 0), ChowArgAt(args, 1), ChowArgAt(args, 2)));
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes multiple Chow objects and
        /// returns nothing.
        /// </summary>
        public static implicit operator ChowObject(Action<ChowObject[]> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                value(ApiConverter.ConvertToClass(args));
                return SourceValue.None;
            }

            return ToCallable(Wrapper);
        }

        /// <summary>
        /// Converts a host delegate into a Chow callable that takes multiple Chow objects and
        /// returns a Chow object.
        /// </summary>
        public static implicit operator ChowObject(Func<ChowObject[], ChowObject> value)
        {
            SourceValue Wrapper(SourceValue[] args)
            {
                return ToSourceValue(value(ApiConverter.ConvertToClass(args)));
            }

            return ToCallable(Wrapper);
        }

        // Wraps a delegate as the callable shape the VM invokes directly, bypassing the interop
        // dispatch it would otherwise have to match the host delegate's type against.
        static ChowObject ToCallable(Func<SourceValue[], SourceValue> wrapper)
        {
            return new ChowObject(new SourceValue(wrapper));
        }

        // A host delegate returning null is treated as Chow's None, matching how the object-based
        // delegate conversions handle a null result.
        static SourceValue ToSourceValue(ChowObject result)
        {
            return result is null ? SourceValue.None : result.SourceValue;
        }

        // Arguments a call did not supply arrive as absent rather than as an error, so a delegate
        // declaring more parameters than the call passes still runs.
        static object ArgAt(SourceValue[] args, int index)
        {
            return args != null && args.Length > index ? args[index].ToObject() : null;
        }

        static ChowObject ChowArgAt(SourceValue[] args, int index)
        {
            return args != null && args.Length > index ? ApiConverter.ConvertToClass(args[index]) : None;
        }

        /// <summary>
        /// Determines whether two <see cref="ChowObject"/>s represent equal objects.
        /// </summary>
        public static bool operator ==(ChowObject l, ChowObject r)
        {
            if (ReferenceEquals(l, r))
            {
                return true;
            }

            if (l is null || r is null)
            {
                return false;
            }

            return l.SourceValue.Equals(r.SourceValue);
        }

        /// <summary>
        /// Determines whether two <see cref="ChowObject"/>s represent unequal objects.
        /// </summary>
        public static bool operator !=(ChowObject l, ChowObject r)
        {
            return !(l == r);
        }

        /// <summary>Determines whether this object equals a host <see cref="bool"/>.</summary>
        public static bool operator ==(ChowObject l, bool r)
        {
            return l?.SourceValue.ToBool() == r;
        }

        /// <summary>
        /// Determines whether this object differs from a host <see cref="bool"/>.
        /// </summary>
        public static bool operator !=(ChowObject l, bool r)
        {
            return !(l == r);
        }

        /// <summary>Determines whether this object equals a host <see cref="long"/>.</summary>
        public static bool operator ==(ChowObject l, long r)
        {
            // An int too large for a long equals none, and asking doesn't raise the
            // OverflowError that converting it would.
            if (!(l is null) && l.SourceValue.DataType == DataType.BigInt)
            {
                return false;
            }

            return l?.SourceValue.ToLong() == r;
        }

        /// <summary>
        /// Determines whether this object differs from a host <see cref="long"/>.
        /// </summary>
        public static bool operator !=(ChowObject l, long r)
        {
            return !(l == r);
        }

        /// <summary>
        /// Determines whether this object equals a host <see cref="BigInteger"/>.
        /// </summary>
        public static bool operator ==(ChowObject l, BigInteger r)
        {
            return !(l is null) && l.SourceValue.ToInteger().ToBigInteger() == r;
        }

        /// <summary>
        /// Determines whether this object differs from a host <see cref="BigInteger"/>.
        /// </summary>
        public static bool operator !=(ChowObject l, BigInteger r)
        {
            return !(l == r);
        }

        /// <summary>
        /// Determines whether this object equals a host <see cref="double"/>.
        /// </summary>
        public static bool operator ==(ChowObject l, double r)
        {
            return !(l is null) && l.SourceValue.ToDouble().Equals(r);
        }

        /// <summary>
        /// Determines whether this object differs from a host <see cref="double"/>.
        /// </summary>
        public static bool operator !=(ChowObject l, double r)
        {
            return !(l == r);
        }

        #endregion

        #region Equality Methods

        /// <summary>
        /// Determines whether this object equals the object represented by another
        /// <see cref="ChowObject"/>.
        /// </summary>
        /// <param name="obj">The object to compare against.</param>
        /// <returns><c>true</c> if <paramref name="obj"/> is a <see cref="ChowObject"/>
        /// representing an equal object; otherwise, <c>false</c>.</returns>
        public override bool Equals(object obj)
        {
            return obj is ChowObject other && SourceValue.Equals(other.SourceValue);
        }

        /// <summary>Returns a hash code for this object.</summary>
        /// <returns>A hash code for this object.</returns>
        public override int GetHashCode()
        {
            return SourceValue.GetHashCode();
        }

        #endregion


    }
}
