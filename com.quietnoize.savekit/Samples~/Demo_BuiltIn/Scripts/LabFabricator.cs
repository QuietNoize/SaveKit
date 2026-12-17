namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using UnityEngine;

    /// <summary>
    /// Spawns a non-physics holographic beacon prefab at runtime.
    /// Demonstrates SaveKit's prefab tracking and recreation across saves/loads.
    /// </summary>
    [AddComponentMenu("")]
    public class LabFabricator : LabInteractable
    {
        [SerializeField] private GameObject m_beaconPrefab;
        [SerializeField] private Vector3 m_spawnOffset = new Vector3(0f, 0.9f, -1.8f);
        [SerializeField] private float m_spacing = 1.4f;

        private int m_spawnedCount;

        public override string GetPrompt(LabPlayerController player)
        {
            return "[E] Fabricate Beacon Prefab";
        }

        public override void Interact(LabPlayerController player)
        {
            if (m_beaconPrefab == null)
            {
                Debug.LogWarning("[SaveKit Mini-Lab] Beacon prefab is not assigned.", this);
                return;
            }

            int col = m_spawnedCount % 3;
            int row = m_spawnedCount / 3;
            Vector3 offset = m_spawnOffset + new Vector3((col - 1) * m_spacing, 0f, -row * m_spacing);
            GameObject instance = Instantiate(m_beaconPrefab, transform.position + offset, Quaternion.identity);
            m_spawnedCount++;
            instance.name = $"HoloBeacon_{m_spawnedCount}";
        }
    }
}
