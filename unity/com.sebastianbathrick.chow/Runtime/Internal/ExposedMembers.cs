using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;

namespace Chow.Unity.Internal
{
    /// <summary>The kind of C# member an <see cref="ExposedMember"/> is.</summary>
    enum ExposedMemberKind
    {
        Field,
        Property,
        Method,
    }

    /// <summary>A member marked with <see cref="ChowExposedAttribute"/>.</summary>
    sealed class ExposedMember
    {
        /// <summary>The name scripts use for the member.</summary>
        public string ChowName { get; }

        /// <summary>The member itself: the most derived one, if it overrides another.</summary>
        public MemberInfo Member { get; }

        /// <summary>Whether the member is a field, a property or a method.</summary>
        public ExposedMemberKind Kind { get; }

        /// <summary>Whether the member belongs to the type instead of to each object.</summary>
        public bool IsStatic { get; }

        /// <summary>Whether scripts could read the member's value. Always false for a method.</summary>
        public bool CanRead { get; }

        /// <summary>Whether scripts could assign to the member. Always false for a method.</summary>
        public bool CanWrite { get; }

        public ExposedMember(
            string chowName,
            MemberInfo member,
            ExposedMemberKind kind,
            bool isStatic,
            bool canRead,
            bool canWrite)
        {
            ChowName = chowName;
            Member = member;
            Kind = kind;
            IsStatic = isStatic;
            CanRead = canRead;
            CanWrite = canWrite;
        }
    }

    /// <summary>
    /// Finds the members of a type that are marked with <see cref="ChowExposedAttribute"/>, whatever
    /// their access level, including those of its base types.
    /// </summary>
    static class ExposedMembers
    {
        const BindingFlags DeclaredMembers = BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        const string InitOnlySetterModifier = "System.Runtime.CompilerServices.IsExternalInit";

        // A type's members never change while the program runs, so this only saves repeating the
        // reflection. It holds nothing about scopes, scripts or scenes.
        static readonly ConcurrentDictionary<Type, IReadOnlyList<ExposedMember>> Cache =
            new ConcurrentDictionary<Type, IReadOnlyList<ExposedMember>>();

        /// <summary>
        /// The exposed members of <paramref name="type"/>, most derived type first.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">
        /// Two members would have the same name in Chow, a member's Chow name isn't one Chow accepts,
        /// or an indexer is marked.
        /// </exception>
        public static IReadOnlyList<ExposedMember> Of(Type type)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return Cache.GetOrAdd(type, Find);
        }

        /// <summary>
        /// The name scripts know <paramref name="type"/> by, if the type itself is marked. A mark on a
        /// base class doesn't count.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">The name isn't one Chow accepts.</exception>
        public static bool TryGetClassName(Type type, out string className)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            var attribute = (ChowExposedAttribute)Attribute.GetCustomAttribute(
                type,
                typeof(ChowExposedAttribute),
                false);

            if (attribute == null)
            {
                className = null;
                return false;
            }

            className = attribute.Name ?? type.Name;

            if (!ChowNames.IsIdentifier(className))
            {
                throw new InvalidOperationException(
                    $"{type.FullName} can't be exposed as '{className}', which Chow doesn't accept as a " +
                    "name. Give it one with [ChowExposed(\"Name\")].");
            }

