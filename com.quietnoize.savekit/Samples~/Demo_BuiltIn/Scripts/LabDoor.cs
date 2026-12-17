namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using UnityEngine;

    /// <summary>
    /// Security door that slides open smoothly when unlocked via a linked <see cref="LabTerminal"/>.
    /// Zero physics: pure state + transform animation.
    /// </summary>
    [AddComponentMenu("")]
    public class LabDoor : MonoBehaviour, IPostLoadHandler
    {
        [SerializeField] private bool m_isOpen;
        [SerializeField] private Vector3 m_closedLocalPos;
        [SerializeField] private Vector3 m_openOffset = new Vector3(0f, 3.2f, 0f);
        [SerializeField] private float m_slideSpeed = 5f;
        [SerializeField] private Color m_lockedColor = new Color(0.86f, 0.36f, 0.20f);
        [SerializeField] private Color m_openColor = new Color(0.18f, 0.78f, 0.88f);

        private Renderer m_renderer;
        private MaterialPropertyBlock m_mpb;

        public bool IsOpen => m_isOpen;

        private void Awake()
        {
            m_renderer = GetComponent<Renderer>();
            m_mpb = new MaterialPropertyBlock();
            if (m_closedLocalPos == Vector3.zero)
                m_closedLocalPos = transform.localPosition;
            ApplyInstantState();
        }

        private void Update()
        {
            Vector3 target = m_isOpen ? m_closedLocalPos + m_openOffset : m_closedLocalPos;
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, Time.deltaTime * m_slideSpeed);
        }

        public void SetOpen(bool isOpen)
        {
            m_isOpen = isOpen;
            ApplyColor();
        }

        public void Toggle()
        {
            SetOpen(!m_isOpen);
        }

        public void OnPostLoad()
        {
            ApplyInstantState();
        }

        private void ApplyInstantState()
        {
            transform.localPosition = m_isOpen ? m_closedLocalPos + m_openOffset : m_closedLocalPos;
            ApplyColor();
        }

        private void ApplyColor()
        {
            if (m_renderer == null)
                return;

            Color c = m_isOpen ? m_openColor : m_lockedColor;
            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetColor("_Color", c);
            m_mpb.SetColor("_BaseColor", c);
            m_renderer.SetPropertyBlock(m_mpb);
        }
    }
}
