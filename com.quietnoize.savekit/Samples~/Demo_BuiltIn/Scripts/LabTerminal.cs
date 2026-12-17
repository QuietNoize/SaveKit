namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using UnityEngine;

    /// <summary>
    /// Security terminal linked to a <see cref="LabDoor"/> via a saved component reference.
    /// Pressing E toggles the terminal and opens/closes the door.
    /// </summary>
    [AddComponentMenu("")]
    public class LabTerminal : LabInteractable, IPostLoadHandler
    {
        [SerializeField] private bool m_isActivated;
        [SerializeField] private LabDoor m_linkedDoor;
        [SerializeField] private Color m_inactiveColor = new Color(0.92f, 0.34f, 0.24f);
        [SerializeField] private Color m_activeColor = new Color(0.16f, 0.88f, 0.72f);

        private Renderer m_renderer;
        private MaterialPropertyBlock m_mpb;

        public bool IsActivated => m_isActivated;

        private void Awake()
        {
            m_renderer = GetComponent<Renderer>();
            m_mpb = new MaterialPropertyBlock();
            ApplyVisual();
        }

        public override string GetPrompt(LabPlayerController player)
        {
            return m_isActivated ? "[E] Lock Security Door" : "[E] Unlock Security Door";
        }

        public override void Interact(LabPlayerController player)
        {
            m_isActivated = !m_isActivated;
            if (m_linkedDoor != null)
                m_linkedDoor.SetOpen(m_isActivated);
            ApplyVisual();
        }

        public void OnPostLoad()
        {
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (m_renderer == null)
                return;

            Color c = m_isActivated ? m_activeColor : m_inactiveColor;
            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetColor("_Color", c);
            m_mpb.SetColor("_BaseColor", c);
            m_renderer.SetPropertyBlock(m_mpb);
        }
    }
}