            return true;
        }

        static IReadOnlyList<ExposedMember> Find(Type type)
        {
            var members = new List<ExposedMember>();
            var byChowName = new Dictionary<string, ExposedMember>(StringComparer.Ordinal);

            // An overriding member and the one it overrides are the same member to a script. The most
            // derived one is met first, and the rest are skipped.
            var listedSlots = new HashSet<MethodInfo>();

            for (var current = type; current != null; current = current.BaseType)
            {
                foreach (var member in current.GetMembers(DeclaredMembers))
                {
                    if (!(member is FieldInfo) && !(member is PropertyInfo) && !(member is MethodInfo))
                    {
                        continue;
                    }

                    var attribute = (ChowExposedAttribute)Attribute.GetCustomAttribute(
                        member,
                        typeof(ChowExposedAttribute),
                        true);

                    if (attribute == null)
                    {
                        continue;
                    }

                    var slot = FindSlot(member);

                    if (slot != null && !listedSlots.Add(slot))
                    {
                        continue;
                    }

                    var exposed = Create(member, attribute);

                    if (byChowName.TryGetValue(exposed.ChowName, out var other))
                    {
                        throw new InvalidOperationException(
                            $"{Describe(other.Member)} and {Describe(member)} would both be " +
                            $"'{exposed.ChowName}' in Chow. Give one of them another name with " +
                            "[ChowExposed(\"name\")].");
                    }

                    byChowName.Add(exposed.ChowName, exposed);
                    members.Add(exposed);
                }
            }

            return members.AsReadOnly();
        }

        // The method a virtual member was first declared as, which every override of it shares.
        static MethodInfo FindSlot(MemberInfo member)
        {
            switch (member)
            {
                case MethodInfo method:
                    return method.GetBaseDefinition();
                case PropertyInfo property:
                    return (property.GetGetMethod(true) ?? property.GetSetMethod(true))?.GetBaseDefinition();
                default:
                    return null;
            }
        }

        static ExposedMember Create(MemberInfo member, ChowExposedAttribute attribute)
        {
            string chowName;

            try
            {
                chowName = attribute.Name ?? ChowNames.FromMember(member.Name);
            }
            catch (ArgumentException)
            {
                chowName = string.Empty;
            }

            if (!ChowNames.IsIdentifier(chowName))
            {
                throw new InvalidOperationException(
                    $"{Describe(member)} can't be exposed as '{chowName}', which Chow doesn't accept as " +
                    "a name. Give it one with [ChowExposed(\"name\")].");
            }

            switch (member)
            {
                case FieldInfo field:
                    return new ExposedMember(
                        chowName,
                        field,
                        ExposedMemberKind.Field,
                        field.IsStatic,
                        true,
                        !field.IsInitOnly && !field.IsLiteral);

                case PropertyInfo property:
                    return CreateForProperty(chowName, property);

                default:
                    var method = (MethodInfo)member;

                    return new ExposedMember(
                        chowName,
                        method,
                        ExposedMemberKind.Method,
                        method.IsStatic,
                        false,
                        false);
            }
        }

        static ExposedMember CreateForProperty(string chowName, PropertyInfo property)
        {
            if (property.GetIndexParameters().Length > 0)
            {
                throw new InvalidOperationException(
                    $"{Describe(property)} is an indexer, which can't be exposed. Expose a method instead.");
            }

            var getter = property.GetGetMethod(true);
            var setter = property.GetSetMethod(true);

            // A setter that is harder to reach than its getter, as in { get; private set; }, was
            // narrowed on purpose, so scripts don't get it either.
            var canWrite = setter != null
                && !IsInitOnly(setter)
                && (getter == null || AccessRank(setter) >= AccessRank(getter));

            return new ExposedMember(
                chowName,
                property,
                ExposedMemberKind.Property,
                (getter ?? setter).IsStatic,
                getter != null,
                canWrite);
        }

        static bool IsInitOnly(MethodInfo setter)
        {
            foreach (var modifier in setter.ReturnParameter.GetRequiredCustomModifiers())
            {
                if (modifier.FullName == InitOnlySetterModifier)
                {
                    return true;
                }
            }

            return false;
        }

        // MethodAttributes orders access from private (1) up to public (6).
        static int AccessRank(MethodInfo method)
        {
            return (int)(method.Attributes & MethodAttributes.MemberAccessMask);
        }

        static string Describe(MemberInfo member)
        {
            return $"{member.DeclaringType?.Name}.{member.Name}";
        }
    }
}
