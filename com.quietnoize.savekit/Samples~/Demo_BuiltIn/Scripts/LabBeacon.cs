namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using UnityEngine;

    /// <summary>
    /// Simple non-physics spawned object that gently hovers in place.
    /// Saved and restored automatically by SaveKit via its prefab reference.
    /// </summary>
    [AddComponentMenu("")]
    public class LabBeacon : MonoBehaviour
    {
        [SerializeField] private float m_spinSpeed = 45f;

        private void Update()
        {
            transform.Rotate(Vector3.up, m_spinSpeed * Time.deltaTime, Space.World);
        }
    }
}
