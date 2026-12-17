namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using UnityEngine;

    /// <summary>
    /// Sample ScriptableObject representing a security keycard asset.
    /// Demonstrates saving asset references via SaveKit's AssetRefRegistry.
    /// </summary>
    [CreateAssetMenu(fileName = "KeycardData", menuName = "SaveKit/Mini-Lab/Keycard Data")]
    public class LabKeycardData : ScriptableObject
    {
        [SerializeField] private string m_keycardName = "Keycard";
        [SerializeField] private int m_clearanceLevel = 1;
        [SerializeField] private Color m_accentColor = Color.cyan;

        public string KeycardName => m_keycardName;
        public int ClearanceLevel => m_clearanceLevel;
        public Color AccentColor => m_accentColor;
    }
}
