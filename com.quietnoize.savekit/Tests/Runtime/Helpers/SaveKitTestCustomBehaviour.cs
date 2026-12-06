namespace QuietNoize.SaveKit.Tests
{
    using QuietNoize.SaveKit.Serialization;
    using UnityEngine;

    /// <summary>
    /// A component that has its own <see cref="ComponentSerializerDefinition{T}"/>.
    /// </summary>
    internal class SaveKitTestCustomBehaviour : MonoBehaviour
    {
        public int Value = 1;
        public int Hidden = 2;
    }

    /// <summary>
    /// Offers only <c>Value</c> to SaveKit, so <c>Hidden</c> can never be saved.
    /// </summary>
    internal sealed class SaveKitTestCustomDefinition
        : ComponentSerializerDefinition<SaveKitTestCustomBehaviour>
    {
        protected override MemberSerializerDefinition[] GetMembers()
        {
            return new[] { new MemberSerializerDefinition("Value", typeof(int)) };
        }
    }
}
