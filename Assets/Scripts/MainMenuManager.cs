using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Networking.Transport.Relay;
using RelayServerData = Unity.Networking.Transport.Relay.RelayServerData;
using System.Net;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;

public class MainMenuManager : MonoBehaviour
{
    private GameObject menuCanvasObj;
    private Canvas menuCanvas;
    
    private List<RectTransform> animLetters = new List<RectTransform>();
    private List<Vector2> originalPositions = new List<Vector2>();
    private float timeElapsed = 0f;

    private GameObject rulesPopup;
    private GameObject lobbyPopup;
    private NetworkDiscovery discovery;

    // Animasyon Parçacıkları
    private List<RectTransform> bgParticles = new List<RectTransform>();
    private List<Vector2> bgParticleSpeeds = new List<Vector2>();
    private List<float> bgParticleRotSpeeds = new List<float>();

    // ========== LOBİ TARAYICI DEĞİŞKENLERİ ==========
    private GameObject lobbyBrowserPanel;       // Ana lobi tarayıcı paneli
    private GameObject createRoomPopup;         // Oda kurma popup'ı
    private GameObject createOfflineRoomPopup;  // Çevrimdışı oda kurma popup'ı
    private GameObject waitingRoomPanel;        // Bekleme ekranı
    private Transform roomListContent;          // ScrollView content alanı
    private Text lobbyStatusText;               // Durum mesajı
    private Text waitingStatusText;             // Bekleme ekranı durum mesajı
    private List<GameObject> roomRowObjects = new List<GameObject>(); // Oda satırları
    private Coroutine autoRefreshCoroutine;
    private Coroutine heartbeatCoroutine;
    private Lobby currentHostedLobby;           // Host'un kurduğu lobby
    private int _pendingMaxPlayers;
    private string _pendingRoomName = "";        // Kullanıcının girdiği oda adı
    private InputField roomNameInputField;       // Oda adı giriş alanı
    private bool servicesInitialized = false;
    private bool isHostingRoom = false;          // Çoklu oda kurma koruması

    public void Initialize()
    {
        discovery = gameObject.GetComponent<NetworkDiscovery>();
        if (discovery == null) discovery = gameObject.AddComponent<NetworkDiscovery>();
        discovery.OnServerFound += OnLANServerFound;

        BuildMenuCanvas();
        ShowMenu(); 
    }

    public void ShowMenu()
    {
        if (menuCanvasObj != null)
            menuCanvasObj.SetActive(true);
        else
            BuildMenuCanvas();

        AudioManager.Instance?.Play(AudioManager.SoundType.MenuAmbiance);
    }

    private void BuildMenuCanvas()
    {
        menuCanvasObj = new GameObject("MainMenuCanvas");
        menuCanvas = menuCanvasObj.AddComponent<Canvas>();
        menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        menuCanvas.sortingOrder = 50;

        CanvasScaler scaler = menuCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920); 
        scaler.matchWidthOrHeight = 0.5f;
        menuCanvasObj.AddComponent<GraphicRaycaster>();

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        // Modern Arka Plan
        GameObject bgObj = new GameObject("MenuOverlay");
        bgObj.transform.SetParent(menuCanvasObj.transform, false);
        Image bgImg = bgObj.AddComponent<Image>();
        
        // Yeni üretilen görseli arka plan olarak yükle
        try {
            Texture2D bgTex = Resources.Load<Texture2D>("Textures/MainMenuBackground");
            if (bgTex != null)
            {
                bgImg.sprite = Sprite.Create(bgTex, new Rect(0, 0, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f));
                bgImg.color = Color.white; // Tam opaklık
            }
            else
            {
                bgImg.color = new Color(0.02f, 0.02f, 0.05f, 1f); 
            }
        } catch (System.Exception e) {
            bgImg.color = new Color(0.02f, 0.02f, 0.05f, 1f); 
            Debug.LogWarning("[Menu] Background image load failed: " + e.Message);
        }
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero; bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero; bgRect.offsetMax = Vector2.zero;

        CreateFloatingParticles();

        CreateAnimatedTitle("MAGNETIC", new Vector2(0, 450));
        
