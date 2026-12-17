namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using UnityEngine;

    /// <summary>
    /// Collectible energy core destroyed on pickup.
    /// With <see cref="GameObjectSaveHandler"/>, SaveKit creates a tombstone so it stays
    /// permanently collected after reloading or returning to the scene.
    /// </summary>
    [AddComponentMenu("")]
    public class LabCorePickup : MonoBehaviour
    {
        [SerializeField] private string m_coreLabel = "Energy Core";
        [SerializeField] private int m_creditValue = 25;
        [SerializeField] private float m_spinSpeed = 90f;
        [SerializeField] private float m_bobAmplitude = 0.14f;
        [SerializeField] private float m_bobSpeed = 2.5f;

        private Vector3 m_startPos;

        private void Awake()
        {
            m_startPos = transform.position;
        }

        private void Update()
        {
            transform.Rotate(Vector3.up, m_spinSpeed * Time.deltaTime, Space.World);
            Vector3 p = m_startPos;
            p.y += Mathf.Sin(Time.time * m_bobSpeed) * m_bobAmplitude;
            transform.position = p;
        }

        private void OnTriggerEnter(Collider other)
        {
            LabPlayerController player = other.GetComponent<LabPlayerController>();
            if (player == null)
                return;

            player.CollectCore(m_coreLabel, m_creditValue);
            Destroy(gameObject);
        }
    }
}
