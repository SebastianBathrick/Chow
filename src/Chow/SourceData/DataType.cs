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
        BuiltIn
    }
}
