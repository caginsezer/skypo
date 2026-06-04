using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Oyun Ayarları")]
    public int magnetsPerPlayer = 10;      // 2 kişilik oyun için 10
    public float attractionCheckDelay = 0.5f;
    public float clusterDistance = 0.77f;   // %30 azaltıldı (1.1 → 0.77)
    public float maxTurnTime = 10f;

    public enum GameState { MainMenu, WaitingForPlacement, CheckingAttraction, GameOver }
    public enum AbilityType { PassTurn, ExtraTime, Sabotage }
    
    public NetworkVariable<GameState> currentState = new NetworkVariable<GameState>(GameState.MainMenu);
    public NetworkVariable<int> currentPlayer = new NetworkVariable<int>(1);
    public NetworkVariable<int> totalPlayers = new NetworkVariable<int>(2);
    public NetworkVariable<float> currentTurnTime = new NetworkVariable<float>(10f);

    public NetworkList<int> playerRemainingMagnets;
    public NetworkList<int> playerScores;

    public List<MagnetPiece> placedMagnets = new List<MagnetPiece>();
    
    public System.Action<int> OnTurnChanged;
    public System.Action<int, int, int, int> OnMagnetsUpdated; 
    public System.Action<int, int, int, int> OnScoresUpdated;  
    public System.Action<string> OnStatusMessage;
    public System.Action<int> OnGameOver; 
    public System.Action<float> OnTimerUpdated; 

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            magnetsPerPlayer = 10; 
            maxTurnTime = 10f;
            playerRemainingMagnets = new NetworkList<int>();
            playerScores = new NetworkList<int>();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            playerRemainingMagnets.Clear();
            playerScores.Clear();
            for (int i = 0; i < 4; i++) {
                playerRemainingMagnets.Add(0);
                playerScores.Add(0);
            }
            
            // Host: Client bağlandığında ona oyun durumunu gönder
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        }
        
        // Client: Eğer oyun zaten başlamışsa (geç katılım), taşları ve board'u kur
        if (!IsServer && currentState.Value != GameState.MainMenu)
        {
            Debug.Log($"[GameManager] Geç katılım algılandı! Oyun durumu: {currentState.Value}, Oyuncu sayısı: {totalPlayers.Value}");
            SetupLocalGame(totalPlayers.Value);
        }
        
        playerRemainingMagnets.OnListChanged += (e) => TriggerMagnetsUpdated();
        playerScores.OnListChanged += (e) => TriggerScoresUpdated();
        currentPlayer.OnValueChanged += (prev, current) => {
            OnTurnChanged?.Invoke(current);
            OnStatusMessage?.Invoke($"Oyuncu {current}'in sirasi.");
        };
        currentTurnTime.OnValueChanged += (prev, current) => {
            // Client'lar için: sunucu localTimer'ı doğrudan resetliyor (SyncTimerClientRpc ile)
            // Bu callback sadece yedek olarak kalıyor
        };
    }
    
    private void OnClientConnected(ulong clientId)
    {
        // Sunucu kendisi olduğunda atlat (host)
        if (clientId == NetworkManager.Singleton.LocalClientId) return;
        
        // FİX: Seçilen moddaki oyuncu sayısı dolduğunda oyunu başlat (2, 3 veya 4)
        if (NetworkManager.Singleton.ConnectedClientsList.Count == totalPlayers.Value && currentState.Value == GameState.MainMenu)
        {
            Debug.Log($"[GameManager] Gerekli oyuncu sayısı ({totalPlayers.Value}) doldu! Oyun başlatılıyor...");
            StartGameFromMenu(totalPlayers.Value);
            return;
        }

        // Oyun zaten başlamışsa (geç katılım veya 3+ oyuncu), yeni client'a başlatma komutu gönder
        if (currentState.Value != GameState.MainMenu)
        {
            Debug.Log($"[GameManager] Yeni client bağlandı (ID: {clientId}), ona oyun durumunu gönderiyorum.");
            ClientRpcParams clientRpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { clientId }
                }
            };
            LateJoinSetupClientRpc(totalPlayers.Value, clientRpcParams);
        }
    }
    
    [ClientRpc]
    private void LateJoinSetupClientRpc(int playerCount, ClientRpcParams clientRpcParams = default)
    {
        Debug.Log($"[GameManager] LateJoinSetup: Client tarafında {playerCount} oyunculu oyun kuruluyor!");
        SetupLocalGame(playerCount);
    }
    
    private void SetupLocalGame(int playerCount)
    {
        var reserveMgr = FindAnyObjectByType<StoneReserveManager>();
        if (reserveMgr != null)
        {
            reserveMgr.ClearAll();
            reserveMgr.Initialize(magnetsPerPlayer, playerCount);
        }

        if (BoardSetup.Instance != null)
        {
            BoardSetup.Instance.CreateBoard(playerCount);
        }

        FindAnyObjectByType<UIManager>()?.ShowGameUI();
        AudioManager.Instance?.Play(AudioManager.SoundType.GameAmbiance);
        
        TriggerMagnetsUpdated();
        TriggerScoresUpdated();
        OnStatusMessage?.Invoke($"Oyuncu {currentPlayer.Value}'in sirasi.");
    }

    private void TriggerMagnetsUpdated()
    {
        int p1 = playerRemainingMagnets.Count > 0 ? playerRemainingMagnets[0] : 0;
        int p2 = playerRemainingMagnets.Count > 1 ? playerRemainingMagnets[1] : 0;
        int p3 = playerRemainingMagnets.Count > 2 ? playerRemainingMagnets[2] : 0;
        int p4 = playerRemainingMagnets.Count > 3 ? playerRemainingMagnets[3] : 0;
        OnMagnetsUpdated?.Invoke(p1, p2, p3, p4);
    }

    private void TriggerScoresUpdated()
    {
        int p1 = playerScores.Count > 0 ? playerScores[0] : 0;
        int p2 = playerScores.Count > 1 ? playerScores[1] : 0;
        int p3 = playerScores.Count > 2 ? playerScores[2] : 0;
        int p4 = playerScores.Count > 3 ? playerScores[3] : 0;
        OnScoresUpdated?.Invoke(p1, p2, p3, p4);
    }

    public void StartGameFromMenu(int playerCount)
    {
        if (!IsServer) return;
        
        // Oyuncu sayısına göre taş miktarını ayarla
        if (playerCount == 2) magnetsPerPlayer = 10;
        else if (playerCount == 3) magnetsPerPlayer = 7;
        else magnetsPerPlayer = 5;

        // FİX: Sunucu değişkenlerini ClientRpc'den ÖNCE senkron olarak ayarla ki race condition olmasın.
        foreach (var magnet in placedMagnets)
        {
            if (magnet != null && magnet.gameObject != null)
                magnet.GetComponent<NetworkObject>()?.Despawn();
        }
        placedMagnets.Clear();

        for (int i = 0; i < 4; i++)
        {
            if (playerCount == 2)
            {
                playerRemainingMagnets[i] = (i == 0 || i == 2) ? magnetsPerPlayer : 0;
            }
            else
            {
                playerRemainingMagnets[i] = (i < playerCount) ? magnetsPerPlayer : 0;
            }
            playerScores[i] = 0;
        }

        currentPlayer.Value = 1;
        currentTurnTime.Value = maxTurnTime;
        totalPlayers.Value = playerCount;
        currentState.Value = GameState.WaitingForPlacement;

        StartNewGameClientRpc(playerCount, magnetsPerPlayer);
    }

    [ClientRpc]
    private void StartNewGameClientRpc(int playerCount, int magnetsCount)
    {
        magnetsPerPlayer = magnetsCount;

        var reserveMgr = FindAnyObjectByType<StoneReserveManager>();
        if (reserveMgr != null)
        {
            reserveMgr.ClearAll();
            reserveMgr.Initialize(magnetsPerPlayer, playerCount);
        }

        if (BoardSetup.Instance != null)
        {
            BoardSetup.Instance.CreateBoard(playerCount);
        }

        FindAnyObjectByType<UIManager>()?.ShowGameUI();
        AudioManager.Instance?.Play(AudioManager.SoundType.GameAmbiance);
        
        // FİX: Oyun başladığında tüm ekranlarda ana menüyü gizle
        GameObject menuCanvas = GameObject.Find("MainMenuCanvas");
        if (menuCanvas != null) menuCanvas.SetActive(false);

        TriggerMagnetsUpdated();
        TriggerScoresUpdated();
        OnStatusMessage?.Invoke("Oyun Başladı! Oyuncu 1'in sırası.");
    }

    public float localTimer = 10f;

    private void Update()
    {
        if (currentState.Value == GameState.WaitingForPlacement)
        {
            // Tüm oyuncular sayacı yerel olarak düşürür, ağ trafiği oluşmaz.
            localTimer -= Time.deltaTime;
            
            if (IsServer && localTimer <= 0)
            {
                localTimer = 0;
                SwitchTurn();
            }

            float normalizedTime = Mathf.Clamp01(localTimer / maxTurnTime);
            OnTimerUpdated?.Invoke(normalizedTime);
        }
    }

    [ClientRpc]
    private void UpdateTimerClientRpc(float normalizedTime)
    {
        // ARTIK KULLANILMIYOR
    }

    [ServerRpc(RequireOwnership = false)]
    public void TryPlaceStoneServerRpc(Vector3 dropPos, int playerID, int slotIndex = -1)
    {
        if (currentState.Value != GameState.WaitingForPlacement) return;
        if (currentPlayer.Value != playerID) return;

        GameObject prefab = Resources.Load<GameObject>("MagnetPiecePrefab");
        if (prefab != null)
        {
            GameObject obj = Instantiate(prefab, dropPos, Quaternion.identity);
            MagnetPiece magnet = obj.GetComponent<MagnetPiece>();
            
            // SPAWN FIRST!
            obj.GetComponent<NetworkObject>().Spawn();
            
            // THEN ASSIGN NETWORK VARIABLES!
            magnet.ownerPlayer.Value = playerID;

            OnMagnetPlaced(magnet, slotIndex);
        }
    }

    private MagnetPiece lastPlacedMagnet;

    public void OnMagnetPlaced(MagnetPiece magnet, int slotIndex = -1)
    {
        if (!IsServer) return;
        if (currentState.Value != GameState.WaitingForPlacement) return;

        lastPlacedMagnet = magnet;
        magnet.ownerPlayer.Value = currentPlayer.Value;
        magnet.isPlaced.Value = true;
        placedMagnets.Add(magnet);

        int pIndex = currentPlayer.Value - 1;
        if (pIndex >= 0 && pIndex < playerRemainingMagnets.Count)
        {
            playerRemainingMagnets[pIndex] = playerRemainingMagnets[pIndex] - 1;
        }

        // TÜM CLIENT'LARA taş tüketme bildirimi gönder (görsel senkronizasyon)
        ConsumeStoneClientRpc(currentPlayer.Value, slotIndex);

        currentState.Value = GameState.CheckingAttraction;
        StartCoroutine(CheckAttractionsAfterDelay());
    }

    [ClientRpc]
    private void ConsumeStoneClientRpc(int playerID, int slotIndex)
    {
        // Taşı koyan oyuncu zaten yerel olarak tüketmiş, tekrar silme
        // Diğer tüm clientlar (Host dahil) taşı tüketsin
        int localPlayerID;
        if (NetworkManager.Singleton.IsServer)
        {
            if (NetworkManager.Singleton.ConnectedClientsList.Count <= 1)
                localPlayerID = currentPlayer.Value;
            else
                localPlayerID = 1; // Host = Oyuncu 1
        }
        else
        {
            int clientId = (int)NetworkManager.Singleton.LocalClientId;
            if (totalPlayers.Value == 2)
                localPlayerID = (clientId == 0) ? 1 : 3;
            else
                localPlayerID = clientId + 1;
        }
        
        // Bu taşı koyan oyuncuysak, zaten yerel olarak tükettik, atla
        if (localPlayerID == playerID) return;
        
        var reserveMgr = FindAnyObjectByType<StoneReserveManager>();
        if (reserveMgr != null)
        {
            if (slotIndex != -1)
                reserveMgr.TryConsumeStoneAt(playerID, slotIndex);
            else
                reserveMgr.TryConsumeStone(playerID);
        }
    }

    private IEnumerator CheckAttractionsAfterDelay()
    {
        yield return new WaitForSeconds(attractionCheckDelay);

        List<MagnetPiece> clusteredMagnets = FindClusteredMagnets();
        int pIndex = currentPlayer.Value - 1;

        if (clusteredMagnets.Count > 0)
        {
            int penaltyCount = clusteredMagnets.Count;
            int penaltyScore = penaltyCount * 20; // 50'den 20'ye düşürüldü
            
            playerScores[pIndex] = Mathf.Max(0, playerScores[pIndex] - penaltyScore);

            PlaySoundClientRpc(AudioManager.SoundType.Penalty);

            foreach (var magnet in clusteredMagnets)
            {
                placedMagnets.Remove(magnet);
                magnet.GetComponent<NetworkObject>()?.Despawn();
                ReturnStoneClientRpc(currentPlayer.Value);
            }

            playerRemainingMagnets[pIndex] += penaltyCount;
        }
        else
        {
            int baseScore = 50;   // 25'ten 50'ye çıkarıldı
            int timeBonus = Mathf.FloorToInt((currentTurnTime.Value / maxTurnTime) * 50); // 25'ten 50'ye çıkarıldı

            // Proximity Bonus (Yakınlık Puanı)
            int proximityBonus = 0;
            if (lastPlacedMagnet != null && placedMagnets.Count > 1)
            {
                float minDistance = float.MaxValue;
                foreach (var m in placedMagnets)
                {
                    if (m == lastPlacedMagnet || m == null) continue;
                    float d = Vector3.Distance(lastPlacedMagnet.transform.position, m.transform.position);
                    if (d < minDistance) minDistance = d;
                }

                // Puanlar çok daha yüksek!
                if (minDistance < 1.0f) proximityBonus = 250;
                else if (minDistance < 1.4f) proximityBonus = 125;
                else if (minDistance < 1.8f) proximityBonus = 50;
            }

            int earnedScore = baseScore + timeBonus + proximityBonus;

            playerScores[pIndex] += earnedScore;
            TriggerScoresUpdated();
        }

        if (CheckWinCondition())
        {
            yield break;
        }

        SwitchTurn();
    }

    [ClientRpc]
    private void ReturnStoneClientRpc(int player)
    {
        StoneReserveManager.Instance?.ReturnStone(player);
    }

    [ClientRpc]
    private void PlaySoundClientRpc(AudioManager.SoundType sound)
    {
        AudioManager.Instance?.Play(sound);
    }

    private List<MagnetPiece> FindClusteredMagnets()
    {
        HashSet<MagnetPiece> clustered = new HashSet<MagnetPiece>();
        for (int i = 0; i < placedMagnets.Count; i++)
        {
            for (int j = i + 1; j < placedMagnets.Count; j++)
            {
                if (placedMagnets[i] == null || placedMagnets[j] == null) continue;

                float distance = Vector3.Distance(
                    placedMagnets[i].transform.position,
                    placedMagnets[j].transform.position
                );

                if (distance < clusterDistance)
                {
                    clustered.Add(placedMagnets[i]);
                    clustered.Add(placedMagnets[j]);
                }
            }
        }
        return new List<MagnetPiece>(clustered);
    }

    private bool CheckWinCondition()
    {
        // FİX: Oyun başlamadıysa veya hiç taş konmadıysa kontrol etme!
        // Bu, başlangıçta playerRemainingMagnets=[0,0,0,0] iken tetiklenmeyi önler.
        if (currentState.Value == GameState.MainMenu) return false;
        if (placedMagnets.Count == 0) return false;
        
        for (int i = 0; i < 4; i++)
        {
            bool isActivePlayer = (totalPlayers.Value == 2) ? (i == 0 || i == 2) : (i < totalPlayers.Value);
            if (!isActivePlayer) continue;

            if (playerRemainingMagnets[i] <= 0)
            {
                currentState.Value = GameState.GameOver;
                playerScores[i] += 1000;
                TriggerScoresUpdated();
                GameOverClientRpc(i + 1);
                return true;
            }
        }
        return false;
    }

    [ClientRpc]
    private void GameOverClientRpc(int winnerPlayer)
    {
        OnStatusMessage?.Invoke($"Oyuncu {winnerPlayer} Kazandi!");
        OnGameOver?.Invoke(winnerPlayer);
        AudioManager.Instance?.Play(AudioManager.SoundType.Win);
    }

    private void SwitchTurn()
    {
        if (!IsServer) return;
        
        if (totalPlayers.Value == 2)
        {
            // 2 kişilikte P1 (Alt) vs P3 (Üst)
            currentPlayer.Value = (currentPlayer.Value == 1) ? 3 : 1;
        }
        else
        {
            int next = currentPlayer.Value + 1;
            if (next > totalPlayers.Value) next = 1;
            currentPlayer.Value = next;
        }
        currentState.Value = GameState.WaitingForPlacement;
        currentTurnTime.Value = maxTurnTime;
        
        // DOĞRUDAN localTimer'ı resetle - ağ callback'ine bağlı KALMA!
        // Callback gecikmeli çalışır ve Update() localTimer<=0 görüp SwitchTurn'ü tekrar çağırır
        localTimer = maxTurnTime;

        // Client'ların localTimer'ını da hemen senkronize et
        SyncTimerClientRpc(maxTurnTime);
        PlaySoundClientRpc(AudioManager.SoundType.TurnChange);
    }

    [ClientRpc]
    private void SyncTimerClientRpc(float time)
    {
        localTimer = time;
    }

    public void UndoLastMove() { } // Devre Dışı

    public Color GetPlayerColor(int player)
    {
        switch(player)
        {
            case 1: return new Color(0.1f, 0.85f, 1f, 1f);  // Mavi (Alt)
            case 2: return new Color(0.2f, 1f, 0.2f, 1f);   // Yeşil (Sol)
            case 3: return new Color(1f, 0.1f, 0.1f, 1f);   // Kırmızı (Üst)
            case 4: return new Color(1f, 0.8f, 0.1f, 1f);   // Sarı (Sağ)
            default: return Color.white;
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void TryUseAbilityServerRpc(int playerID, AbilityType ability, ServerRpcParams rpcParams = default)
    {
        if (!IsServer || currentState.Value != GameState.WaitingForPlacement) return;
        if (currentPlayer.Value != playerID) return;

        int pIndex = playerID - 1;
        int currentScore = playerScores[pIndex];

        if (ability == AbilityType.PassTurn && currentScore >= 300)
        {
            playerScores[pIndex] -= 300;
            TriggerScoresUpdated();
            OnStatusMessageClientRpc($"Oyuncu {playerID} Pas Gecti!");
            SwitchTurn();
        }
        else if (ability == AbilityType.ExtraTime && currentScore >= 200)
        {
            playerScores[pIndex] -= 200;
            float newTime = localTimer + 15f;
            currentTurnTime.Value = newTime;
            localTimer = newTime; // Doğrudan resetle
            SyncTimerClientRpc(newTime); // Client'ları senkronize et
            TriggerScoresUpdated();
            OnStatusMessageClientRpc($"Oyuncu {playerID} +15 Saniye Aldi!");
        }
        else if (ability == AbilityType.Sabotage && currentScore >= 800)
        {
            playerScores[pIndex] -= 800;
            TriggerScoresUpdated();

            // Kendi disinda rastgele bir aktif oyuncu bul
            List<int> validTargets = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                bool isActivePlayer = (totalPlayers.Value == 2) ? (i == 0 || i == 2) : (i < totalPlayers.Value);
                if (isActivePlayer && i != pIndex) validTargets.Add(i);
            }

            if (validTargets.Count > 0)
            {
                int targetIndex = validTargets[UnityEngine.Random.Range(0, validTargets.Count)];
                playerRemainingMagnets[targetIndex]++;
                TriggerMagnetsUpdated();
                ReturnStoneClientRpc(targetIndex + 1);
                OnStatusMessageClientRpc($"Oyuncu {playerID}, Oyuncu {targetIndex + 1}'i Sabote Etti!");
            }
        }
    }

    [ClientRpc]
    private void OnStatusMessageClientRpc(string msg)
    {
        OnStatusMessage?.Invoke(msg);
    }
}
