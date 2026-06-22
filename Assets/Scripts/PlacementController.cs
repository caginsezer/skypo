using UnityEngine;
using Unity.Netcode;

public class PlacementController : MonoBehaviour
{
    private BoardSetup boardSetup;
    private Camera mainCamera;

    public void Initialize(BoardSetup board, Camera camera)
    {
        boardSetup = board;
        mainCamera = camera;
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;
        
        // NetworkManager kontrolü - bağlı değilse (henüz host/client başlamamışsa) çık
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

        int localPlayerID = GetLocalPlayerID();

        if (GameManager.Instance.currentState.Value != GameManager.GameState.WaitingForPlacement || 
            GameManager.Instance.currentPlayer.Value != localPlayerID)
        {
            return;
        }

        HandleTapInput(localPlayerID);
    }

    /// <summary>
    /// Yerel oyuncunun ID'sini belirler (Host/Client/Offline durumlarına göre)
    /// </summary>
    private int GetLocalPlayerID()
    {
        if (NetworkManager.Singleton.IsServer)
        {
            // Eğer bağlı başka bir istemci yoksa (tek cihazda test veya Hotseat oynanıyorsa),
            // o anki aktif oyuncu kimse onun taşlarını kontrol etmeye izin ver.
            if (NetworkManager.Singleton.ConnectedClientsList.Count <= 1)
            {
                return GameManager.Instance.currentPlayer.Value;
            }
            else
            {
                return 1; // Online oyunda Host her zaman 1. oyuncudur
            }
        }
        else
        {
            // İstemciler için ID eşleşmesi
            int clientId = (int)NetworkManager.Singleton.LocalClientId;
            if (GameManager.Instance.totalPlayers.Value == 2)
                return (clientId == 0) ? 1 : 3; // 2 kişilikte Host=P1, Client=P3
            else
                return clientId + 1;
        }
    }

    /// <summary>
    /// Dokunma/tıklama girişini kontrol eder (Touch + Mouse desteği)
    /// </summary>
    private void HandleTapInput(int localPlayerID)
    {
        bool tapped = false;
        Vector2 screenPos = Vector2.zero;

        // Önce dokunmatik ekranı (Android/iOS) kontrol et
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            if (touches.Count > 0)
            {
                var touch = touches[0];
                var phase = touch.phase.ReadValue();

                if (phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    screenPos = touch.position.ReadValue();
                    tapped = true;
                }
            }
        }

        // Eğer dokunmatik girdi yoksa (PC'de mouse), Pointer fallback'i kullan
        if (!tapped && UnityEngine.InputSystem.Pointer.current != null)
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer.press.wasPressedThisFrame)
            {
                screenPos = pointer.position.ReadValue();
                tapped = true;
            }
        }

        if (!tapped) return;

        // UI üzerine tıklandıysa taş koyma
        if (IsPointerOverUI()) return;

        TryPlaceAtTap(screenPos, localPlayerID);
    }

    /// <summary>
    /// Dokunulan/tıklanan noktaya taş yerleştirir
    /// </summary>
    private void TryPlaceAtTap(Vector2 screenPos, int localPlayerID)
    {
        // Oyuncunun taşı var mı kontrol et
        if (StoneReserveManager.Instance == null || !StoneReserveManager.Instance.HasStones(localPlayerID))
            return;

        // Ekran pozisyonunu dünya pozisyonuna çevir
        Vector3 worldPos = GetWorldPoint(screenPos);
        if (worldPos == Vector3.positiveInfinity) return;

        Vector3 dropPos = new Vector3(worldPos.x, 0.2f, worldPos.z);

        // Tahta sınırları içinde mi kontrol et
        if (!boardSetup.IsWithinBounds(dropPos)) return;

        // Rezervden taş al
        int slotIndex = StoneReserveManager.Instance.GetTopStoneIndex(localPlayerID);
        if (!StoneReserveManager.Instance.TryConsumeStone(localPlayerID)) return;

        // Taşı ServerRpc ile yerleştir
        GameManager.Instance.TryPlaceStoneServerRpc(dropPos, localPlayerID, slotIndex);
        AudioManager.Instance?.Play(AudioManager.SoundType.StonePlaced);
    }

    /// <summary>
    /// Ekran koordinatını dünya koordinatına çevirir (Y=0.2 düzleminde)
    /// </summary>
    private Vector3 GetWorldPoint(Vector2 screenPos)
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return Vector3.positiveInfinity;

        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        Plane plane = new Plane(Vector3.up, new Vector3(0, 0.2f, 0));
        if (plane.Raycast(ray, out float enter))
            return ray.GetPoint(enter);

        return Vector3.positiveInfinity;
    }

    /// <summary>
    /// Dokunma/tıklama noktası UI elemanının üstünde mi kontrol eder
    /// </summary>
    private bool IsPointerOverUI()
    {
        if (UnityEngine.EventSystems.EventSystem.current == null) return false;

        if (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.touches.Count > 0)
        {
            foreach (var touch in UnityEngine.InputSystem.Touchscreen.current.touches)
            {
                if (touch.press.isPressed)
                {
                    if (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(touch.touchId.ReadValue()))
                        return true;
                }
            }
            return false;
        }

        return UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
    }

    // Uyumluluk için boş bırakıldı (başka dosyalardan çağrılma ihtimaline karşı)
    public void ResetPreview() { }
}
