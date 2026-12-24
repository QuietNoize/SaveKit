namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using System.Threading.Tasks;
    using QuietNoize.SaveKit;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Persistent full-screen black fade overlay for scene transitions.
    /// Automatically listens to <see cref="SceneLoader"/> and <see cref="SaveManager"/> load events
    /// and clears once scene loading completes.
    /// </summary>
    [AddComponentMenu("")]
    public class LabSceneFader : MonoBehaviour
    {
        [SerializeField] private float m_fadeInDuration = 0.18f;
        [SerializeField] private float m_fadeOutDuration = 0.30f;

        private static LabSceneFader s_instance;

        private CanvasGroup m_canvasGroup;
        private Image m_overlayImage;
        private int m_activeLoads;
        private bool m_manualHold;
        private float m_targetAlpha;

        public static LabSceneFader EnsureInstance()
        {
            if (s_instance != null)
                return s_instance;

            var existing = FindAnyObjectByType<LabSceneFader>();
            if (existing != null)
            {
                s_instance = existing;
                return s_instance;
            }

            var go = new GameObject("LabSceneFader");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<LabSceneFader>();
            return s_instance;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            DontDestroyOnLoad(gameObject);
            BuildOverlay();
        }

        private void OnEnable()
        {
            SceneLoader.OnOperationStarted += HandleSceneOperationStarted;
            SceneLoader.OnOperationCompleted += HandleSceneOperationCompleted;
            SaveManager.OnOperationStarted += HandleSaveOperationStarted;
            SaveManager.OnOperationCompleted += HandleSaveOperationCompleted;
        }

        private void OnDisable()
        {
            SceneLoader.OnOperationStarted -= HandleSceneOperationStarted;
            SceneLoader.OnOperationCompleted -= HandleSceneOperationCompleted;
            SaveManager.OnOperationStarted -= HandleSaveOperationStarted;
            SaveManager.OnOperationCompleted -= HandleSaveOperationCompleted;
        }

        private void OnDestroy()
        {
            if (s_instance == this)
                s_instance = null;
        }

        private void Update()
        {
            // Safety guard: never leave the screen stuck black if an event was missed.
            if (!m_manualHold && !SceneLoader.IsBusy && !SaveManager.IsBusy && m_activeLoads > 0)
            {
                m_activeLoads = 0;
            }

            bool shouldBeBlack = m_manualHold || m_activeLoads > 0;
            m_targetAlpha = shouldBeBlack ? 1f : 0f;

            float duration = shouldBeBlack ? m_fadeInDuration : m_fadeOutDuration;
            float speed = duration > 0.001f ? 1f / duration : 100f;
            float next = Mathf.MoveTowards(m_canvasGroup.alpha, m_targetAlpha, speed * Time.unscaledDeltaTime);
            m_canvasGroup.alpha = next;

            if (m_overlayImage != null)
                m_overlayImage.raycastTarget = next > 0.05f;
        }

        /// <summary>
        /// Fades the screen to solid black before starting a scene transition.
        /// </summary>
        public async Task FadeToBlackAsync()
        {
            m_manualHold = true;
            m_targetAlpha = 1f;

            while (m_canvasGroup != null && m_canvasGroup.alpha < 0.99f)
            {
                await Task.Yield();
            }
        }

        /// <summary>
        /// Releases a manual fade hold if a transition fails before starting.
        /// </summary>
        public void ReleaseHold()
        {
            m_manualHold = false;
        }

        private void HandleLoadStarted()
        {
            m_activeLoads++;
            m_manualHold = false;
            m_targetAlpha = 1f;
        }

        private void HandleLoadCompleted()
        {
            m_activeLoads = Mathf.Max(0, m_activeLoads - 1);
            if (m_activeLoads == 0 && !SceneLoader.IsBusy && !SaveManager.IsBusy)
            {
                m_manualHold = false;
                m_targetAlpha = 0f;
            }
        }

        private void HandleSaveOperationStarted(SaveOperation operation)
        {
            if (operation == SaveOperation.Load)
                HandleLoadStarted();
        }

        private void HandleSceneOperationStarted(SceneOperation operation)
        {
            if (operation == SceneOperation.LoadScene || operation == SceneOperation.LoadSceneGroup)
                HandleLoadStarted();
        }

        private void HandleSceneOperationCompleted(SceneOperation operation, System.Exception _)
        {
            if (operation == SceneOperation.LoadScene || operation == SceneOperation.LoadSceneGroup)
                HandleLoadCompleted();
        }

        private void HandleSaveOperationCompleted(SaveOperation operation, System.Exception _)
        {
            if (operation == SaveOperation.Load)
                HandleLoadCompleted();
        }

        private void BuildOverlay()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            m_canvasGroup = gameObject.AddComponent<CanvasGroup>();
            m_canvasGroup.alpha = 0f;
            m_canvasGroup.blocksRaycasts = false;
            m_canvasGroup.interactable = false;

            var panel = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(transform, false);

            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            m_overlayImage = panel.GetComponent<Image>();
            m_overlayImage.color = Color.black;
            m_overlayImage.raycastTarget = false;
        }
    }
}
