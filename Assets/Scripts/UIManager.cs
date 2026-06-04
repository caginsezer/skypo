using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    private Canvas mainCanvas;
    private GameObject canvasObj;

    private Text[] playerMagnetsText = new Text[4];
    private Text[] playerScoreText = new Text[4];
    private GameObject[] playerPanelObjs = new GameObject[4];

    private Text turnText;
    private Image timerBarFill;
    private GameObject winPanel;
    private Text winText;

    private float pulseTime = 0f;
    private int activePlayer = 1;
    private bool _isSubscribed = false; // Event abonelik takibi

    // Yetenek Butonlari
    private GameObject abilitiesPanel;
    private Button btnPass, btnTime, btnSabotage;
    private Text txtPass, txtTime, txtSabotage;

    // Oyuncu renkleri (GameManager ile aynı sıra)
    private readonly Color[] playerColors = new Color[] {
        new Color(0.1f, 0.85f, 1f),   // P1 Mavi (Alt)
        new Color(0.2f, 1f, 0.2f),     // P2 Yeşil (Sol)
        new Color(1f, 0.1f, 0.1f),     // P3 Kırmızı (Üst)
        new Color(1f, 0.8f, 0.1f)       // P4 Sarı (Sağ)
    };

    public void Initialize()
    {
        CreateUI();
        SubscribeToEvents();
    }

    private void SubscribeToEvents()
    {
        if (_isSubscribed) return; // Çift abonelik koruması
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnTurnChanged += OnTurnChanged;
            GameManager.Instance.OnMagnetsUpdated += OnMagnetsUpdated;
            GameManager.Instance.OnScoresUpdated += OnScoresUpdated;
            GameManager.Instance.OnStatusMessage += OnStatusMessage;
            GameManager.Instance.OnGameOver += OnGameOver;
            GameManager.Instance.OnTimerUpdated += OnTimerUpdated;
            _isSubscribed = true;
            
            // Abonelik yapıldığında mevcut durumu hemen uygula
            if (GameManager.Instance.currentPlayer.Value > 0)
                OnTurnChanged(GameManager.Instance.currentPlayer.Value);
        }
    }

    private Font GetDefaultFont()
    {
        Font font = Resources.Load<Font>("Fonts/Arial");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return font;
    }

    private void CreateUI()
    {
        canvasObj = new GameObject("UICanvas");
        mainCanvas = canvasObj.AddComponent<Canvas>();
        mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        mainCanvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 1.0f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // LAYOUT HESABI (referans 1080x1920, ortografik kamera size=9):
        // P1 taş rezervi ekranda y=267-544 (alttan) aralığında görünür.
        // Tüm alt HUD y=0-265 arasında olmalı → taş rezerviyle hiç çakışmaz.
        float safeBottom = 50f;  // Android navigasyon barı için minimum güvenli boşluk
        float safeTop    = -50f; // Üst notch/status bar için

        // ========== ALT PANEL (Player 1 - Mavi) - y=50-120 ==========
        CreateCompactPanel(0,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0, safeBottom), new Vector2(0, safeBottom + 70));

        // ========== SOL PANEL (Player 2 - Yeşil) ==========
        CreateCompactSidePanel(1,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0, -60), new Vector2(75, 60));

        // ========== ÜST PANEL (Player 3 - Kırmızı) - y=1800-1870 ==========
        CreateCompactPanel(2,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, safeTop - 70), new Vector2(0, safeTop));

        // ========== SAĞ PANEL (Player 4 - Sarı) ==========
        CreateCompactSidePanel(3,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-75, -60), new Vector2(0, 60));

        // ========== ZAMANLAYICI (Timer Bar) - y=238-268 ==========
        CreateTimerBar();

        // ========== YETENEK PANELİ - y=125-237 ==========
        CreateAbilitiesPanel();

        // ========== KAZANMA EKRANI ==========
        CreateWinScreen();

        // Canvas oyun başlamadan önce gizli kalmalı — menüde görünmesin!
        canvasObj.SetActive(false);
    }

    private void CreateCompactPanel(int idx, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax)
    {
        string[] names = { "P1 ▼", "P2 ►", "P3 ▲", "P4 ◄" };
        Color c = playerColors[idx];

        GameObject panel = new GameObject($"Player{idx+1}Panel");
        panel.transform.SetParent(canvasObj.transform, false);

        // Yarı saydam koyu arka plan
        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0.02f, 0.02f, 0.04f, 0.80f);

        // Raycasting kapalı - taşlara tıklamayı engellemesin!
        CanvasGroup cg = panel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        playerPanelObjs[idx] = panel;

        // Renkli üst/alt şerit (accent line)
        GameObject accent = new GameObject("Accent");
        accent.transform.SetParent(panel.transform, false);
        Image accentImg = accent.AddComponent<Image>();
        accentImg.color = c;
        RectTransform acRt = accent.GetComponent<RectTransform>();
        if (idx == 0) { // Alt panel -> accent çizgisi üstte
            acRt.anchorMin = new Vector2(0, 1); acRt.anchorMax = Vector2.one;
            acRt.offsetMin = new Vector2(0, -3); acRt.offsetMax = Vector2.zero;
        } else { // Üst panel -> accent çizgisi altta
            acRt.anchorMin = Vector2.zero; acRt.anchorMax = new Vector2(1, 0);
            acRt.offsetMin = Vector2.zero; acRt.offsetMax = Vector2.zero;
            acRt.offsetMax = new Vector2(0, 3);
        }

        // İsim
        GameObject nameTxt = CreateSimpleText(panel.transform, names[idx], 24, FontStyle.Bold, c);
        RectTransform nRt = nameTxt.GetComponent<RectTransform>();
        nRt.anchorMin = new Vector2(0, 0); nRt.anchorMax = new Vector2(0.3f, 1);
        nRt.offsetMin = new Vector2(15, 0); nRt.offsetMax = Vector2.zero;
        nameTxt.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;

        // Taş Sayısı Yerine Timer
        GameObject magTxt = CreateSimpleText(panel.transform, "⏱ 10.0s", 26, FontStyle.Bold, Color.white);
        RectTransform mRt = magTxt.GetComponent<RectTransform>();
        mRt.anchorMin = new Vector2(0.3f, 0); mRt.anchorMax = new Vector2(0.6f, 1);
        mRt.offsetMin = Vector2.zero; mRt.offsetMax = Vector2.zero;
        playerMagnetsText[idx] = magTxt.GetComponent<Text>();

        // Skor
        GameObject scoreTxt = CreateSimpleText(panel.transform, "★ 0", 26, FontStyle.Bold, new Color(1f, 0.85f, 0.3f));
        RectTransform sRt = scoreTxt.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0.6f, 0); sRt.anchorMax = new Vector2(1f, 1);
        sRt.offsetMin = Vector2.zero; sRt.offsetMax = new Vector2(-15, 0);
        scoreTxt.GetComponent<Text>().alignment = TextAnchor.MiddleRight;
        playerScoreText[idx] = scoreTxt.GetComponent<Text>();
    }

    private void CreateCompactSidePanel(int idx, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax)
    {
        string[] names = { "P1", "P2", "P3", "P4" };
        Color c = playerColors[idx];

        GameObject panel = new GameObject($"Player{idx+1}Panel");
        panel.transform.SetParent(canvasObj.transform, false);

        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0.02f, 0.02f, 0.04f, 0.80f);

        CanvasGroup cg = panel.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        playerPanelObjs[idx] = panel;

        // Renkli yan şerit
        GameObject accent = new GameObject("Accent");
        accent.transform.SetParent(panel.transform, false);
        Image accentImg = accent.AddComponent<Image>();
        accentImg.color = c;
        RectTransform acRt = accent.GetComponent<RectTransform>();
        if (idx == 1) { // Sol panel (Yeşil) -> accent sağda
            acRt.anchorMin = new Vector2(1, 0); acRt.anchorMax = Vector2.one;
            acRt.offsetMin = new Vector2(-3, 0); acRt.offsetMax = Vector2.zero;
        } else { // Sağ panel (Sarı idx==3) -> accent solda
            acRt.anchorMin = Vector2.zero; acRt.anchorMax = new Vector2(0, 1);
            acRt.offsetMin = Vector2.zero; acRt.offsetMax = new Vector2(3, 0);
        }

        // İsim (üst kısım)
        GameObject nameTxt = CreateSimpleText(panel.transform, names[idx], 20, FontStyle.Bold, c);
        RectTransform nRt = nameTxt.GetComponent<RectTransform>();
        nRt.anchorMin = new Vector2(0, 0.7f); nRt.anchorMax = Vector2.one;
        nRt.offsetMin = Vector2.zero; nRt.offsetMax = Vector2.zero;

        // Taş Yerine Timer (orta)
        GameObject magTxt = CreateSimpleText(panel.transform, "⏱10.0s", 18, FontStyle.Bold, Color.white);
        RectTransform mRt = magTxt.GetComponent<RectTransform>();
        mRt.anchorMin = new Vector2(0, 0.35f); mRt.anchorMax = new Vector2(1, 0.7f);
        mRt.offsetMin = Vector2.zero; mRt.offsetMax = Vector2.zero;
        playerMagnetsText[idx] = magTxt.GetComponent<Text>();

        // Skor (alt)
        GameObject scoreTxt = CreateSimpleText(panel.transform, "★0", 18, FontStyle.Bold, new Color(1f, 0.85f, 0.3f));
        RectTransform sRt = scoreTxt.GetComponent<RectTransform>();
        sRt.anchorMin = Vector2.zero; sRt.anchorMax = new Vector2(1, 0.35f);
        sRt.offsetMin = Vector2.zero; sRt.offsetMax = Vector2.zero;
        playerScoreText[idx] = scoreTxt.GetComponent<Text>();
    }

    private void CreateTimerBar()
    {
        // Timer container — P1 info panelinin (y=50-120) ve abilities (y=125-237) üstünde.
        // y=238-268 aralığında → taş rezervinin ALTİNDA (taş rezervi y=267'den başlıyor). ✓
        GameObject timerObj = new GameObject("TimerBar");
        timerObj.transform.SetParent(canvasObj.transform, false);
        Image tbBg = timerObj.AddComponent<Image>();
        tbBg.color = new Color(0.05f, 0.05f, 0.08f, 0.90f);

        CanvasGroup cg = timerObj.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;

        RectTransform tbRt = timerObj.GetComponent<RectTransform>();
        tbRt.anchorMin = new Vector2(0.05f, 0f);
        tbRt.anchorMax = new Vector2(0.95f, 0f);
        tbRt.pivot     = new Vector2(0.5f,  0f);
        tbRt.offsetMin = new Vector2(0, 238);
        tbRt.offsetMax = new Vector2(0, 268);

        // Fill bar
        GameObject fillObj = new GameObject("TimerFill");
        fillObj.transform.SetParent(timerObj.transform, false);
        timerBarFill = fillObj.AddComponent<Image>();
        timerBarFill.color      = new Color(0.1f, 0.85f, 1f);
        timerBarFill.type       = Image.Type.Filled;
        timerBarFill.fillMethod = Image.FillMethod.Horizontal;
        RectTransform fRt = fillObj.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
        fRt.offsetMin = new Vector2(2, 2); fRt.offsetMax = new Vector2(-2, -2);

        Outline ol = timerObj.AddComponent<Outline>();
        ol.effectColor    = new Color(0.2f, 0.6f, 1f, 0.4f);
        ol.effectDistance = new Vector2(1, -1);

        GameObject turnTxtObj = CreateSimpleText(timerObj.transform, "SIRA BEKLENİYOR", 16, FontStyle.Bold, Color.white);
        RectTransform tRt = turnTxtObj.GetComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
        tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
        turnText = turnTxtObj.GetComponent<Text>();
    }

    private GameObject CreateSimpleText(Transform parent, string text, int size, FontStyle style, Color color)
    {
        GameObject obj = new GameObject("Text");
        obj.transform.SetParent(parent, false);
        Text t = obj.AddComponent<Text>();
        t.font = GetDefaultFont();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;

        Shadow sh = obj.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.7f);
        sh.effectDistance = new Vector2(1, -1);

        return obj;
    }

    private void CreateAbilitiesPanel()
    {
        abilitiesPanel = new GameObject("AbilitiesPanel");
        abilitiesPanel.transform.SetParent(canvasObj.transform, false);

        // LAYOUT: Alt-merkez çıpa, taş rezervinin tamamen altında (y=267+).
        // y=125-237 aralığında → taş rezervinin (y=267) en az 30px altında. ✓
        // P1 info paneli (y=50-120) üstünde, timer bar (y=238-268) altında.
        RectTransform apRt = abilitiesPanel.AddComponent<RectTransform>();
        apRt.anchorMin = new Vector2(0.05f, 0f);
        apRt.anchorMax = new Vector2(0.95f, 0f);
        apRt.pivot     = new Vector2(0.5f,  0f);
        apRt.offsetMin = new Vector2(0, 125);
        apRt.offsetMax = new Vector2(0, 235);

        VerticalLayoutGroup vlg = abilitiesPanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing             = 6;
        vlg.padding             = new RectOffset(4, 4, 4, 4);
        vlg.childAlignment      = TextAnchor.MiddleCenter;
        vlg.childControlWidth   = true;
        vlg.childControlHeight  = true;
        vlg.childForceExpandWidth  = true;
        vlg.childForceExpandHeight = true;

        // --- ÜST SATIR: PAS GEÇ + +15 SANİYE ---
        GameObject topRow = new GameObject("TopRow");
        topRow.transform.SetParent(abilitiesPanel.transform, false);
        HorizontalLayoutGroup hlg = topRow.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing             = 8;
        hlg.childControlWidth   = true;
        hlg.childControlHeight  = true;
        hlg.childForceExpandWidth  = true;
        hlg.childForceExpandHeight = true;

        btnPass = CreateAbilityButton(topRow.transform, "PAS GEÇ (300)", new Color(0.1f, 0.5f, 1f), out txtPass);
        btnPass.onClick.AddListener(() => GameManager.Instance.TryUseAbilityServerRpc(GetLocalPlayerID(), GameManager.AbilityType.PassTurn));

        btnTime = CreateAbilityButton(topRow.transform, "+15 SANİYE (200)", new Color(0.1f, 0.8f, 0.2f), out txtTime);
        btnTime.onClick.AddListener(() => GameManager.Instance.TryUseAbilityServerRpc(GetLocalPlayerID(), GameManager.AbilityType.ExtraTime));

        // --- ALT SATIR: SABOTAJ ---
        GameObject botRow = new GameObject("BotRow");
        botRow.transform.SetParent(abilitiesPanel.transform, false);
        HorizontalLayoutGroup hlg2 = botRow.AddComponent<HorizontalLayoutGroup>();
        hlg2.childAlignment        = TextAnchor.MiddleCenter;
        hlg2.childControlWidth     = false;
        hlg2.childControlHeight    = true;
        hlg2.childForceExpandWidth  = false;
        hlg2.childForceExpandHeight = true;

        btnSabotage = CreateAbilityButton(botRow.transform, "SABOTAJ (800)", new Color(1f, 0.2f, 0.2f), out txtSabotage);
        btnSabotage.onClick.AddListener(() => GameManager.Instance.TryUseAbilityServerRpc(GetLocalPlayerID(), GameManager.AbilityType.Sabotage));
        LayoutElement le = btnSabotage.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 400;
    }

    private Button CreateAbilityButton(Transform parent, string text, Color color, out Text txtOut)
    {
        GameObject btnObj = new GameObject("AbilityButton");
        btnObj.transform.SetParent(parent, false);

        Image img = btnObj.AddComponent<Image>();
        img.color = color;
        Outline ol = btnObj.AddComponent<Outline>();
        ol.effectColor = new Color(0, 0, 0, 0.8f); // Siyah kalın kenarlık (Çok daha belirgin)
        ol.effectDistance = new Vector2(2, -2);

        Button btn = btnObj.AddComponent<Button>();

        GameObject txtObj = CreateSimpleText(btnObj.transform, text, 18, FontStyle.Bold, Color.white);
        txtObj.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        
        // Yazıya da gölge ekleyelim ki patlasın
        Shadow sh = txtObj.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.8f);
        sh.effectDistance = new Vector2(1, -1);

        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero; txtRt.offsetMax = Vector2.zero;

        txtOut = txtObj.GetComponent<Text>();
        return btn;
    }

    private int GetLocalPlayerID()
    {
        if (GameManager.Instance == null || Unity.Netcode.NetworkManager.Singleton == null) return -1;
        
        if (Unity.Netcode.NetworkManager.Singleton.IsServer)
        {
            if (Unity.Netcode.NetworkManager.Singleton.ConnectedClientsList.Count <= 1)
                return GameManager.Instance.currentPlayer.Value;
            return 1;
        }
        else
        {
            int clientId = (int)Unity.Netcode.NetworkManager.Singleton.LocalClientId;
            if (GameManager.Instance.totalPlayers.Value == 2)
                return (clientId == 0) ? 1 : 3;
            return clientId + 1;
        }
    }

    private void CreateWinScreen()
    {
        winPanel = new GameObject("WinPanel");
        winPanel.transform.SetParent(canvasObj.transform, false);
        Image bgImg = winPanel.AddComponent<Image>();
        bgImg.color = new Color(0.02f, 0.02f, 0.05f, 0.92f);
        RectTransform rt = winPanel.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        // Kazanan yazısı
        GameObject winTxtObj = CreateSimpleText(winPanel.transform, "KAZANAN!", 65, FontStyle.Bold, new Color(1f, 0.85f, 0.2f));
        winText = winTxtObj.GetComponent<Text>();
        RectTransform wRt = winTxtObj.GetComponent<RectTransform>();
        wRt.anchorMin = new Vector2(0, 0.5f); wRt.anchorMax = new Vector2(1, 0.75f);
        wRt.offsetMin = Vector2.zero; wRt.offsetMax = Vector2.zero;
        Outline wol = winTxtObj.AddComponent<Outline>();
        wol.effectColor = new Color(1f, 0.5f, 0f, 0.6f);
        wol.effectDistance = new Vector2(3, -3);

        // Yeniden başla butonu
        GameObject rBtn = new GameObject("RestartBtn");
        rBtn.transform.SetParent(winPanel.transform, false);
        Image bImg = rBtn.AddComponent<Image>();
        bImg.color = new Color(0.15f, 0.7f, 0.3f, 0.95f);
        RectTransform bRt = rBtn.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0.25f); bRt.anchorMax = new Vector2(0.5f, 0.25f);
        bRt.pivot = new Vector2(0.5f, 0.5f);
        bRt.sizeDelta = new Vector2(450, 100);

        Button btn = rBtn.AddComponent<Button>();
        btn.onClick.AddListener(() => {
            if (Unity.Netcode.NetworkManager.Singleton != null) Unity.Netcode.NetworkManager.Singleton.Shutdown();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        });

        Outline bol = rBtn.AddComponent<Outline>();
        bol.effectColor = new Color(0.2f, 1f, 0.4f, 0.5f);
        bol.effectDistance = new Vector2(2, -2);

        CreateSimpleText(rBtn.transform, "ANA MENÜYE DÖN", 30, FontStyle.Bold, Color.white);
        RectTransform btnTxtRt = rBtn.transform.GetChild(0).GetComponent<RectTransform>();
        btnTxtRt.anchorMin = Vector2.zero; btnTxtRt.anchorMax = Vector2.one;
        btnTxtRt.offsetMin = Vector2.zero; btnTxtRt.offsetMax = Vector2.zero;

        winPanel.SetActive(false);
    }

    public void ShowGameUI()
    {
        // Canvas her zaman aktif — panel görünürlüğünü kontrol et
        if (canvasObj != null && !canvasObj.activeSelf)
            canvasObj.SetActive(true);

        // GameManager'a geç bağlan (eğer daha önce bağlanamadıysa)
        if (!_isSubscribed)
            SubscribeToEvents();

        // Oyuncu sayısına göre panelleri hemen aç
        int total = (GameManager.Instance != null) ? GameManager.Instance.totalPlayers.Value : 2;
        if (total <= 0) total = 2;
        
        for (int i = 0; i < 4; i++)
        {
            if (playerPanelObjs[i] == null) continue;
            bool show = (total == 2) ? (i == 0 || i == 2) : (i < total);
            playerPanelObjs[i].SetActive(show);
        }

        // Mevcut tura göre UI'yi hemen güncelle
        if (GameManager.Instance != null && GameManager.Instance.currentPlayer.Value > 0)
        {
            OnTurnChanged(GameManager.Instance.currentPlayer.Value);
        }
    }

    private void UpdateAbilitiesPanel()
    {
        if (abilitiesPanel == null || GameManager.Instance == null) return;

        int localPlayerID = GetLocalPlayerID();
        
        // Sadece kendi siramizdaysak panel gozuksun (veya her zaman gozukup butonlar aktiflesebilir)
        bool isMyTurn = (GameManager.Instance.currentPlayer.Value == localPlayerID) && 
                        (GameManager.Instance.currentState.Value == GameManager.GameState.WaitingForPlacement);

        if (!isMyTurn)
        {
            btnPass.interactable = false;
            btnTime.interactable = false;
            btnSabotage.interactable = false;
            return;
        }

        int score = 0;
        if (localPlayerID >= 1 && localPlayerID <= 4 && GameManager.Instance.playerScores.Count >= localPlayerID)
        {
            score = GameManager.Instance.playerScores[localPlayerID - 1];
        }

        btnPass.interactable = (score >= 300);
        btnTime.interactable = (score >= 200);
        btnSabotage.interactable = (score >= 800);
    }

    private void Update()
    {
        // ═══════════════════════════════════════════════════════════════
        // KRİTİK: Bu blok EARLY RETURN'DEN ÖNCE olmalı!
        // Canvas gizliyken (SetActive=false) aşağıdaki return satırı
        // çalışır ve auto-show mantığına asla ulaşılamaz.
        // Bu yüzden canvas APK'da sonsuza kadar gizli kalıyordu.
        // ═══════════════════════════════════════════════════════════════

        // 1) GameManager'a abone ol (geç oluşabilir)
        if (!_isSubscribed && GameManager.Instance != null)
        {
            SubscribeToEvents();
        }

        // 2) Oyun durumuna göre canvas'ı otomatik göster/gizle
        if (GameManager.Instance != null && canvasObj != null)
        {
            bool gameActive = GameManager.Instance.currentState.Value != GameManager.GameState.MainMenu;
            if (gameActive && !canvasObj.activeSelf)
            {
                ShowGameUI();
            }
            else if (!gameActive && canvasObj.activeSelf)
            {
                // GameOver ekranı açıksa gizleme
                if (winPanel == null || !winPanel.activeSelf)
                    canvasObj.SetActive(false);
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // Canvas aktif değilse görsel güncellemeleri atla
        // ═══════════════════════════════════════════════════════════════
        if (canvasObj == null || !canvasObj.activeSelf) return;

        UpdateAbilitiesPanel();

        // Aktif oyuncunun panelini nabız efektiyle vurgula
        pulseTime += Time.deltaTime * 4f;
        float pulse = (Mathf.Sin(pulseTime) + 1f) / 2f;

        for (int i = 0; i < 4; i++)
        {
            if (playerPanelObjs[i] == null) continue;
            Image bg = playerPanelObjs[i].GetComponent<Image>();
            if (bg == null) continue;

            if (i + 1 == activePlayer)
            {
                // Aktif oyuncu: parlayan arka plan
                Color ac = playerColors[i];
                bg.color = new Color(ac.r * 0.15f, ac.g * 0.15f, ac.b * 0.15f, 0.7f + pulse * 0.25f);

                if (GameManager.Instance != null && playerMagnetsText[i] != null)
                {
                    float t = GameManager.Instance.localTimer;
                    string timeStr = t.ToString("F1") + "s";
                    playerMagnetsText[i].text = (i < 2) ? $"⏱ {timeStr}" : $"⏱{timeStr}";
                    
                    // Zaman azaldıkça kırmızılaşsın
                    if (t < 3f) playerMagnetsText[i].color = new Color(1f, 0.2f, 0.2f);
                    else playerMagnetsText[i].color = new Color(1f, 0.85f, 0.3f);
                }
            }
            else
            {
                bg.color = new Color(0.02f, 0.02f, 0.04f, 0.70f);

                if (GameManager.Instance != null && playerMagnetsText[i] != null)
                {
                    float maxT = GameManager.Instance.maxTurnTime;
                    string timeStr = maxT.ToString("F1") + "s";
                    playerMagnetsText[i].text = (i < 2) ? $"⏱ {timeStr}" : $"⏱{timeStr}";
                    playerMagnetsText[i].color = Color.gray;
                }
            }
        }
    }

    private void OnTurnChanged(int player)
    {
        activePlayer = player;
        if (turnText != null)
        {
            turnText.text = $"OYUNCU {player} SIRASI";
            Color pc = playerColors[Mathf.Clamp(player - 1, 0, 3)];
            turnText.color = pc;
            if (timerBarFill != null) timerBarFill.color = pc;
        }
    }

    private void OnMagnetsUpdated(int p1, int p2, int p3, int p4)
    {
        // Zamanlayıcı Update() içinde yapılıyor, taş yazısını kaldırdık
        int total = 2; // Ağ senkronizasyonu gecikirse diye varsayılan 2
        if (GameManager.Instance != null && GameManager.Instance.totalPlayers.Value > 0) 
            total = GameManager.Instance.totalPlayers.Value;

        for (int i = 0; i < 4; i++)
        {
            if (playerPanelObjs[i] != null)
            {
                if (total == 2)
                    playerPanelObjs[i].SetActive(i == 0 || i == 2); // 2 kişilikte P1 ve P3
                else
                    playerPanelObjs[i].SetActive(i < total);
            }
        }
    }

    private void OnScoresUpdated(int p1, int p2, int p3, int p4)
    {
        int[] vals = { p1, p2, p3, p4 };
        for (int i = 0; i < 4; i++)
        {
            if (playerScoreText[i] != null)
            {
                if (i < 2)
                    playerScoreText[i].text = $"★ {vals[i]}";
                else
                    playerScoreText[i].text = $"★{vals[i]}";
            }
        }
    }

    private void OnTimerUpdated(float normalizedTime)
    {
        if (timerBarFill != null) timerBarFill.fillAmount = normalizedTime;
    }

    private Coroutine statusCoroutine;

    private void OnStatusMessage(string msg) 
    { 
        if (turnText != null)
        {
            turnText.text = msg;
            turnText.color = Color.white;
            Outline ol = turnText.GetComponent<Outline>();
            if (ol != null) ol.effectColor = new Color(1f, 0.5f, 0f, 0.8f);

            if (statusCoroutine != null) StopCoroutine(statusCoroutine);
            statusCoroutine = StartCoroutine(ResetStatusMessage());
        }
    }

    private System.Collections.IEnumerator ResetStatusMessage()
    {
        yield return new WaitForSeconds(3f);
        if (GameManager.Instance != null)
        {
            OnTurnChanged(GameManager.Instance.currentPlayer.Value);
            Outline ol = turnText.GetComponent<Outline>();
            if (ol != null) ol.effectColor = new Color(0, 0, 0, 0.5f);
        }
    }

    private void OnGameOver(int winner)
    {
        if (winPanel != null)
        {
            winPanel.SetActive(true);
            if (winText != null)
            {
                winText.text = $"OYUNCU {winner} KAZANDI!";
                winText.color = playerColors[Mathf.Clamp(winner - 1, 0, 3)];
            }
        }
    }
}
