namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    /// <summary>
    /// Minimalist corner HUD + toggleable Save/Load menu (Tab / Esc, F5 Quick Save, F9 Quick Load).
    /// Scales crisply across resolutions via CanvasScaler (Scale With Screen Size, 1920x1080).
    /// </summary>
    [AddComponentMenu("")]
    public class LabHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private LabPlayerController m_player;
        [SerializeField] private LabEventLogger m_logger;
        [SerializeField] private LabKeycardData m_blueKeycard;
        [SerializeField] private LabKeycardData m_amberKeycard;

        [Header("Scenes")]
        [SerializeField] private string m_mainSceneName = "Lab_Main_BuiltIn";
        [SerializeField] private string m_sectorBSceneName = "Lab_SectorB_BuiltIn";
        [SerializeField] private string m_vaultSceneName = "Lab_Vault_BuiltIn";

        private string m_slotName = "slot1";
        private bool m_compress;
        private bool m_menuOpen;
        private float m_progress;
        private float m_playtime;
        private string m_status = "Ready";
        private SaveInfo[] m_saves = Array.Empty<SaveInfo>();
        private int m_lastLogCount = -1;

        private Font m_font;
        private GameObject m_menuRoot;
        private GameObject m_promptPill;
        private Text m_hudText;
        private Text m_promptText;
        private Text m_statusText;
        private Text m_slotsHeaderText;
        private Text m_logText;
        private Image m_progressFill;
        private InputField m_slotInput;
        private RectTransform m_slotsContent;
        private Button[] m_opButtons = Array.Empty<Button>();
        private bool m_operationInFlight;

        private bool IsBusy => m_operationInFlight || SaveManager.IsBusy || SceneLoader.IsBusy;

        private static readonly Color BgDark = new Color(0.08f, 0.10f, 0.14f, 0.88f);
        private static readonly Color BgCard = new Color(0.13f, 0.16f, 0.22f, 0.94f);
        private static readonly Color BgInput = new Color(0.06f, 0.08f, 0.11f, 1f);
        private static readonly Color BtnDefault = new Color(0.22f, 0.28f, 0.38f, 1f);
        private static readonly Color BtnAccent = new Color(0.14f, 0.56f, 0.82f, 1f);
        private static readonly Color BtnDanger = new Color(0.72f, 0.24f, 0.26f, 1f);
        private static readonly Color TxtMain = new Color(0.95f, 0.97f, 0.99f, 1f);
        private static readonly Color TxtMuted = new Color(0.74f, 0.80f, 0.88f, 1f);

        private string SaveDir => Path.Combine(Application.persistentDataPath, "SaveKitMiniLab");
        private string SlotPath(string name) => Path.Combine(SaveDir, Sanitize(name) + ".json");

        private void Awake()
        {
            LabSceneFader.EnsureInstance();
            m_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            BuildCanvas();
        }

        private void Start()
        {
            ResolveRefs();
            SetMenuOpen(false);
            _ = RefreshSavesAsync();
        }

        private void Update()
        {
            m_playtime += Time.deltaTime;

            if (m_player == null || m_logger == null)
                ResolveRefs();

            if (LabInput.MenuTogglePressed())
                SetMenuOpen(!m_menuOpen);

            if (LabInput.QuickSavePressed() && !IsBusy)
                _ = SaveAsync(m_slotName);

            if (LabInput.QuickLoadPressed() && !IsBusy)
                _ = LoadPathAsync(SlotPath(m_slotName));

            UpdateUI();
        }

        private void ResolveRefs()
        {
            if (m_player == null)
                m_player = FindAnyObjectByType<LabPlayerController>();

            if (m_logger == null)
                m_logger = FindAnyObjectByType<LabEventLogger>();
        }

        private void SetMenuOpen(bool open)
        {
            m_menuOpen = open;
            if (m_menuRoot != null)
                m_menuRoot.SetActive(open);

            if (m_player == null)
                ResolveRefs();

            if (m_player != null)
                m_player.InputBlocked = open;

            if (open)
                _ = RefreshSavesAsync();
        }

        private void UpdateUI()
        {
            if (m_hudText != null)
            {
                string keyName = m_player != null && m_player.EquippedKeycard != null
                    ? m_player.EquippedKeycard.KeycardName
                    : "None";
                int cores = m_player != null ? m_player.CoresCollected : 0;
                int credits = m_player != null ? m_player.Credits : 0;

                m_hudText.text =
                    $"<b>{SceneManager.GetActiveScene().name}</b>\n" +
                    $"<color=#C4D0E0>Cores: {cores}   |   Credits: {credits}   |   Keycard: {keyName}</color>";
            }

            if (m_promptPill != null && m_promptText != null)
            {
                string prompt = (!m_menuOpen && m_player != null) ? m_player.CurrentPrompt : string.Empty;
                bool show = !string.IsNullOrEmpty(prompt);
                m_promptPill.SetActive(show);
                if (show)
                    m_promptText.text = prompt;
            }

            if (m_progressFill != null)
                m_progressFill.fillAmount = Mathf.Clamp01(m_progress);

            if (m_statusText != null)
                m_statusText.text = $"{m_status}  ({m_progress * 100f:F0}%)";

            bool busy = IsBusy;
            for (int i = 0; i < m_opButtons.Length; i++)
            {
                if (m_opButtons[i] != null)
                    m_opButtons[i].interactable = !busy;
            }

            if (m_logger != null && m_logText != null && m_logger.Entries.Count != m_lastLogCount)
            {
                m_lastLogCount = m_logger.Entries.Count;
                m_logText.text = m_lastLogCount == 0
                    ? "<color=#8492A6>No events yet.</color>"
                    : string.Join("\n", m_logger.Entries);
            }
        }

        private async Task SaveAsync(string slot)
        {
            if (IsBusy)
                return;

            m_operationInFlight = true;
            try
            {
                Directory.CreateDirectory(SaveDir);
                m_slotName = Sanitize(slot);
                m_status = "Saving...";
                m_progress = 0f;

                var meta = new LabSaveMetadata
                {
                    SectorName = SceneManager.GetActiveScene().name,
                    SavedAtUtc = DateTime.UtcNow.ToString("u"),
                    PlaytimeSeconds = m_playtime,
                    CoresCollected = m_player != null ? m_player.CoresCollected : 0,
                    Credits = m_player != null ? m_player.Credits : 0,
                    KeycardName = m_player != null && m_player.EquippedKeycard != null ? m_player.EquippedKeycard.KeycardName : "None",
                    IsCompressed = m_compress
                };

                await SaveManager.SaveGameToFileAsync(
                    SlotPath(m_slotName),
                    p => m_progress = p,
                    compress: m_compress,
                    metadata: meta);

                m_status = $"Saved '{m_slotName}'";
                await RefreshSavesAsync();
            }
            catch (Exception ex)
            {
                m_status = $"Save failed: {ex.Message}";
                Debug.LogException(ex);
            }
            finally
            {
                m_operationInFlight = false;
            }
        }

        private async Task LoadPathAsync(string path)
        {
            if (IsBusy)
                return;

            m_operationInFlight = true;
            try
            {
                m_status = "Loading...";
                m_progress = 0f;
                await LabSceneFader.EnsureInstance().FadeToBlackAsync();
                await SaveManager.LoadGameFromFileAsync(path, p => m_progress = p);
                ResolveRefs();
                m_status = "Loaded successfully";
            }
            catch (Exception ex)
            {
                LabSceneFader.EnsureInstance().ReleaseHold();
                m_status = $"Load failed: {ex.Message}";
                Debug.LogException(ex);
            }
            finally
            {
                m_operationInFlight = false;
            }
        }

        private async Task LoadInfoAsync(SaveInfo info)
        {
            if (IsBusy)
                return;

            m_operationInFlight = true;
            try
            {
                m_status = $"Loading '{info.SaveTitle}'...";
                m_progress = 0f;
                await LabSceneFader.EnsureInstance().FadeToBlackAsync();
                await SaveManager.LoadGameAsync(info, p => m_progress = p);
                ResolveRefs();
                m_status = $"Loaded '{info.SaveTitle}'";
            }
            catch (Exception ex)
            {
                LabSceneFader.EnsureInstance().ReleaseHold();
                m_status = $"Load failed: {ex.Message}";
                Debug.LogException(ex);
            }
            finally
            {
                m_operationInFlight = false;
            }
        }

        private async Task DeleteInfoAsync(SaveInfo info)
        {
            try
            {
                await SaveManager.DeleteSaveAsync(info);
                m_status = $"Deleted '{info.SaveTitle}'";
                await RefreshSavesAsync();
            }
            catch (Exception ex)
            {
                m_status = $"Delete failed: {ex.Message}";
                Debug.LogException(ex);
            }
        }

        private async Task RefreshSavesAsync()
        {
            try
            {
                while (SaveManager.IsBusy || SceneLoader.IsBusy)
                {
                    await Task.Yield();
                    if (this == null)
                        return;
                }

                if (!Directory.Exists(SaveDir))
                {
                    m_saves = Array.Empty<SaveInfo>();
                    RebuildSlots();
                    return;
                }

                m_saves = await SaveManager.GetAllSavesFromDirectoryAsync(SaveDir);
                RebuildSlots();
            }
            catch (Exception ex)
            {
                m_status = $"List failed: {ex.Message}";
                Debug.LogException(ex);
            }
        }

        private void RebuildSlots()
        {
            if (m_slotsContent == null)
                return;

            for (int i = m_slotsContent.childCount - 1; i >= 0; i--)
                Destroy(m_slotsContent.GetChild(i).gameObject);

            if (m_slotsHeaderText != null)
                m_slotsHeaderText.text = $"<b>Saved Slots ({m_saves.Length})</b>";

            if (m_saves.Length == 0)
            {
                MakeText(m_slotsContent, "No saves yet. Press F5 or click Save.", 19, TxtMuted, TextAnchor.MiddleCenter, true);
                return;
            }

            for (int i = 0; i < m_saves.Length; i++)
            {
                SaveInfo info = m_saves[i];
                GameObject card = MakeCard(m_slotsContent, 8f);
                string label = $"<b>{info.SaveTitle}</b>";
                if (info.TryGetMetadata(out LabSaveMetadata meta))
                {
                    label += $"\n<size=17><color=#B8C6D8>{meta.SectorName}  |  Cores: {meta.CoresCollected}  |  Credits: {meta.Credits}{(meta.IsCompressed ? "  |  GZip" : "")}</color></size>";
                }

                MakeText(card.transform, label, 20, TxtMain, TextAnchor.MiddleLeft, true);
                GameObject row = MakeRow(card.transform, 10f, 44f, true);
                MakeBtn(row.transform, "Load", BtnAccent, () => _ = LoadInfoAsync(info), 19);
                MakeBtn(row.transform, "Delete", BtnDanger, () => _ = DeleteInfoAsync(info), 19);
            }
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;

            GameObject go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            Type t = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (t != null)
            {
                go.AddComponent(t);
                return;
            }
#endif
            go.AddComponent<StandaloneInputModule>();
        }

        private void BuildCanvas()
        {
            GameObject canvasGo = new GameObject("LabHUDCanvas");
            canvasGo.transform.SetParent(transform, false);

            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.dynamicPixelsPerUnit = 2f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildCornerHUD(canvasGo.transform);
            BuildPromptPill(canvasGo.transform);
            BuildModalMenu(canvasGo.transform);
        }

        private void BuildCornerHUD(Transform root)
        {
            // Top-left status pill
            GameObject tl = MakePanel(root, "StatusPill", BgDark);
            RectTransform rt = tl.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(28f, -24f);
            rt.sizeDelta = new Vector2(620f, 88f);

            VerticalLayoutGroup vlg = tl.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(20, 20, 12, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            m_hudText = MakeText(tl.transform, "", 22, TxtMain, TextAnchor.MiddleLeft, true);

            // Top-right compact controls pill
            GameObject tr = MakePanel(root, "ControlsPill", BgDark);
            RectTransform trRt = tr.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-28f, -24f);
            trRt.sizeDelta = new Vector2(460f, 58f);

            HorizontalLayoutGroup hlg = tr.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(18, 12, 8, 8);
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            Text hint = MakeText(tr.transform, "<b>WASD</b> Move  |  <b>E</b> Interact  |  <b>F5/F9</b>", 19, TxtMuted, TextAnchor.MiddleLeft, true);
            hint.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Button menuBtn = MakeBtn(tr.transform, "Menu [Tab]", BtnAccent, () => SetMenuOpen(!m_menuOpen), 18);
            LayoutElement mbLe = menuBtn.gameObject.AddComponent<LayoutElement>();
            mbLe.preferredWidth = 132f;
            mbLe.minWidth = 132f;
            mbLe.flexibleWidth = 0f;
        }

        private void BuildPromptPill(Transform root)
        {
            m_promptPill = MakePanel(root, "InteractPrompt", BgCard);
            RectTransform rt = m_promptPill.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 44f);
            rt.sizeDelta = new Vector2(540f, 64f);

            m_promptText = MakeText(m_promptPill.transform, "", 24, TxtMain, TextAnchor.MiddleCenter, true);
            Stretch(m_promptText.rectTransform, 16f, 0f);
            m_promptPill.SetActive(false);
        }

        private void BuildModalMenu(Transform root)
        {
            m_menuRoot = MakePanel(root, "SaveMenuOverlay", new Color(0f, 0f, 0f, 0.58f));
            Stretch(m_menuRoot.GetComponent<RectTransform>(), 0f, 0f);

            GameObject modal = MakePanel(m_menuRoot.transform, "ModalWindow", BgDark);
            RectTransform mrt = modal.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f);
            mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.sizeDelta = new Vector2(1240f, 760f);

            VerticalLayoutGroup outer = modal.AddComponent<VerticalLayoutGroup>();
            outer.padding = new RectOffset(28, 28, 22, 22);
            outer.spacing = 16f;
            outer.childControlWidth = true;
            outer.childControlHeight = true;
            outer.childForceExpandWidth = true;
            outer.childForceExpandHeight = false;

            // Header bar
            GameObject header = MakeRow(modal.transform, 12f, 52f, false);
            Text title = MakeText(header.transform, "<b>QuietNoize's SaveKit — Mini-Lab Menu</b>", 28, TxtMain, TextAnchor.MiddleLeft, true);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button closeBtn = MakeBtn(header.transform, "Close [Tab]", BtnDefault, () => SetMenuOpen(false), 20);
            LayoutElement closeLe = closeBtn.gameObject.AddComponent<LayoutElement>();
            closeLe.preferredWidth = 156f;
            closeLe.flexibleWidth = 0f;

            // 2-column body
            GameObject cols = new GameObject("Columns");
            cols.transform.SetParent(modal.transform, false);
            HorizontalLayoutGroup colsHlg = cols.AddComponent<HorizontalLayoutGroup>();
            colsHlg.spacing = 20f;
            colsHlg.childControlWidth = true;
            colsHlg.childControlHeight = true;
            colsHlg.childForceExpandWidth = false;
            colsHlg.childForceExpandHeight = true;
            cols.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // LEFT COLUMN
            GameObject leftCol = new GameObject("LeftColumn");
            leftCol.transform.SetParent(cols.transform, false);
            VerticalLayoutGroup lVlg = leftCol.AddComponent<VerticalLayoutGroup>();
            lVlg.spacing = 14f;
            lVlg.childControlWidth = true;
            lVlg.childControlHeight = true;
            lVlg.childForceExpandWidth = true;
            lVlg.childForceExpandHeight = false;
            LayoutElement leftLe = leftCol.AddComponent<LayoutElement>();
            leftLe.preferredWidth = 540f;
            leftLe.minWidth = 540f;

            // Save card
            GameObject saveCard = MakeCard(leftCol.transform, 10f);
            MakeText(saveCard.transform, "<b>Save / Load Slot</b>", 22, TxtMain, TextAnchor.MiddleLeft, true);

            GameObject slotRow = MakeRow(saveCard.transform, 10f, 48f, false);
            Text slotLbl = MakeText(slotRow.transform, "Slot:", 20, TxtMuted, TextAnchor.MiddleLeft, false);
            LayoutElement slLe = slotLbl.gameObject.AddComponent<LayoutElement>();
            slLe.preferredWidth = 68f;
            slLe.flexibleWidth = 0f;
            m_slotInput = MakeInput(slotRow.transform, m_slotName, v => m_slotName = v);

            GameObject gzRow = MakeRow(saveCard.transform, 10f, 36f, false);
            MakeToggle(gzRow.transform, "GZip Compression", m_compress, v => m_compress = v);

            GameObject btnRow = MakeRow(saveCard.transform, 10f, 50f, true);
            Button btnSave = MakeBtn(btnRow.transform, "Save", BtnAccent, () => _ = SaveAsync(m_slotInput != null ? m_slotInput.text : m_slotName), 20);
            Button btnLoad = MakeBtn(btnRow.transform, "Load", BtnDefault, () => _ = LoadPathAsync(SlotPath(m_slotInput != null ? m_slotInput.text : m_slotName)), 20);

            GameObject barBg = MakePanel(saveCard.transform, "ProgressBar", BgInput);
            barBg.AddComponent<LayoutElement>().preferredHeight = 16f;
            GameObject fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barBg.transform, false);
            m_progressFill = fillGo.AddComponent<Image>();
            m_progressFill.color = BtnAccent;
            m_progressFill.type = Image.Type.Filled;
            m_progressFill.fillMethod = Image.FillMethod.Horizontal;
            m_progressFill.fillOrigin = 0;
            m_progressFill.fillAmount = 0f;
            Stretch(fillGo.GetComponent<RectTransform>(), 0f, 0f);

            m_statusText = MakeText(saveCard.transform, "Ready (0%)", 18, TxtMuted, TextAnchor.MiddleLeft, false);

            // Keycard equipment card
            GameObject gearCard = MakeCard(leftCol.transform, 10f);
            MakeText(gearCard.transform, "<b>Asset Reference (Keycard)</b>", 22, TxtMain, TextAnchor.MiddleLeft, true);
            GameObject gearRow = MakeRow(gearCard.transform, 10f, 46f, true);
            MakeBtn(gearRow.transform, "None", BtnDefault, () => m_player?.EquipKeycard(null), 19);
            MakeBtn(gearRow.transform, "Blue", BtnAccent, () => { if (m_blueKeycard != null) m_player?.EquipKeycard(m_blueKeycard); }, 19);
            MakeBtn(gearRow.transform, "Amber", new Color(0.84f, 0.52f, 0.16f, 1f), () => { if (m_amberKeycard != null) m_player?.EquipKeycard(m_amberKeycard); }, 19);

            // Scene transitions card
            GameObject sceneCard = MakeCard(leftCol.transform, 10f);
            MakeText(sceneCard.transform, "<b>SceneLoader Transitions</b>", 22, TxtMain, TextAnchor.MiddleLeft, true);
            Button bMain = MakeBtn(sceneCard.transform, $"Load {m_mainSceneName}", BtnDefault, () => { if (!IsBusy) _ = SceneLoader.LoadSceneAsync(m_mainSceneName); }, 19, 46f);
            Button bSec = MakeBtn(sceneCard.transform, $"Load {m_sectorBSceneName}", BtnDefault, () => { if (!IsBusy) _ = SceneLoader.LoadSceneAsync(m_sectorBSceneName); }, 19, 46f);
            GameObject addRow = MakeRow(sceneCard.transform, 10f, 46f, true);
            Button bAdd = MakeBtn(addRow.transform, "+ Additive Vault", BtnDefault, () => { if (!IsBusy) _ = SceneLoader.LoadSceneAdditiveAsync(m_vaultSceneName, false); }, 18);
            Button bUnl = MakeBtn(addRow.transform, "- Unload Vault", BtnDefault, () => { if (!IsBusy) _ = SceneLoader.UnloadSceneAdditiveAsync(m_vaultSceneName); }, 18);

            m_opButtons = new[] { btnSave, btnLoad, bMain, bSec, bAdd, bUnl };

            // RIGHT COLUMN
            GameObject rightCol = new GameObject("RightColumn");
            rightCol.transform.SetParent(cols.transform, false);
            VerticalLayoutGroup rVlg = rightCol.AddComponent<VerticalLayoutGroup>();
            rVlg.spacing = 14f;
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = true;
            rVlg.childForceExpandWidth = true;
            rVlg.childForceExpandHeight = false;
            rightCol.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // Slots card
            GameObject slotsCard = MakeCard(rightCol.transform, 10f);
            LayoutElement scLe = slotsCard.AddComponent<LayoutElement>();
            scLe.minHeight = 260f;
            scLe.flexibleHeight = 1f;
            m_slotsHeaderText = MakeText(slotsCard.transform, "<b>Saved Slots (0)</b>", 22, TxtMain, TextAnchor.MiddleLeft, true);
            LayoutElement shLe = m_slotsHeaderText.gameObject.AddComponent<LayoutElement>();
            shLe.preferredHeight = 28f;
            shLe.minHeight = 28f;
            shLe.flexibleHeight = 0f;
            m_slotsContent = MakeScroll(slotsCard.transform, "SlotsScroll");

            // Event log card
            GameObject logCard = MakeCard(rightCol.transform, 8f);
            LayoutElement lcLe = logCard.AddComponent<LayoutElement>();
            lcLe.preferredHeight = 176f;
            lcLe.minHeight = 150f;
            lcLe.flexibleHeight = 0f;

            GameObject lh = MakeRow(logCard.transform, 10f, 34f, false);
            HorizontalLayoutGroup lhHlg = lh.GetComponent<HorizontalLayoutGroup>();
            lhHlg.childForceExpandHeight = false;
            lhHlg.childAlignment = TextAnchor.MiddleLeft;
            LayoutElement lhLe = lh.GetComponent<LayoutElement>();
            lhLe.preferredHeight = 34f;
            lhLe.minHeight = 34f;
            lhLe.flexibleHeight = 0f;

            Text lTitle = MakeText(lh.transform, "<b>Events Log</b>", 19, TxtMain, TextAnchor.MiddleLeft, true);
            LayoutElement ltLe = lTitle.gameObject.AddComponent<LayoutElement>();
            ltLe.flexibleWidth = 1f;
            ltLe.preferredHeight = 34f;
            ltLe.minHeight = 34f;
            ltLe.flexibleHeight = 0f;

            Button clearBtn = MakeBtn(lh.transform, "Clear", BtnDefault, () => { m_logger?.Clear(); m_lastLogCount = -1; }, 16, 30f);
            LayoutElement cLe = clearBtn.gameObject.GetComponent<LayoutElement>();
            cLe.preferredWidth = 84f;
            cLe.minWidth = 84f;
            cLe.flexibleWidth = 0f;
            cLe.preferredHeight = 30f;
            cLe.minHeight = 30f;
            cLe.flexibleHeight = 0f;

            RectTransform logContent = MakeScroll(logCard.transform, "LogScroll");
            m_logText = MakeText(logContent, "<color=#8492A6>No events yet.</color>", 16, TxtMuted, TextAnchor.UpperLeft, true);
        }

        private GameObject MakePanel(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<Image>().color = color;
            return go;
        }

        private GameObject MakeCard(Transform parent, float spacing)
        {
            GameObject card = MakePanel(parent, "Card", BgCard);
            VerticalLayoutGroup v = card.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(16, 16, 14, 14);
            v.spacing = spacing;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return card;
        }

        private GameObject MakeRow(Transform parent, float spacing, float height, bool expandWidth)
        {
            GameObject row = new GameObject("Row");
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = expandWidth;
            h.childForceExpandHeight = true;
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleHeight = 0f;
            return row;
        }

        private Text MakeText(Transform parent, string content, int size, Color color, TextAnchor align, bool rich)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.font = m_font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.supportRichText = rich;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Button MakeBtn(Transform parent, string label, Color bg, Action onClick, int fontSize, float height = 0f)
        {
            GameObject go = MakePanel(parent, $"Btn_{label}", bg);
            Button btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            if (height > 0f)
            {
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.preferredHeight = height;
                le.minHeight = height;
            }
            Text t = MakeText(go.transform, label, fontSize, TxtMain, TextAnchor.MiddleCenter, false);
            Stretch(t.rectTransform, 8f, 0f);
            return btn;
        }

        private InputField MakeInput(Transform parent, string initial, Action<string> onChanged)
        {
            GameObject go = MakePanel(parent, "SlotInput", BgInput);
            go.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Text t = MakeText(go.transform, "", 20, TxtMain, TextAnchor.MiddleLeft, false);
            Stretch(t.rectTransform, 14f, 4f);
            InputField input = go.AddComponent<InputField>();
            input.textComponent = t;
            input.text = initial;
            input.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return input;
        }

        private void MakeToggle(Transform parent, string label, bool initial, Action<bool> onChanged)
        {
            GameObject go = new GameObject("Toggle");
            go.transform.SetParent(parent, false);
            HorizontalLayoutGroup h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childAlignment = TextAnchor.MiddleLeft;

            GameObject box = MakePanel(go.transform, "Box", BgInput);
            box.GetComponent<RectTransform>().sizeDelta = new Vector2(28f, 28f);

            GameObject check = MakePanel(box.transform, "Check", BtnAccent);
            RectTransform cr = check.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.18f, 0.18f);
            cr.anchorMax = new Vector2(0.82f, 0.82f);
            cr.offsetMin = Vector2.zero;
            cr.offsetMax = Vector2.zero;

            Text t = MakeText(go.transform, label, 19, TxtMain, TextAnchor.MiddleLeft, false);
            t.rectTransform.sizeDelta = new Vector2(240f, 30f);

            Toggle tg = go.AddComponent<Toggle>();
            tg.targetGraphic = box.GetComponent<Image>();
            tg.graphic = check.GetComponent<Image>();
            tg.isOn = initial;
            tg.onValueChanged.AddListener(v => onChanged?.Invoke(v));
        }

        private RectTransform MakeScroll(Transform parent, string name)
        {
            GameObject scrollGo = MakePanel(parent, name, BgInput);
            LayoutElement srLe = scrollGo.AddComponent<LayoutElement>();
            srLe.minHeight = 60f;
            srLe.flexibleHeight = 1f;
            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;

            GameObject vp = new GameObject("Viewport");
            vp.transform.SetParent(scrollGo.transform, false);
            Stretch(vp.AddComponent<RectTransform>(), 0f, 0f);
            vp.AddComponent<RectMask2D>();

            GameObject content = new GameObject("Content");
            content.transform.SetParent(vp.transform, false);
            RectTransform crt = content.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            VerticalLayoutGroup v = content.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(10, 10, 10, 10);
            v.spacing = 10f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = vp.GetComponent<RectTransform>();
            sr.content = crt;
            return crt;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static string Sanitize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "slot1";

            foreach (char c in Path.GetInvalidFileNameChars())
                raw = raw.Replace(c, '_');

            return raw.Trim();
        }
    }
}
