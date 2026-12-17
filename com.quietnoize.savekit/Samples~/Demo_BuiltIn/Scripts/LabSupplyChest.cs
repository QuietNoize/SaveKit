namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using UnityEngine;

    /// <summary>
    /// Lab supply crate that grants credits and optionally equips a ScriptableObject keycard.
    /// </summary>
    [AddComponentMenu("")]
    public class LabSupplyChest : LabInteractable, IPostLoadHandler
    {
        [SerializeField] private bool m_isOpened;
        [SerializeField] private int m_creditReward = 100;
        [SerializeField] private LabKeycardData m_rewardKeycard;
        [SerializeField] private Color m_closedColor = new Color(0.34f, 0.40f, 0.50f);
        [SerializeField] private Color m_openedColor = new Color(0.95f, 0.72f, 0.22f);

        private Renderer m_renderer;
        private MaterialPropertyBlock m_mpb;

        public bool IsOpened => m_isOpened;

        private void Awake()
        {
            m_renderer = GetComponent<Renderer>();
            m_mpb = new MaterialPropertyBlock();
            ApplyVisual();
        }

        public override string GetPrompt(LabPlayerController player)
        {
            if (m_isOpened)
                return "Supply Crate (Empty)";

            string extra = m_rewardKeycard != null ? $" + {m_rewardKeycard.KeycardName}" : "";
            return $"[E] Open Supply Crate (+{m_creditReward} cr{extra})";
        }

        public override void Interact(LabPlayerController player)
        {
            if (m_isOpened || player == null)
                return;

            m_isOpened = true;
            player.AddCredits(m_creditReward);

            if (m_rewardKeycard != null)
                player.EquipKeycard(m_rewardKeycard);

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

            Color c = m_isOpened ? m_openedColor : m_closedColor;
            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetColor("_Color", c);
            m_mpb.SetColor("_BaseColor", c);
            m_renderer.SetPropertyBlock(m_mpb);
        }
    }
}
