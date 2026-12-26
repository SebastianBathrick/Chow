namespace Chow.SourceData
{
    enum DataType : byte
    {
        None,
        Bool,
        Object,
        Long,
        Double,
        Str,
        List,
        Dict,
        Range,
        Function,
        Slice,
        Scope,
        Class,
        Instance,
        DictKeys,
        DictValues,
        Iterator,
        Set,
        FrozenSet,
        BuiltIn,

        /// <summary>
        /// An int too large for <see cref="Long"/>. A number that fits in 64 bits is always a
        /// <see cref="Long"/>, so the two kinds never hold equal numbers.
        /// </summary>
        BigInt
    }
}
