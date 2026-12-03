namespace QuietNoize.SaveKit.Tests
{
    /// <summary>
    /// Used to check that members declared in base classes are discovered and restored.
    /// </summary>
    internal class SaveKitTestDerivedBehaviour : SaveKitTestBehaviour
    {
        public int DerivedField = 9;
    }
}
