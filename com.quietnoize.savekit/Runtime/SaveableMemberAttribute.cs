namespace QuietNoize.SaveKit
{
    using System;

    /// <summary>
    /// Marks a field or property to be included in SaveKit serialization
    /// without requiring Unity's <see cref="UnityEngine.SerializeField"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public sealed class SaveableMemberAttribute : Attribute { }
}