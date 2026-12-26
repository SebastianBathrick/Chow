namespace Chow.SourceData
{
    /// <summary>
    /// One method of a built-in type: its signature, and the id its type's
    /// <see cref="SourceObject.InvokeMethod"/> runs it by. Immutable, and shared by every object of
    /// the type.
    /// </summary>
    sealed class BuiltInMethodDefinition
    {
        public BuiltInMethodDefinition(BuiltInSignature signature, int methodId)
        {
            Signature = signature;
            MethodId = methodId;
        }

        public BuiltInSignature Signature { get; }

        /// <summary>Identifies the method to the type that declares it. Means nothing to any other type.</summary>
        public int MethodId { get; }
    }
}
