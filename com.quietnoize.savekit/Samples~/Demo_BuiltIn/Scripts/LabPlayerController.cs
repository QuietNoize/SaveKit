namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Clean non-physics player controller powered by <see cref="CharacterController"/>.
    /// Moves smoothly with full wall/door collision (never passes through walls, no Rigidbody).
    /// Also demonstrates <see cref="SaveableMemberAttribute"/> (private fields + Dictionary),
    /// ScriptableObject references, and <see cref="IPostLoadHandler"/>.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [AddComponentMenu("")]
    public class LabPlayerController : MonoBehaviour, IPreLoadHandler, IPostLoadHandler
    {
        [Header("Movement")]
        [SerializeField] private float m_moveSpeed = 6f;
        [SerializeField] private float m_interactRadius = 2.4f;

        [Header("Saved Equipment (ScriptableObject Ref)")]
        [SerializeField] private LabKeycardData m_equippedKeycard;

        [Header("Saved Gameplay State")]
        [SaveableMember] private int m_coresCollected;
        [SaveableMember] private int m_credits;
        [SaveableMember] private Dictionary<string, int> m_inventory = new Dictionary<string, int>();

        private static LabPlayerController s_activeInstance;
        private static string s_pendingReturnScene;

        private CharacterController m_controller;
        private Renderer m_renderer;
        private MaterialPropertyBlock m_mpb;
        private LabInteractable m_nearestInteractable;
        private float m_verticalVelocity;

        public int CoresCollected => m_coresCollected;
        public int Credits => m_credits;
        public LabKeycardData EquippedKeycard => m_equippedKeycard;
        public IReadOnlyDictionary<string, int> Inventory => m_inventory;
        public string CurrentPrompt => m_nearestInteractable != null ? m_nearestInteractable.GetPrompt(this) : string.Empty;
        public bool InputBlocked { get; set; }
        public int LoadCount { get; private set; }

        private void Awake()
        {
            if (s_activeInstance != null && s_activeInstance != this)
            {
                // Keep the player carried over from the previous scene and remove this scene's duplicate.
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            s_activeInstance = this;
            DontDestroyOnLoad(transform.root.gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;

            m_controller = GetComponent<CharacterController>();
            m_renderer = GetComponent<Renderer>();
            m_mpb = new MaterialPropertyBlock();
            ApplyVisual();
        }

        private void OnDestroy()
        {
            if (s_activeInstance == this)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                s_activeInstance = null;
            }
        }

        public static void SetPendingReturnScene(string sceneName)
        {
            s_pendingReturnScene = sceneName;
        }

        public static void ClearPendingReturnScene()
        {
            s_pendingReturnScene = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || string.IsNullOrEmpty(s_pendingReturnScene))
                return;

            string fromScene = s_pendingReturnScene;
            s_pendingReturnScene = null;

            LabScenePortal[] portals = FindObjectsByType<LabScenePortal>();
            for (int i = 0; i < portals.Length; i++)
            {
                LabScenePortal portal = portals[i];
                if (portal == null || portal.IsAdditive || portal.gameObject.scene != scene)
                    continue;

                if (portal.TargetSceneName == fromScene)
                {
                    Vector3 targetPos = portal.transform.position;
                    targetPos.y = transform.position.y;
                    TeleportTo(targetPos, transform.rotation);
                    return;
                }
            }
        }

        private void Update()
        {
            if (InputBlocked)
                return;

            MoveCharacter();
            UpdateNearestInteractable();

            if (m_nearestInteractable != null && LabInput.InteractPressed())
            {
                m_nearestInteractable.Interact(this);
            }
        }

        private void MoveCharacter()
        {
            Vector2 input = LabInput.ReadMove();
            Vector3 moveDir = new Vector3(input.x, 0f, input.y);
            if (moveDir.sqrMagnitude > 1f)
                moveDir.Normalize();

            if (moveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(moveDir, Vector3.up),
                    Time.deltaTime * 12f);
            }

            if (m_controller.isGrounded && m_verticalVelocity < 0f)
                m_verticalVelocity = -2f;
            else
                m_verticalVelocity += Physics.gravity.y * Time.deltaTime;

            Vector3 velocity = moveDir * m_moveSpeed;
            velocity.y = m_verticalVelocity;
            m_controller.Move(velocity * Time.deltaTime);
        }

        private void UpdateNearestInteractable()
        {
            m_nearestInteractable = null;
            float bestDistSq = m_interactRadius * m_interactRadius;

            LabInteractable[] all = FindObjectsByType<LabInteractable>();
            for (int i = 0; i < all.Length; i++)
            {
                LabInteractable item = all[i];
                if (item == null || !item.isActiveAndEnabled)
                    continue;

                Vector3 diff = item.transform.position - transform.position;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    m_nearestInteractable = item;
                }
            }
        }

        public void CollectCore(string label, int credits)
        {
            m_coresCollected++;
            m_credits += credits;

            if (!string.IsNullOrEmpty(label))
            {
                if (m_inventory.ContainsKey(label))
                    m_inventory[label]++;
                else
                    m_inventory[label] = 1;
            }
        }

        public void AddCredits(int amount)
        {
            m_credits += amount;
        }

        public void TeleportTo(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = m_controller != null && m_controller.enabled;
            if (wasEnabled)
                m_controller.enabled = false;

            transform.SetPositionAndRotation(position, rotation);
            m_verticalVelocity = 0f;
            Physics.SyncTransforms();

            if (wasEnabled)
                m_controller.enabled = true;
        }

        public void EquipKeycard(LabKeycardData keycard)
        {
            m_equippedKeycard = keycard;
            ApplyVisual();
        }

        public void OnPreLoad()
        {
            if (m_controller != null)
                m_controller.enabled = false;
        }

        public void OnPostLoad()
        {
            if (m_controller != null)
                m_controller.enabled = true;

            if (m_inventory == null)
                m_inventory = new Dictionary<string, int>();

            LoadCount++;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (m_renderer == null)
                return;

            Color c = m_equippedKeycard != null
                ? m_equippedKeycard.AccentColor
                : new Color(0.20f, 0.58f, 0.96f);

            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetColor("_Color", c);
            m_mpb.SetColor("_BaseColor", c);
            m_renderer.SetPropertyBlock(m_mpb);
        }
    }
}
