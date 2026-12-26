using System.Collections.Generic;

namespace Chow.SourceData
{
    interface ISourceObject
    {
        // ---------------- Type ----------------

        DataType Type { get; }

        string TypeName { get; }

        // ---------------- String representations ----------------

        string ToRepresentation();

        // ---------------- Truthiness & length ----------------

        bool Truthiness { get; }
        int Length { get; }

        // ---------------- Attribute protocol ----------------

        SourceValue GetAttribute(SourceValue name);

        void SetAttribute(SourceValue name, SourceValue value);

        void DeleteAttribute(SourceValue name);

        List<string> Directory { get; }

        // ---------------- Built-in methods ----------------

        bool TryGetMethod(string name, out SourceValue method);

        // ---------------- Item (container) protocol ----------------

        SourceValue GetItem(SourceValue key);

        void SetItem(SourceValue key, SourceValue value);

        void DeleteItem(SourceValue key);

        void AppendItem(SourceValue value);

        // ---------------- Membership & iteration ----------------

        bool Contains(SourceValue value);

        SourceIterator GetIterator();

        SourceIterator GetReversedIterator();

        // ---------------- Equality & hashing ----------------

        bool EqualsTo(SourceObject other);

        int HashCode();

        // ---------------- Callability ----------------

        SourceValue Call(params SourceValue[] args);

        SourceValue Call(SourceValue arg1, SourceValue arg2, params SourceValue[] args);

        // ----------------- Type Conversion --------------------

        SourceValue ToSourceValue();
    }
}