        GameObject subTitleObj = CreateTextObj("MAYHEM", 55, FontStyle.Bold, new Color(1f, 0.8f, 0.1f));
        SetAnchorsAndOffset(subTitleObj, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 320));
        
        GameObject lineInfo = new GameObject("SubLine");
        lineInfo.transform.SetParent(menuCanvasObj.transform, false);
        Image lineImg = lineInfo.AddComponent<Image>();
        lineImg.color = new Color(0.2f, 0.8f, 1f, 0.8f); // Neon Mavi Çizgi
        SetAnchorsAndOffset(lineInfo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 280), new Vector2(400, 4));

        GameObject playBtnObj = CreateButton("PlayButton", "ONLINE OYNA", 40, new Color(0.1f, 0.6f, 1f, 0.8f), Color.white);
        SetAnchorsAndOffset(playBtnObj, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(500, 100));
        AddButtonHoverEffect(playBtnObj);
        playBtnObj.GetComponent<Button>().onClick.AddListener(OnPlayClicked);

        GameObject offlineBtnObj = CreateButton("OfflinePlayButton", "ÇEVRİMDIŞI OYNA", 40, new Color(0.1f, 0.8f, 0.3f, 0.8f), Color.white);
        SetAnchorsAndOffset(offlineBtnObj, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -180), new Vector2(500, 100));
        AddButtonHoverEffect(offlineBtnObj);
        offlineBtnObj.GetComponent<Button>().onClick.AddListener(OnOfflinePlayClicked);

        GameObject rulesBtnObj = CreateButton("RulesButton", "KURALLAR", 35, new Color(0.1f, 0.1f, 0.2f, 0.8f), new Color(0.8f, 0.8f, 0.8f));
        SetAnchorsAndOffset(rulesBtnObj, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -300), new Vector2(350, 80));
        AddButtonHoverEffect(rulesBtnObj);
        rulesBtnObj.GetComponent<Button>().onClick.AddListener(OnRulesClicked);

        CreateRulesPopup();
        CreateLobbyBrowserUI();
        CreateCreateRoomPopup();
        CreateOfflineRoomPopup();
        CreateWaitingRoomUI();
    }

    // ================================================================
    //  LOBİ TARAYICI UI (Server Browser)
    // ================================================================

    private void CreateLobbyBrowserUI()
    {
        lobbyBrowserPanel = new GameObject("LobbyBrowserPanel");
        lobbyBrowserPanel.transform.SetParent(menuCanvasObj.transform, false);
        ApplyGlassmorphism(lobbyBrowserPanel);
        SetAnchorsAndOffset(lobbyBrowserPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(950, 1500));

        // ─── Başlık ───
        GameObject title = CreateTextObj("LOBİ", 60, FontStyle.Bold, new Color(1f, 0.8f, 0.1f));
        title.transform.SetParent(lobbyBrowserPanel.transform, false);
        SetAnchorsAndOffset(title, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(600, 80));

        // Neon alt çizgi
        GameObject titleLine = new GameObject("TitleLine");
        titleLine.transform.SetParent(lobbyBrowserPanel.transform, false);
        Image tlImg = titleLine.AddComponent<Image>();
        tlImg.color = new Color(1f, 0.8f, 0.1f, 0.6f);
        SetAnchorsAndOffset(titleLine, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -105), new Vector2(300, 3));

        // ─── Üst Buton Çubuğu ───
        GameObject createRoomBtn = CreateButton("CreateRoomBtn", "⊕ ODA KUR", 34, new Color(0.1f, 0.7f, 0.3f, 0.85f), Color.white);
        createRoomBtn.transform.SetParent(lobbyBrowserPanel.transform, false);
        SetAnchorsAndOffset(createRoomBtn, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150, -160), new Vector2(350, 75));
        AddButtonHoverEffect(createRoomBtn);
        createRoomBtn.GetComponent<Button>().onClick.AddListener(OnCreateRoomClicked);

        GameObject refreshBtn = CreateButton("RefreshBtn", "↻ YENİLE", 34, new Color(0.2f, 0.5f, 1f, 0.85f), Color.white);
        refreshBtn.transform.SetParent(lobbyBrowserPanel.transform, false);
        SetAnchorsAndOffset(refreshBtn, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(200, -160), new Vector2(250, 75));
        AddButtonHoverEffect(refreshBtn);
        refreshBtn.GetComponent<Button>().onClick.AddListener(OnRefreshClicked);

        // ─── Kolon Başlıkları ───
        GameObject headerRow = new GameObject("HeaderRow");
        headerRow.transform.SetParent(lobbyBrowserPanel.transform, false);
        Image headerBg = headerRow.AddComponent<Image>();
        headerBg.color = new Color(0.1f, 0.1f, 0.15f, 0.9f);
        SetAnchorsAndOffset(headerRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -245), new Vector2(870, 50));

        GameObject hName = CreateTextObj("ODA ADI", 26, FontStyle.Bold, new Color(0.6f, 0.6f, 0.7f));
        hName.transform.SetParent(headerRow.transform, false);
        hName.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
        RectTransform hnRt = hName.GetComponent<RectTransform>();
        hnRt.anchorMin = new Vector2(0, 0); hnRt.anchorMax = new Vector2(0.45f, 1);
        hnRt.offsetMin = new Vector2(20, 0); hnRt.offsetMax = Vector2.zero;

        GameObject hPlayers = CreateTextObj("OYUNCULAR", 26, FontStyle.Bold, new Color(0.6f, 0.6f, 0.7f));
        hPlayers.transform.SetParent(headerRow.transform, false);
        hPlayers.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        RectTransform hpRt = hPlayers.GetComponent<RectTransform>();
        hpRt.anchorMin = new Vector2(0.45f, 0); hpRt.anchorMax = new Vector2(0.7f, 1);
        hpRt.offsetMin = Vector2.zero; hpRt.offsetMax = Vector2.zero;

        GameObject hAction = CreateTextObj("İŞLEM", 26, FontStyle.Bold, new Color(0.6f, 0.6f, 0.7f));
        hAction.transform.SetParent(headerRow.transform, false);
        hAction.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        RectTransform haRt = hAction.GetComponent<RectTransform>();
        haRt.anchorMin = new Vector2(0.7f, 0); haRt.anchorMax = new Vector2(1f, 1);
        haRt.offsetMin = Vector2.zero; haRt.offsetMax = Vector2.zero;

        // ─── Oda Listesi (ScrollView) ───
        GameObject scrollViewObj = new GameObject("RoomScrollView");
        scrollViewObj.transform.SetParent(lobbyBrowserPanel.transform, false);
        Image scrollBg = scrollViewObj.AddComponent<Image>();
        scrollBg.color = new Color(0.03f, 0.03f, 0.06f, 0.7f);
        RectTransform svRt = scrollViewObj.GetComponent<RectTransform>();
        svRt.anchorMin = new Vector2(0.5f, 1f);
        svRt.anchorMax = new Vector2(0.5f, 1f);
        svRt.pivot = new Vector2(0.5f, 1f);
        svRt.anchoredPosition = new Vector2(0, -275);
        svRt.sizeDelta = new Vector2(870, 900);

        ScrollRect scrollRect = scrollViewObj.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        // Mask & Viewport
        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollViewObj.transform, false);
        Image vpImg = viewport.AddComponent<Image>();
        vpImg.color = Color.white;
        Mask vpMask = viewport.AddComponent<Mask>();
        vpMask.showMaskGraphic = false;
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = Vector2.zero; vpRt.offsetMax = Vector2.zero;

        // Content — RectTransform ile oluştur (Image olmadan da çalışsın)
        GameObject content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0, 1);
        contentRt.anchorMax = new Vector2(1, 1);
        contentRt.pivot = new Vector2(0.5f, 1);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0, 0);

        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8;
        vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = vpRt;
        scrollRect.content = contentRt;
        roomListContent = content.transform;

        // ─── Durum Mesajı ───
        GameObject statusObj = CreateTextObj("Lobiye bağlanılıyor...", 30, FontStyle.Italic, new Color(0.4f, 0.8f, 1f));
        statusObj.transform.SetParent(lobbyBrowserPanel.transform, false);
        SetAnchorsAndOffset(statusObj, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 170), new Vector2(800, 60));
        statusObj.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        lobbyStatusText = statusObj.GetComponent<Text>();

        // ─── GERİ Butonu ───
        GameObject backBtn = CreateButton("BackBtn", "← GERİ", 36, new Color(0.6f, 0.15f, 0.2f, 0.85f), Color.white);
        backBtn.transform.SetParent(lobbyBrowserPanel.transform, false);
        SetAnchorsAndOffset(backBtn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(350, 80));
        AddButtonHoverEffect(backBtn);
        backBtn.GetComponent<Button>().onClick.AddListener(OnLobbyBackClicked);

        lobbyBrowserPanel.SetActive(false);
    }

    /// <summary>
    /// Oda kurma popup'ı — Oyuncu sayısını seçtirir
    /// </summary>
    private void CreateCreateRoomPopup()
    {
        createRoomPopup = new GameObject("CreateRoomPopup");
        createRoomPopup.transform.SetParent(menuCanvasObj.transform, false);

        // Yarı saydam arka plan (overlay)
        Image overlayBg = createRoomPopup.AddComponent<Image>();
        overlayBg.color = new Color(0, 0, 0, 0.6f);
        RectTransform overlayRt = createRoomPopup.GetComponent<RectTransform>();
        overlayRt.anchorMin = Vector2.zero; overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero; overlayRt.offsetMax = Vector2.zero;

        // İç panel (yüksekliği artırıldı: InputField için yer açıldı)
        GameObject innerPanel = new GameObject("InnerPanel");
        innerPanel.transform.SetParent(createRoomPopup.transform, false);
        ApplyGlassmorphism(innerPanel);
        SetAnchorsAndOffset(innerPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 820));

        GameObject popTitle = CreateTextObj("ODA KUR", 50, FontStyle.Bold, new Color(0.2f, 1f, 0.4f));
        popTitle.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(popTitle, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(500, 70));

        // ─── Oda Adı Girişi ───
        GameObject nameLabel = CreateTextObj("Oda Adı:", 32, FontStyle.Normal, new Color(0.8f, 0.8f, 0.85f));
        nameLabel.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(nameLabel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(500, 45));

        // InputField arka planı
        GameObject inputObj = new GameObject("RoomNameInput");
        inputObj.transform.SetParent(innerPanel.transform, false);
        Image inputBg = inputObj.AddComponent<Image>();
        inputBg.color = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        SetAnchorsAndOffset(inputObj, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -205), new Vector2(550, 70));

        // Outline efekti
        Outline inputOutline = inputObj.AddComponent<Outline>();
        inputOutline.effectColor = new Color(0.3f, 0.7f, 1f, 0.5f);
        inputOutline.effectDistance = new Vector2(2, -2);

        // InputField yazı alanı
        GameObject inputTextObj = new GameObject("InputText");
        inputTextObj.transform.SetParent(inputObj.transform, false);
        Text inputText = inputTextObj.AddComponent<Text>();
        inputText.font = GetMenuFont();
        inputText.fontSize = 32;
        inputText.color = Color.white;
        inputText.alignment = TextAnchor.MiddleLeft;
        inputText.horizontalOverflow = HorizontalWrapMode.Overflow;
        RectTransform itRt = inputTextObj.GetComponent<RectTransform>();
        itRt.anchorMin = Vector2.zero; itRt.anchorMax = Vector2.one;
        itRt.offsetMin = new Vector2(15, 5); itRt.offsetMax = new Vector2(-15, -5);

        // Placeholder yazısı
        GameObject placeholderObj = new GameObject("Placeholder");
        placeholderObj.transform.SetParent(inputObj.transform, false);
        Text placeholderText = placeholderObj.AddComponent<Text>();
        placeholderText.font = GetMenuFont();
        placeholderText.fontSize = 30;
        placeholderText.fontStyle = FontStyle.Italic;
        placeholderText.color = new Color(0.4f, 0.4f, 0.5f);
        placeholderText.alignment = TextAnchor.MiddleLeft;
        placeholderText.text = "Oda adı girin...";
        placeholderText.horizontalOverflow = HorizontalWrapMode.Overflow;
        RectTransform phRt = placeholderObj.GetComponent<RectTransform>();
        phRt.anchorMin = Vector2.zero; phRt.anchorMax = Vector2.one;
        phRt.offsetMin = new Vector2(15, 5); phRt.offsetMax = new Vector2(-15, -5);

        // InputField bileşeni
        roomNameInputField = inputObj.AddComponent<InputField>();
        roomNameInputField.textComponent = inputText;
        roomNameInputField.placeholder = placeholderText;
        roomNameInputField.characterLimit = 20;
        roomNameInputField.contentType = InputField.ContentType.Standard;

        // ─── Oyuncu Sayısı Seçimi ───
        GameObject subText = CreateTextObj("Oyuncu sayısını seçin:", 32, FontStyle.Normal, new Color(0.8f, 0.8f, 0.85f));
        subText.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(subText, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -280), new Vector2(500, 50));

        // 2 Oyuncu
        GameObject btn2 = CreateButton("Create2", "2 Oyuncu", 38, new Color(0.2f, 0.6f, 1f, 0.85f), Color.white);
        btn2.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(btn2, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -360), new Vector2(450, 80));
        AddButtonHoverEffect(btn2);
        btn2.GetComponent<Button>().onClick.AddListener(() => OnCreateRoom(2));

        // 3 Oyuncu
        GameObject btn3 = CreateButton("Create3", "3 Oyuncu", 38, new Color(0.2f, 0.8f, 0.2f, 0.85f), Color.white);
        btn3.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(btn3, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -450), new Vector2(450, 80));
        AddButtonHoverEffect(btn3);
        btn3.GetComponent<Button>().onClick.AddListener(() => OnCreateRoom(3));

        // 4 Oyuncu
        GameObject btn4 = CreateButton("Create4", "4 Oyuncu", 38, new Color(1f, 0.6f, 0.1f, 0.85f), Color.white);
        btn4.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(btn4, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -540), new Vector2(450, 80));
        AddButtonHoverEffect(btn4);
        btn4.GetComponent<Button>().onClick.AddListener(() => OnCreateRoom(4));

        // İptal
        GameObject cancelBtn = CreateButton("CancelCreate", "İPTAL", 34, new Color(0.5f, 0.1f, 0.15f, 0.85f), Color.white);
        cancelBtn.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(cancelBtn, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -660), new Vector2(300, 70));
        AddButtonHoverEffect(cancelBtn);
        cancelBtn.GetComponent<Button>().onClick.AddListener(() => createRoomPopup.SetActive(false));

        createRoomPopup.SetActive(false);
    }

    /// <summary>
    /// Çevrimdışı oyun kurma popup'ı — Oyuncu sayısını seçtirir
    /// </summary>
    private void CreateOfflineRoomPopup()
    {
        createOfflineRoomPopup = new GameObject("CreateOfflineRoomPopup");
        createOfflineRoomPopup.transform.SetParent(menuCanvasObj.transform, false);

        // Yarı saydam arka plan (overlay)
        Image overlayBg = createOfflineRoomPopup.AddComponent<Image>();
        overlayBg.color = new Color(0, 0, 0, 0.6f);
        RectTransform overlayRt = createOfflineRoomPopup.GetComponent<RectTransform>();
        overlayRt.anchorMin = Vector2.zero; overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero; overlayRt.offsetMax = Vector2.zero;

        // İç panel
        GameObject innerPanel = new GameObject("InnerPanel");
        innerPanel.transform.SetParent(createOfflineRoomPopup.transform, false);
        ApplyGlassmorphism(innerPanel);
        SetAnchorsAndOffset(innerPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 650));

        GameObject popTitle = CreateTextObj("ÇEVRİMDIŞI OYNA", 50, FontStyle.Bold, new Color(0.2f, 1f, 0.4f));
        popTitle.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(popTitle, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(500, 70));

        GameObject subText = CreateTextObj("Oyuncu sayısını seçin:", 32, FontStyle.Normal, new Color(0.8f, 0.8f, 0.85f));
        subText.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(subText, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(500, 50));

        // 2 Oyuncu
        GameObject btn2 = CreateButton("CreateOffline2", "2 Oyuncu", 38, new Color(0.2f, 0.6f, 1f, 0.85f), Color.white);
        btn2.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(btn2, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(450, 80));
        AddButtonHoverEffect(btn2);
        btn2.GetComponent<Button>().onClick.AddListener(() => OnCreateOfflineRoom(2));

        // 3 Oyuncu
        GameObject btn3 = CreateButton("CreateOffline3", "3 Oyuncu", 38, new Color(0.2f, 0.8f, 0.2f, 0.85f), Color.white);
        btn3.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(btn3, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(450, 80));
        AddButtonHoverEffect(btn3);
        btn3.GetComponent<Button>().onClick.AddListener(() => OnCreateOfflineRoom(3));

        // 4 Oyuncu
        GameObject btn4 = CreateButton("CreateOffline4", "4 Oyuncu", 38, new Color(1f, 0.6f, 0.1f, 0.85f), Color.white);
        btn4.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(btn4, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -430), new Vector2(450, 80));
        AddButtonHoverEffect(btn4);
        btn4.GetComponent<Button>().onClick.AddListener(() => OnCreateOfflineRoom(4));

        // İptal
        GameObject cancelBtn = CreateButton("CancelOffline", "İPTAL", 34, new Color(0.5f, 0.1f, 0.15f, 0.85f), Color.white);
        cancelBtn.transform.SetParent(innerPanel.transform, false);
        SetAnchorsAndOffset(cancelBtn, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -550), new Vector2(300, 70));
        AddButtonHoverEffect(cancelBtn);
        cancelBtn.GetComponent<Button>().onClick.AddListener(() => createOfflineRoomPopup.SetActive(false));

        createOfflineRoomPopup.SetActive(false);
    }

    /// <summary>
    /// Oda kurulduktan sonra gösterilen bekleme ekranı
    /// </summary>
    private void CreateWaitingRoomUI()
    {
        waitingRoomPanel = new GameObject("WaitingRoomPanel");
        waitingRoomPanel.transform.SetParent(menuCanvasObj.transform, false);
        ApplyGlassmorphism(waitingRoomPanel);
        SetAnchorsAndOffset(waitingRoomPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 550));

        GameObject wTitle = CreateTextObj("⏳ ODA KURULDU", 48, FontStyle.Bold, new Color(0.2f, 1f, 0.4f));
        wTitle.transform.SetParent(waitingRoomPanel.transform, false);
        SetAnchorsAndOffset(wTitle, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(700, 70));

        GameObject wStatus = CreateTextObj("Oyuncular bekleniyor: 1/?", 36, FontStyle.Normal, new Color(0.9f, 0.9f, 0.95f));
        wStatus.transform.SetParent(waitingRoomPanel.transform, false);
        SetAnchorsAndOffset(wStatus, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(700, 60));
        wStatus.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        waitingStatusText = wStatus.GetComponent<Text>();

        // Animasyonlu bekleme noktaları
        GameObject dots = CreateTextObj("● ● ●", 40, FontStyle.Bold, new Color(0.3f, 0.8f, 1f));
        dots.transform.SetParent(waitingRoomPanel.transform, false);
        SetAnchorsAndOffset(dots, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(200, 50));

        // İptal Butonu
        GameObject cancelWait = CreateButton("CancelWait", "❌ İPTAL ET", 36, new Color(0.7f, 0.15f, 0.2f, 0.9f), Color.white);
        cancelWait.transform.SetParent(waitingRoomPanel.transform, false);
        SetAnchorsAndOffset(cancelWait, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(400, 85));
        AddButtonHoverEffect(cancelWait);
        cancelWait.GetComponent<Button>().onClick.AddListener(OnCancelWaitingRoom);

        waitingRoomPanel.SetActive(false);
    }

    // ================================================================
    //  LOBİ TARAYICI LOJİĞİ
    // ================================================================

    private void OnPlayClicked()
    {
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
        lobbyBrowserPanel.SetActive(true);
        StartCoroutine(SlidePopup(lobbyBrowserPanel, true));

        // Unity Services'ı başlat ve listeyi çek
        StartCoroutine(InitAndRefreshLobby());
    }

    private void OnOfflinePlayClicked()
    {
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
        createOfflineRoomPopup.SetActive(true);
    }

    private IEnumerator InitAndRefreshLobby()
    {
        if (!servicesInitialized)
        {
            SetLobbyStatus("Unity Services başlatılıyor...");
            var initTask = InitializeUnityServicesAsync();
            yield return new WaitUntil(() => initTask.IsCompleted);
            servicesInitialized = true;
        }

        // Aynı zamanda LAN taraması da başlat
        discovery.StopScanning();
        discovery.StartScanning();

        yield return RefreshLobbyListCoroutine();

        // Otomatik yenileme başlat
        if (autoRefreshCoroutine != null) StopCoroutine(autoRefreshCoroutine);
        autoRefreshCoroutine = StartCoroutine(AutoRefreshCoroutine());
    }

    private void OnRefreshClicked()
    {
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
        StartCoroutine(RefreshLobbyListCoroutine());
    }

    private void OnCreateRoomClicked()
    {
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
        createRoomPopup.SetActive(true);
    }

    private void OnLobbyBackClicked()
    {
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);

        // Otomatik yenilemeyi durdur
        if (autoRefreshCoroutine != null) { StopCoroutine(autoRefreshCoroutine); autoRefreshCoroutine = null; }
        discovery.StopScanning();

        StartCoroutine(SlidePopup(lobbyBrowserPanel, false));
    }

    /// <summary>
    /// Unity Lobby API'den tüm açık odaları çeker ve listeyi günceller
    /// </summary>
    private IEnumerator RefreshLobbyListCoroutine()
    {
        SetLobbyStatus("Odalar yükleniyor...");

        Task<QueryResponse> queryTask = null;
        try
        {
            QueryLobbiesOptions options = new QueryLobbiesOptions
            {
                Count = 25, // Maksimum 25 oda göster
                Filters = new List<QueryFilter>
                {
                    // Sadece boş yeri olan odaları getir (isteğe bağlı olarak dolu olanları da gösterebiliriz)
                    // new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT)
                },
                Order = new List<QueryOrder>
                {
                    new QueryOrder(false, QueryOrder.FieldOptions.Created)
                }
            };
            queryTask = LobbyService.Instance.QueryLobbiesAsync(options);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Lobby] Sorgu hatası: " + e.Message);
            SetLobbyStatus("Bağlantı hatası! Tekrar deneyin.");
            yield break;
        }

        if (queryTask != null)
        {
            yield return new WaitUntil(() => queryTask.IsCompleted);

            if (queryTask.IsCompletedSuccessfully)
            {
                var lobbies = queryTask.Result.Results;
                PopulateRoomList(lobbies);

                if (lobbies.Count == 0)
                    SetLobbyStatus("Açık oda bulunamadı. Yeni oda kurabilirsiniz!");
                else
                    SetLobbyStatus($"{lobbies.Count} oda bulundu.");
            }
            else
            {
                SetLobbyStatus("Oda listesi alınamadı!");
                Debug.LogWarning("[Lobby] QueryLobbiesAsync failed: " + queryTask.Exception);
            }
        }
    }

    /// <summary>
    /// Her 5 saniyede bir lobi listesini otomatik yeniler
    /// </summary>
    private IEnumerator AutoRefreshCoroutine()
    {
        while (lobbyBrowserPanel != null && lobbyBrowserPanel.activeSelf)
        {
            yield return new WaitForSeconds(5f);
            if (lobbyBrowserPanel.activeSelf)
                yield return RefreshLobbyListCoroutine();
        }
    }

    /// <summary>
    /// Oda listesini temizler ve yeniden doldurur
    /// </summary>
    private void PopulateRoomList(List<Lobby> lobbies)
    {
        // Eski satırları temizle
        foreach (var row in roomRowObjects)
        {
            if (row != null) Destroy(row);
        }
        roomRowObjects.Clear();

        foreach (var lobby in lobbies)
        {
            CreateRoomRow(lobby);
        }
    }

    /// <summary>
    /// Bir oda için satır kartı oluşturur
    /// </summary>
    private void CreateRoomRow(Lobby lobby)
    {
        bool isFull = lobby.AvailableSlots <= 0;
        int current = lobby.MaxPlayers - lobby.AvailableSlots;
        int max = lobby.MaxPlayers;

        GameObject row = new GameObject("RoomRow_" + lobby.Id);
        row.transform.SetParent(roomListContent, false);

        Image rowBg = row.AddComponent<Image>();
        rowBg.color = isFull 
            ? new Color(0.15f, 0.08f, 0.08f, 0.7f)  // Kırmızımsı — dolu
            : new Color(0.05f, 0.12f, 0.08f, 0.7f);  // Yeşilimsi — katılabilir

        LayoutElement le = row.AddComponent<LayoutElement>();
        le.preferredHeight = 90;
        le.minHeight = 90;

        // Sol kenar renk şeridi
        GameObject accent = new GameObject("Accent");
        accent.transform.SetParent(row.transform, false);
        Image accentImg = accent.AddComponent<Image>();
        Color accentColor = max switch
        {
            2 => new Color(0.2f, 0.6f, 1f),   // Mavi
            3 => new Color(0.2f, 0.9f, 0.3f),  // Yeşil
            4 => new Color(1f, 0.7f, 0.1f),    // Turuncu
            _ => Color.white
        };
        accentImg.color = isFull ? accentColor * 0.4f : accentColor;
        RectTransform acRt = accent.GetComponent<RectTransform>();
        acRt.anchorMin = Vector2.zero; acRt.anchorMax = new Vector2(0, 1);
        acRt.offsetMin = Vector2.zero; acRt.offsetMax = new Vector2(6, 0);

        // Oda Adı
        string roomName = lobby.Name;
        if (roomName.Length > 20) roomName = roomName.Substring(0, 20) + "…";
        GameObject nameObj = CreateTextObj(roomName, 28, FontStyle.Bold, Color.white);
        nameObj.transform.SetParent(row.transform, false);
        nameObj.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
        RectTransform nameRt = nameObj.GetComponent<RectTransform>();
        nameRt.anchorMin = new Vector2(0, 0); nameRt.anchorMax = new Vector2(0.45f, 1);
        nameRt.offsetMin = new Vector2(20, 0); nameRt.offsetMax = Vector2.zero;

        // Oyuncu sayısı
        string playerStr = $"{current}/{max}";
        Color playerColor = isFull ? new Color(1f, 0.3f, 0.3f) : new Color(0.3f, 1f, 0.5f);
        GameObject playersObj = CreateTextObj(playerStr, 32, FontStyle.Bold, playerColor);
        playersObj.transform.SetParent(row.transform, false);
        playersObj.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
        RectTransform plRt = playersObj.GetComponent<RectTransform>();
        plRt.anchorMin = new Vector2(0.45f, 0); plRt.anchorMax = new Vector2(0.7f, 1);
        plRt.offsetMin = Vector2.zero; plRt.offsetMax = Vector2.zero;

        // Katıl butonu veya DOLU etiketi
        if (!isFull)
        {
            GameObject joinBtn = CreateButton("JoinBtn_" + lobby.Id, "KATIL", 28, new Color(0.1f, 0.7f, 0.3f, 0.9f), Color.white);
            joinBtn.transform.SetParent(row.transform, false);
            RectTransform jbRt = joinBtn.GetComponent<RectTransform>();
            jbRt.anchorMin = new Vector2(0.72f, 0.15f); jbRt.anchorMax = new Vector2(0.97f, 0.85f);
            jbRt.offsetMin = Vector2.zero; jbRt.offsetMax = Vector2.zero;

            // Lobby referansını yakala (closure)
            string joinCode = lobby.Data.ContainsKey("JoinCode") ? lobby.Data["JoinCode"].Value : null;
            joinBtn.GetComponent<Button>().onClick.AddListener(() =>
            {
                AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
                OnJoinRoom(joinCode);
            });
        }
        else
        {
            GameObject fullLabel = CreateTextObj("DOLU", 28, FontStyle.Bold, new Color(0.5f, 0.3f, 0.3f));
            fullLabel.transform.SetParent(row.transform, false);
            fullLabel.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            RectTransform flRt = fullLabel.GetComponent<RectTransform>();
            flRt.anchorMin = new Vector2(0.7f, 0); flRt.anchorMax = new Vector2(1f, 1);
            flRt.offsetMin = Vector2.zero; flRt.offsetMax = Vector2.zero;
        }

        roomRowObjects.Add(row);
    }

    // ================================================================
    //  ODA OLUŞTURMA & KATILMA
    // ================================================================

    private void OnCreateRoom(int maxPlayers)
    {
        // Zaten oda kuruluyorsa engelle
        if (isHostingRoom)
        {
            SetLobbyStatus("Zaten bir oda kurulmakta!");
            return;
        }

        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
        
        // Kullanıcının girdiği oda adını al (boşsa otomatik isim üret)
        _pendingRoomName = (roomNameInputField != null && !string.IsNullOrWhiteSpace(roomNameInputField.text))
            ? roomNameInputField.text.Trim()
            : $"Oda_{Random.Range(100, 999)}";
        
        createRoomPopup.SetActive(false);
        isHostingRoom = true;
        _pendingMaxPlayers = maxPlayers;
        StartCoroutine(CreateLobbyAndHost(maxPlayers));
    }

    private bool _isStartingOffline = false; // Çift tıklama koruması
    private GameObject _offlineLoadingPanel; // Yükleniyor göstergesi

    private void OnCreateOfflineRoom(int maxPlayers)
    {
        if (_isStartingOffline) return; // Çift tıklama koruması
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
        createOfflineRoomPopup.SetActive(false);
        _pendingMaxPlayers = maxPlayers;
        StartCoroutine(StartOfflineGame(maxPlayers));
    }

    private void ShowOfflineLoadingPanel(string message)
    {
        if (_offlineLoadingPanel == null)
        {
            _offlineLoadingPanel = new GameObject("OfflineLoadingPanel");
            _offlineLoadingPanel.transform.SetParent(menuCanvasObj.transform, false);
            Image bg = _offlineLoadingPanel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.85f);
            RectTransform rt = _offlineLoadingPanel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            GameObject txtObj = new GameObject("LoadingText");
            txtObj.transform.SetParent(_offlineLoadingPanel.transform, false);
            Text txt = txtObj.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (txt.font == null) txt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            txt.fontSize = 42;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = message;
            RectTransform trt = txtObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        }
        else
        {
            Text txt = _offlineLoadingPanel.GetComponentInChildren<Text>();
            if (txt != null) txt.text = message;
        }
        _offlineLoadingPanel.SetActive(true);
    }

    private void HideOfflineLoadingPanel()
    {
        if (_offlineLoadingPanel != null) _offlineLoadingPanel.SetActive(false);
    }

    private IEnumerator StartOfflineGame(int maxPlayers)
    {
        _isStartingOffline = true;
        ShowOfflineLoadingPanel("⏳ Çevrimdışı oyun hazırlanıyor...");

        // Eğer ağ zaten çalışıyorsa önce kapat
        if (NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
            yield return new WaitForSeconds(0.3f);
        }

        Unity.Netcode.Transports.UTP.UnityTransport transport = NetworkManager.Singleton.NetworkConfig.NetworkTransport as Unity.Netcode.Transports.UTP.UnityTransport;
        
        bool configFailed = false;
        try
        {
            ConfigureNetworkManager();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"ConfigureNetworkManager Hata: {e.Message}");
            configFailed = true;
        }

        if (configFailed)
        {
            ShowOfflineLoadingPanel("❌ HATA: Ağ ayarları yapılamadı.\nAna menüye dönülüyor...");
            yield return new WaitForSeconds(2f);
            HideOfflineLoadingPanel();
            _isStartingOffline = false;
            yield break;
        }

        // Güvenilir port bul ve bağlan
        bool hostStarted = false;
        int maxRetries = 5;

        while (maxRetries > 0 && !hostStarted)
        {
            if (transport != null)
            {
                // FindAvailablePort ile gerçekten boş olan bir port bul
                ushort safePort = FindAvailablePort((ushort)UnityEngine.Random.Range(10000, 60000));
                // Android uyumluluğu: client 127.0.0.1'e bağlanır, server 0.0.0.0'da dinler
                transport.SetConnectionData("127.0.0.1", safePort, "0.0.0.0");
                Debug.Log($"[Offline] Port deneniyor: {safePort}");
            }

            try
            {
                hostStarted = NetworkManager.Singleton.StartHost();
                Debug.Log($"[Offline] StartHost sonucu: {hostStarted}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Offline] StartHost Exception: {e.Message}");
                hostStarted = false;
            }

            if (!hostStarted)
            {
                Debug.LogWarning($"[Offline] Host başlatılamadı, kalan deneme: {maxRetries - 1}");
                try { NetworkManager.Singleton.Shutdown(); } catch { }
                yield return new WaitForSeconds(0.3f);
                maxRetries--;
            }
        }

        if (!hostStarted)
        {
            ShowOfflineLoadingPanel("❌ HATA: Çevrimdışı bağlantı kurulamadı!\nLütfen uygulamayı yeniden başlatın.");
            yield return new WaitForSeconds(3f);
            HideOfflineLoadingPanel();
            _isStartingOffline = false;
            yield break;
        }

        ShowOfflineLoadingPanel("🎮 Oyun yükleniyor...");
        yield return null; // Bir frame bekle - UI güncellenmesi için

        // GameManager'ı oluştur ve Spawn et
        bool spawnFailed = false;
        bool filesMissing = false;
        try
        {
            GameObject gmPrefab = Resources.Load<GameObject>("GameManagerPrefab");
            if (gmPrefab != null)
            {
                GameObject gmObj = Instantiate(gmPrefab);
                gmObj.GetComponent<NetworkObject>().Spawn();
                Debug.Log("[Offline] GameManager spawn edildi.");
            }
            else
            {
                filesMissing = true;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[Offline] GameManager Spawn Hatası: {e.Message}");
            spawnFailed = true;
        }

        if (filesMissing)
        {
            Debug.LogError("[Offline] GameManagerPrefab Resources klasöründe bulunamadı!");
            ShowOfflineLoadingPanel("❌ HATA: Oyun dosyaları eksik!");
            yield return new WaitForSeconds(3f);
            HideOfflineLoadingPanel();
            NetworkManager.Singleton.Shutdown();
            _isStartingOffline = false;
            yield break;
        }

        if (spawnFailed)
        {
            ShowOfflineLoadingPanel("❌ HATA: Oyun motoru yüklenemedi!");
            yield return new WaitForSeconds(3f);
            HideOfflineLoadingPanel();
            NetworkManager.Singleton.Shutdown();
            _isStartingOffline = false;
            yield break;
        }
        
        // OnNetworkSpawn'ın tamamlanmasını bekle
        float waitTime = 0f;
        while (GameManager.Instance == null && waitTime < 3f)
        {
            yield return new WaitForSeconds(0.1f);
            waitTime += 0.1f;
        }

        if (GameManager.Instance == null)
        {
            Debug.LogError("[Offline] GameManager.Instance 3 saniye sonra hâlâ null!");
            ShowOfflineLoadingPanel("❌ HATA: Oyun başlatılamadı!");
            yield return new WaitForSeconds(3f);
            HideOfflineLoadingPanel();
            NetworkManager.Singleton.Shutdown();
            _isStartingOffline = false;
            yield break;
        }

        // Oyunu başlat!
        GameManager.Instance.totalPlayers.Value = maxPlayers;
        GameManager.Instance.StartGameFromMenu(maxPlayers);

        // Menüyü açıkça gizle ve ambians'ı durdur
        AudioManager.Instance?.StopAmbiance();
        HideOfflineLoadingPanel();
        if (menuCanvasObj != null) menuCanvasObj.SetActive(false);

        _isStartingOffline = false;
        Debug.Log($"[Offline] Çevrimdışı oyun başarıyla başlatıldı! {maxPlayers} oyuncu.");
    }

    private void OnJoinRoom(string joinCode)
    {
        if (string.IsNullOrEmpty(joinCode))
        {
            SetLobbyStatus("Bu oda için bağlantı kodu bulunamadı!");
            return;
        }

        // Otomatik yenilemeyi durdur
        if (autoRefreshCoroutine != null) { StopCoroutine(autoRefreshCoroutine); autoRefreshCoroutine = null; }

        SetLobbyStatus("Odaya katılınıyor...");
        JoinWithRelay(joinCode);
    }

    private IEnumerator CreateLobbyAndHost(int maxPlayers)
    {
        // Otomatik yenilemeyi durdur
        if (autoRefreshCoroutine != null) { StopCoroutine(autoRefreshCoroutine); autoRefreshCoroutine = null; }

        // Bekleme ekranını göster
        lobbyBrowserPanel.SetActive(false);
        waitingRoomPanel.SetActive(true);
        UpdateWaitingStatus(1, maxPlayers);

        // 1. Relay allocation oluştur
        SetWaitingDetail("Sunucu hazırlanıyor...");
        var relayTask = RelayService.Instance.CreateAllocationAsync(maxPlayers - 1);
        yield return new WaitUntil(() => relayTask.IsCompleted);
        if (relayTask.IsFaulted) { SetWaitingDetail("Relay hatası!"); yield break; }
        var allocation = relayTask.Result;

        var codeTask = RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
        yield return new WaitUntil(() => codeTask.IsCompleted);
        if (codeTask.IsFaulted) { SetWaitingDetail("Kod alma hatası!"); yield break; }
        string relayCode = codeTask.Result;

        // 2. Global Lobby oluştur
        string lobbyName = _pendingRoomName;
        var lobbyOptions = new CreateLobbyOptions {
            IsPrivate = false,
            Data = new Dictionary<string, DataObject> {
                { "JoinCode", new DataObject(DataObject.VisibilityOptions.Public, relayCode) }
            }
        };

        SetWaitingDetail("Lobi oluşturuluyor...");
        var lobbyTask = LobbyService.Instance.CreateLobbyAsync(lobbyName, maxPlayers, lobbyOptions);
        yield return new WaitUntil(() => lobbyTask.IsCompleted);
        if (lobbyTask.IsFaulted)
        {
            SetWaitingDetail("Lobi oluşturma hatası!");
            Debug.LogError("[Lobby] CreateLobbyAsync failed: " + lobbyTask.Exception);
            yield break;
        }
        currentHostedLobby = lobbyTask.Result;

        // 3. Heartbeat başlat (Unity Lobby 30 saniye sonra odayı siler)
        if (heartbeatCoroutine != null) StopCoroutine(heartbeatCoroutine);
        heartbeatCoroutine = StartCoroutine(LobbyHeartbeatCoroutine());

        // 4. LAN broadcast başlat (yerel ağdaki oyuncuların bulabilmesi için — hata verirse sessizce geç)
        try
        {
            ushort hostPort = NetworkManager.Singleton.GetComponent<UnityTransport>().ConnectionData.Port;
            discovery.StartBroadcasting("MagneticMayhem", hostPort, maxPlayers);
        }
        catch (System.Exception) { /* LAN yayını opsiyonel, hata verirse sessizce geç */ }

        // 5. Transport ayarla ve Host başlat
        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        transport.SetRelayServerData(new RelayServerData(allocation, "dtls"));

        ConfigureNetworkManager();

        NetworkManager.Singleton.OnClientConnectedCallback += OnWaitingRoomClientConnected;
        NetworkManager.Singleton.StartHost();

        UpdateWaitingStatus(1, maxPlayers);
        SetWaitingDetail($"Oda: {lobbyName}");
    }

    /// <summary>
    /// Lobby heartbeat — 15 saniyede bir ping gönderir
    /// </summary>
    private IEnumerator LobbyHeartbeatCoroutine()
    {
        while (currentHostedLobby != null)
        {
            yield return new WaitForSeconds(15f);
            if (currentHostedLobby != null)
            {
                try
                {
                    LobbyService.Instance.SendHeartbeatPingAsync(currentHostedLobby.Id);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[Lobby] Heartbeat hatası: " + e.Message);
                }
            }
        }
    }

    /// <summary>
    /// Bekleme odasında yeni oyuncu bağlandığında tetiklenir
    /// </summary>
    private void OnWaitingRoomClientConnected(ulong clientId)
    {
        if (!NetworkManager.Singleton.IsServer) return;

        int count = NetworkManager.Singleton.ConnectedClientsList.Count;
        UpdateWaitingStatus(count, _pendingMaxPlayers);
        Debug.Log($"[Lobby] Oyuncu bağlandı! Toplam: {count}/{_pendingMaxPlayers}");

        if (count >= _pendingMaxPlayers)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnWaitingRoomClientConnected;

            // Lobi dolduysa sil (artık listelenmeye gerek yok)
            if (currentHostedLobby != null)
            {
                try { LobbyService.Instance.DeleteLobbyAsync(currentHostedLobby.Id); }
                catch { }
                currentHostedLobby = null;
            }
            if (heartbeatCoroutine != null) { StopCoroutine(heartbeatCoroutine); heartbeatCoroutine = null; }
            discovery.StopBroadcasting();

            StartCoroutine(StartGameAfterDelay(0.8f));
        }
    }

    private IEnumerator StartGameAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        // GameManager henüz yoksa, prefab'dan oluştur ve network'e spawn et
        if (GameManager.Instance == null)
        {
            GameObject gmPrefab = Resources.Load<GameObject>("GameManagerPrefab");
            if (gmPrefab != null)
            {
                GameObject gmObj = Instantiate(gmPrefab);
                gmObj.GetComponent<NetworkObject>().Spawn();
                Debug.Log("[Lobby] GameManagerPrefab spawn edildi.");
                
                // Spawn olduktan sonra 1 frame bekle (Awake/OnNetworkSpawn çalışsın)
                yield return new WaitForSeconds(0.5f);
            }
            else
            {
                Debug.LogError("[Lobby] GameManagerPrefab Resources'da bulunamadı!");
                yield break;
            }
        }

        // Şimdi GameManager kesinlikle var
        if (GameManager.Instance != null)
        {
            GameManager.Instance.totalPlayers.Value = _pendingMaxPlayers;
            GameManager.Instance.StartGameFromMenu(_pendingMaxPlayers);
            Debug.Log($"[Lobby] Oyun başlatıldı! {_pendingMaxPlayers} oyuncu.");
        }
        else
        {
            Debug.LogError("[Lobby] GameManager hala bulunamadı!");
        }

        // Menüyü gizle
        waitingRoomPanel.SetActive(false);
        if (menuCanvasObj != null) menuCanvasObj.SetActive(false);
        AudioManager.Instance?.StopAmbiance();
    }

    /// <summary>
    /// Bekleme odasından çıkış — Lobi siler, network kapatır
    /// </summary>
    private void OnCancelWaitingRoom()
    {
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);

        // Oda kurma kilidini aç
        isHostingRoom = false;

        // Callback'i kaldır
        NetworkManager.Singleton.OnClientConnectedCallback -= OnWaitingRoomClientConnected;

        // Lobi sil
        if (currentHostedLobby != null)
        {
            try { LobbyService.Instance.DeleteLobbyAsync(currentHostedLobby.Id); }
            catch { }
            currentHostedLobby = null;
        }

        // Heartbeat durdur
        if (heartbeatCoroutine != null) { StopCoroutine(heartbeatCoroutine); heartbeatCoroutine = null; }
        discovery.StopBroadcasting();

        // Network kapat
        if (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer)
            NetworkManager.Singleton.Shutdown();

        // UI geri dön
        waitingRoomPanel.SetActive(false);
        lobbyBrowserPanel.SetActive(true);

        // Listeyi yenile
        StartCoroutine(RefreshLobbyListCoroutine());
        if (autoRefreshCoroutine != null) StopCoroutine(autoRefreshCoroutine);
        autoRefreshCoroutine = StartCoroutine(AutoRefreshCoroutine());
    }

    // ================================================================
    //  LAN KEŞİF (Mevcut sistem - değişmedi)
    // ================================================================

    private void OnLANServerFound(NetworkDiscovery.DiscoveryData data, IPEndPoint endPoint)
    {
        // LAN bulduğunda artık otomatik bağlanma yapmıyoruz
        // Kullanıcı lobi listesinden seçecek
        // Ancak LAN odalarını da listeye ekleyebiliriz (gelecekte)
        Debug.Log($"[LAN] Oda bulundu: {data.ServerName} ({endPoint.Address}:{data.Port})");
    }

    // ================================================================
    //  RELAY İLE KATILMA (Mevcut sistem - değişmedi)
    // ================================================================

    private async void JoinWithRelay(string joinCode)
    {
        SetLobbyStatus("Odaya Katılınıyor...");
        
        try
        {
            await InitializeUnityServices();
            JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            transport.SetRelayServerData(new RelayServerData(joinAllocation, "dtls"));

            ConfigureNetworkManager();
            NetworkManager.Singleton.StartClient();

            SetLobbyStatus("Bağlandı! Oyun yükleniyor...");

            lobbyBrowserPanel.SetActive(false);
            if (menuCanvasObj != null) menuCanvasObj.SetActive(false);
            AudioManager.Instance?.StopAmbiance();
        }
        catch (System.Exception e)
        {
            SetLobbyStatus($"Bağlantı Hatası: {e.Message}");
        }
    }

    // ================================================================
    //  UNITY SERVICES & NETWORK CONFIG (Mevcut - değişmedi)
    // ================================================================

    private async Task InitializeUnityServicesAsync()
    {
        await InitializeUnityServices();
    }

    private async Task InitializeUnityServices()
    {
        try 
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // ParrelSync veya çift ekran için profil ayarı
                InitializationOptions options = new InitializationOptions();
                
                // Klasör yoluna bakarak klon olup olmadığını anla (%100 garanti yöntem)
                string currentPath = System.IO.Directory.GetCurrentDirectory();
                if (currentPath.ToLower().Contains("clone")) {
                    options.SetProfile("ClonePlayer_" + UnityEngine.Random.Range(1, 999));
                } else {
                    options.SetProfile("MainPlayer");
                }

                await UnityServices.InitializeAsync(options);
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
            Debug.Log($"[Lobby] Unity Services Hazır. Profil: {AuthenticationService.Instance.Profile}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[Lobby] Servis başlatma hatası: {e.Message}");
        }
    }

    private void ConfigureNetworkManager()
    {
        NetworkManager.Singleton.NetworkConfig.ForceSamePrefabs = false;
        NetworkManager.Singleton.NetworkConfig.EnableSceneManagement = false;
        
        GameObject magnetPrefab = Resources.Load<GameObject>("MagnetPiecePrefab");
        GameObject netGmPrefab = Resources.Load<GameObject>("GameManagerPrefab");
        
        if (magnetPrefab != null && !NetworkManager.Singleton.NetworkConfig.Prefabs.Contains(magnetPrefab))
            NetworkManager.Singleton.AddNetworkPrefab(magnetPrefab);
        if (netGmPrefab != null && !NetworkManager.Singleton.NetworkConfig.Prefabs.Contains(netGmPrefab))
            NetworkManager.Singleton.AddNetworkPrefab(netGmPrefab);
    }

    // ================================================================
    //  UI YARDIMCI FONKSİYONLARI
    // ================================================================

    private void SetLobbyStatus(string msg)
    {
        if (lobbyStatusText != null) lobbyStatusText.text = msg;
        Debug.Log($"[Lobby] {msg}");
    }

    private void UpdateWaitingStatus(int current, int max)
    {
        if (waitingStatusText != null)
            waitingStatusText.text = $"Oyuncular bekleniyor: {current}/{max}";
    }

    private void SetWaitingDetail(string msg)
    {
        Debug.Log($"[Lobby] {msg}");
    }

    // ================================================================
    //  KURALLAR POPUP (Mevcut - değişmedi)
    // ================================================================

    private void OnRulesClicked()
    {
        AudioManager.Instance?.Play(AudioManager.SoundType.ButtonClick);
        rulesPopup.SetActive(true);
        StartCoroutine(SlidePopup(rulesPopup, true));
    }

    private void CreateRulesPopup()
    {
        rulesPopup = new GameObject("RulesPopup");
        rulesPopup.transform.SetParent(menuCanvasObj.transform, false);
        ApplyGlassmorphism(rulesPopup);
        SetAnchorsAndOffset(rulesPopup, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(850, 1100));

        GameObject title = CreateTextObj("KURALLAR", 55, FontStyle.Bold, new Color(0.2f, 0.8f, 1f));
        title.transform.SetParent(rulesPopup.transform, false);
        SetAnchorsAndOffset(title, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -100), new Vector2(600, 100));

        string rulesBody = 
        "1. Her oyuncunun kendine ait taşları vardır.\n\n" +
        "2. Sırası gelen oyuncu, kendi rezervinden bir taşı ortadaki masaya bırakır.\n\n" +
        "3. Süre sınırı vardır, süre dolarsa sıranı kaybedersin.\n\n" +
        "4. Mıknatısları birbirine değdirmeden yerleştir! Eğer taşları yapıştırırsan, hepsi geri döner ve eksi puan yersin.\n\n" +
        "5. Elindeki taşları ilk bitiren kazanır!";

        GameObject body = CreateTextObj(rulesBody, 36, FontStyle.Normal, new Color(0.9f, 0.9f, 0.95f));
        body.transform.SetParent(rulesPopup.transform, false);
        Text bodyTxt = body.GetComponent<Text>();
        bodyTxt.alignment = TextAnchor.UpperLeft;
        SetAnchorsAndOffset(body, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0, -60), new Vector2(0, 0)); 
        RectTransform rect = body.GetComponent<RectTransform>();
        rect.offsetMin = new Vector2(60, 150); 
        rect.offsetMax = new Vector2(-60, -200); 

        GameObject closeBtn = CreateButton("CloseRules", "KAPAT", 40, new Color(0.8f, 0.2f, 0.3f, 0.9f), Color.white);
        closeBtn.transform.SetParent(rulesPopup.transform, false);
        SetAnchorsAndOffset(closeBtn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(350, 90));
        AddButtonHoverEffect(closeBtn);
        closeBtn.GetComponent<Button>().onClick.AddListener(() => { rulesPopup.SetActive(false); });

        rulesPopup.SetActive(false); 
    }

    // ================================================================
    //  ANİMASYON & GENEL UI (Mevcut - değişmedi)
    // ================================================================

    private void AddButtonHoverEffect(GameObject btnObj)
    {
        Outline outline = btnObj.AddComponent<Outline>();
        outline.effectColor = new Color(0.2f, 0.8f, 1f, 0.5f);
        outline.effectDistance = new Vector2(4, -4);
    }

    private void CreateAnimatedTitle(string word, Vector2 centerOffset)
    {
        float letterSpacing = 95f;
        float totalWidth = (word.Length - 1) * letterSpacing;
        float startX = -totalWidth / 2f;

        animLetters.Clear();
        originalPositions.Clear();

        for (int i = 0; i < word.Length; i++)
        {
            float posX = startX + i * letterSpacing;
            string letter = word[i].ToString();

            GameObject letterObj = CreateTextObj(letter, 120, FontStyle.Bold, Color.white);
            RectTransform rectT = letterObj.GetComponent<RectTransform>();
            rectT.anchorMin = new Vector2(0.5f, 0.5f);
            rectT.anchorMax = new Vector2(0.5f, 0.5f);
            rectT.pivot = new Vector2(0.5f, 0.5f);
            
            Vector2 finalPos = new Vector2(posX, centerOffset.y);
            rectT.anchoredPosition = finalPos;
            rectT.sizeDelta = new Vector2(100, 150);

            float t = (float)i / (word.Length - 1);
            Color col = Color.Lerp(new Color(0.2f, 0.8f, 1f), new Color(0.8f, 0.2f, 1f), t); // Mavi-Mor Gradient
            
            letterObj.GetComponent<Text>().color = col;
            Shadow shadow = letterObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.8f);
            shadow.effectDistance = new Vector2(4, -4);

            Outline ol = letterObj.AddComponent<Outline>();
            ol.effectColor = col * 0.5f;
            ol.effectDistance = new Vector2(2, -2);

            animLetters.Add(rectT);
            originalPositions.Add(finalPos);
        }
    }
    private void CreateFloatingParticles()
    {
        GameObject pContainer = new GameObject("ParticlesContainer");
        pContainer.transform.SetParent(menuCanvasObj.transform, false);
        // Background görseli en arkada kalmalı (index 0). Container'ı index 1'e alıyoruz.
        pContainer.transform.SetSiblingIndex(1);

        for (int i = 0; i < 35; i++)
        {
            GameObject p = new GameObject("Particle_" + i);
            p.transform.SetParent(pContainer.transform, false);
            Image img = p.AddComponent<Image>();

            // Manyetik neon renklere uygun rastgele renk seçimi
            float r = UnityEngine.Random.Range(0f, 1f);
            if (r < 0.33f) img.color = new Color(0.2f, 0.8f, 1f, 0.5f); // Neon Mavi
            else if (r < 0.66f) img.color = new Color(0.8f, 0.2f, 1f, 0.5f); // Neon Mor
            else img.color = new Color(0.1f, 0.9f, 0.6f, 0.35f); // Turkuaz / Yeşil

            // Hafif parlama efekti için outline
            Outline ol = p.AddComponent<Outline>();
            ol.effectColor = new Color(img.color.r, img.color.g, img.color.b, 0.2f);
            ol.effectDistance = new Vector2(2, -2);

            RectTransform rt = p.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            
            float size = UnityEngine.Random.Range(6f, 18f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(UnityEngine.Random.Range(-540f, 540f), UnityEngine.Random.Range(-960f, 960f));
            
            bgParticles.Add(rt);
            bgParticleSpeeds.Add(new Vector2(UnityEngine.Random.Range(-40f, 40f), UnityEngine.Random.Range(-40f, 40f)));
            bgParticleRotSpeeds.Add(UnityEngine.Random.Range(-120f, 120f));
        }
    }

    private void Update()
    {
        if (menuCanvasObj == null || !menuCanvasObj.activeSelf) return;

        timeElapsed += Time.deltaTime * 2.5f;

        if (animLetters.Count > 0)
        {
            for (int i = 0; i < animLetters.Count; i++)
            {
                float wave = Mathf.Sin(timeElapsed + (i * 0.5f)) * 20f;
                animLetters[i].anchoredPosition = originalPositions[i] + new Vector2(0, wave);
            }
        }

        // Parçacıkları hareket ettir (Yavaş süzülme ve dönme)
        for (int i = 0; i < bgParticles.Count; i++)
        {
            if (bgParticles[i] == null) continue;

            RectTransform rt = bgParticles[i];
            rt.anchoredPosition += bgParticleSpeeds[i] * Time.deltaTime;
            rt.Rotate(0, 0, bgParticleRotSpeeds[i] * Time.deltaTime);

            Vector2 pos = rt.anchoredPosition;
            if (pos.x > 600f) pos.x = -600f;
            else if (pos.x < -600f) pos.x = 600f;

            if (pos.y > 1050f) pos.y = -1050f;
            else if (pos.y < -1050f) pos.y = 1050f;

            rt.anchoredPosition = pos;
        }
    }

    private Font GetMenuFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return font;
    }

    private GameObject CreateTextObj(string content, int fontSize, FontStyle style, Color color)
    {
        GameObject txtObj = new GameObject("TextObj");
        txtObj.transform.SetParent(menuCanvasObj.transform, false);
        Text txt = txtObj.AddComponent<Text>();
        txt.font = GetMenuFont();
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false; // Metinler tıklamayı engellemesin
        return txtObj;
    }

    private void SetAnchorsAndOffset(GameObject obj, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size = default)
    {
        RectTransform rectT = obj.GetComponent<RectTransform>();
        rectT.anchorMin = anchorMin;
        rectT.anchorMax = anchorMax;
        rectT.pivot = new Vector2(0.5f, 0.5f);
        rectT.anchoredPosition = pos;
        if (size != default)
        {
            rectT.sizeDelta = size;
        }
        else
        {
            // Eğer stretch (0 to 1) ise sizeDelta (0,0) olmalı, aksi takdirde taşma yapar
            if (anchorMin == Vector2.zero && anchorMax == Vector2.one)
                rectT.sizeDelta = Vector2.zero;
            else
                rectT.sizeDelta = new Vector2(800, 200);
        }
    }

    private GameObject CreateButton(string objName, string textContent, int fontSize, Color bgColor, Color textColor)
    {
        GameObject btnObj = new GameObject(objName);
        btnObj.transform.SetParent(menuCanvasObj.transform, false);
        
        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;
        Button btn = btnObj.AddComponent<Button>();
        
        GameObject txtObj = CreateTextObj(textContent, fontSize, FontStyle.Bold, textColor);
        txtObj.transform.SetParent(btnObj.transform, false);
        SetAnchorsAndOffset(txtObj, Vector2.zero, Vector2.one, Vector2.zero); 

        return btnObj;
    }

    private void ApplyGlassmorphism(GameObject panel)
    {
        Image img = panel.GetComponent<Image>();
        if (img == null) img = panel.AddComponent<Image>();
        img.color = new Color(0.05f, 0.05f, 0.08f, 0.85f); // Koyu saydam

        Outline ol = panel.AddComponent<Outline>();
        ol.effectColor = new Color(0.3f, 0.5f, 1f, 0.4f);
        ol.effectDistance = new Vector2(3, -3);
    }

    private IEnumerator SlidePopup(GameObject popup, bool show)
    {
        RectTransform rt = popup.GetComponent<RectTransform>();
        Vector2 hiddenPos = new Vector2(0, -2000);
        Vector2 visiblePos = Vector2.zero;

        if (show)
        {
            rt.anchoredPosition = hiddenPos;
            popup.SetActive(true);
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime * 3f;
                rt.anchoredPosition = Vector2.Lerp(hiddenPos, visiblePos, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
        }
        else
        {
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime * 3f;
                rt.anchoredPosition = Vector2.Lerp(visiblePos, hiddenPos, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            popup.SetActive(false);
        }
    }

    private ushort FindAvailablePort(ushort startPort = 7777)
    {
        for (ushort port = startPort; port < startPort + 100; port++)
        {
            try
            {
                using (var socket = new System.Net.Sockets.Socket(
                    System.Net.Sockets.AddressFamily.InterNetwork,
                    System.Net.Sockets.SocketType.Dgram,
                    System.Net.Sockets.ProtocolType.Udp))
                {
                    socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
                    return port;
                }
            }
            catch { }
        }
        return startPort;
    }
}
