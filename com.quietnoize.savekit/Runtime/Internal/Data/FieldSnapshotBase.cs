namespace QuietNoize.SaveKit.Internal.Data
{
    using System;

    [Serializable]
    internal abstract class MemberSnapshotBase
    {
        internal abstract string Name { get; }
        internal abstract string FieldType { get; }
        internal abstract object Value { get; }
    }
}
