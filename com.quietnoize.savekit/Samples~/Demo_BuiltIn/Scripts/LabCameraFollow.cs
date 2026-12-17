namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using UnityEngine;

    /// <summary>
    /// Smooth angled follow camera keeping the Mini-Lab readable and framed cleanly.
    /// Tracks and saves target position and rotation instead of Transform, and snaps to them via <see cref="ApplyTargetTransform"/>.
    /// </summary>
    [AddComponentMenu("")]
    public class LabCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform m_target;
        [SerializeField] private Vector3 m_offset = new Vector3(0f, 11.5f, -9.5f);
        [SerializeField] private float m_smoothSpeed = 8f;

        [SaveableMember] private Vector3 m_targetPosition;
        [SaveableMember] private Quaternion m_targetRotation = Quaternion.identity;

        private void Awake()
        {
            m_targetPosition = transform.position;
            m_targetRotation = transform.rotation;
        }

        private void LateUpdate()
        {
            if (m_target == null)
            {
                LabPlayerController player = FindAnyObjectByType<LabPlayerController>();
                if (player != null)
                    m_target = player.transform;
                else
                    return;
            }

            Vector3 lookTarget = m_target.position + Vector3.up * 0.5f;
            m_targetPosition = m_target.position + m_offset;
            Vector3 direction = lookTarget - m_targetPosition;
            if (direction.sqrMagnitude > 0.0001f)
                m_targetRotation = Quaternion.LookRotation(direction, Vector3.up);

            transform.position = Vector3.Lerp(transform.position, m_targetPosition, Time.deltaTime * m_smoothSpeed);
            transform.LookAt(lookTarget);
        }

        /// <summary>
        /// Immediately snaps the camera to the stored target position and rotation.
        /// </summary>
        public void ApplyTargetTransform()
        {
            transform.SetPositionAndRotation(m_targetPosition, m_targetRotation);
        }
    }
}
