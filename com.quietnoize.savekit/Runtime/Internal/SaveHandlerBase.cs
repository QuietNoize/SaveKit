namespace QuietNoize.SaveKit.Internal
{
    using QuietNoize.SaveKit.Internal.Data;
    using UnityEngine;

    public abstract class SaveHandlerBase : MonoBehaviour
    {
        internal abstract int Order { get; }

        internal abstract bool TryGetSnapshot(out GameObjectSnapshot snapshot);
    }
}
