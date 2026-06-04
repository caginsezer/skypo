using UnityEngine;
using Unity.Netcode;

public class PlacementController : MonoBehaviour
{
    private BoardSetup boardSetup;
    private Camera mainCamera;

    private Texture2D handCursorTex;
    private GameObject handCursorObj;

    private MagnetPiece draggedStone = null;
    private bool isDragging = false;
    private int draggingPlayerID = 0;
    private int draggingSlotIndex = -1;

    private const float PANEL_THRESHOLD = 3.6f; // Dikey eksen sınırı
    private const float PANEL_THRESHOLD_X = 2.8f; // Yatay eksen sınırı

    public void Initialize(BoardSetup board, Camera camera)
    {
        boardSetup = board;
        mainCamera = camera;

        try {
            string texPath = System.IO.Path.Combine(Application.dataPath, "Textures", "hand_cursor.png");
            if (System.IO.File.Exists(texPath))
            {
                byte[] fd = System.IO.File.ReadAllBytes(texPath);
                handCursorTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                handCursorTex.LoadImage(fd);
            }
        } catch (System.Exception e) {
            Debug.LogWarning("[PlacementController] Hand cursor load failed: " + e.Message);
        }
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;
        
        // NetworkManager kontrolü - bağlı değilse (henüz host/client başlamamışsa) çık
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

        int localPlayerID = 1;
        if (NetworkManager.Singleton.IsServer)
        {
            // Eğer bağlı başka bir istemci yoksa (tek cihazda test veya Hotseat oynanıyorsa),
            // o anki aktif oyuncu kimse onun taşlarını kontrol etmeye izin ver.
            if (NetworkManager.Singleton.ConnectedClientsList.Count <= 1)
            {
                localPlayerID = GameManager.Instance.currentPlayer.Value;
            }
            else
            {
                localPlayerID = 1; // Online oyunda Host her zaman 1. oyuncudur
            }
        }
        else
        {
            // İstemciler için ID eşleşmesi
            int clientId = (int)NetworkManager.Singleton.LocalClientId;
            if (GameManager.Instance.totalPlayers.Value == 2)
                localPlayerID = (clientId == 0) ? 1 : 3; // 2 kişilikte Host=P1, Client=P3
            else
                localPlayerID = clientId + 1;
        }

        if (GameManager.Instance.currentState.Value != GameManager.GameState.WaitingForPlacement || 
            GameManager.Instance.currentPlayer.Value != localPlayerID)
        {
            if (isDragging) CancelDrag();
            return;
        }

        HandleUnifiedInput(localPlayerID);
    }

    private void HandleUnifiedInput(int localPlayerID)
    {
        bool handledTouch = false;
        
        // Önce dokunmatik ekranı (Android/iOS) kontrol et
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            if (touches.Count > 0)
            {
                handledTouch = true;
                var touch = touches[0];
                Vector2 screenPos = touch.position.ReadValue();
                var phase = touch.phase.ReadValue();

                if (phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    TryStartDrag(screenPos, localPlayerID);
                }
                else if (phase == UnityEngine.InputSystem.TouchPhase.Moved || phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                {
                    if (isDragging) MoveDraggedStone(screenPos);
                }
                else if (phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    if (isDragging) TryDropStone(screenPos, localPlayerID);
                }
            }
        }

        // Eğer dokunmatik girdi yoksa (ör. PC'de mouse), Pointer fallback'i kullan
        if (!handledTouch && UnityEngine.InputSystem.Pointer.current != null)
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            Vector2 screenPos = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                TryStartDrag(screenPos, localPlayerID);
            }
            else if (pointer.press.isPressed && isDragging)
            {
                MoveDraggedStone(screenPos);
            }
            else if (!pointer.press.isPressed && isDragging)
            {
                TryDropStone(screenPos, localPlayerID);
            }
        }
        else if (!handledTouch && isDragging)
        {
            // Pointer null olduysa ama hala sürükleniyorsa (Android'de parmak çekildiğinde Pointer.current null olabilir)
            // Son bilinen pozisyonda taşı bırakmayı dene. Vector2.zero yolluyoruz ama TryDropStone zaten worldPos=infinity diyip taşı geri verecek veya son yere bırakacak.
            TryDropStone(new Vector2(Screen.width / 2f, Screen.height / 2f), localPlayerID);
            CancelDrag();
        }
    }

    private void TryStartDrag(Vector2 screenPos, int localPlayerID)
    {
        if (isDragging) CancelDrag();

        if (IsPointerOverUI())
            return;

        if (StoneReserveManager.Instance == null || !StoneReserveManager.Instance.HasStones(localPlayerID))
            return;

        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        GameObject hitStone = null;
        RaycastHit[] hits = Physics.RaycastAll(ray, 30f, Physics.AllLayers, QueryTriggerInteraction.Collide);
        float closestDist = float.MaxValue;

        string prefix = $"ReserveStone_P{localPlayerID}_";
        foreach (var hit in hits)
        {
            if (hit.collider.gameObject.name.StartsWith(prefix) && hit.distance < closestDist)
            {
                closestDist = hit.distance;
                hitStone = hit.collider.gameObject;
            }
        }

        Vector3 spawnPos = Vector3.zero;
        int slotIndex = -1;

        if (hitStone != null)
        {
            slotIndex = StoneReserveManager.Instance.GetStoneIndex(localPlayerID, hitStone);
            if (!StoneReserveManager.Instance.TryConsumeSpecificStone(localPlayerID, hitStone))
                return;
            spawnPos = new Vector3(hitStone.transform.position.x, 0.6f, hitStone.transform.position.z);
        }
        else
        {
            Vector3 worldPos = GetWorldPoint(screenPos);
            if (worldPos == Vector3.positiveInfinity) return;

            bool inPanel = false;
            if (localPlayerID == 1 && worldPos.z < -PANEL_THRESHOLD) inPanel = true;      // Alt (Mavi)
            else if (localPlayerID == 3 && worldPos.z > PANEL_THRESHOLD) inPanel = true;  // Üst (Kırmızı)
            else if (localPlayerID == 2 && worldPos.x < -PANEL_THRESHOLD_X) inPanel = true; // Sol (Yeşil)
            else if (localPlayerID == 4 && worldPos.x > PANEL_THRESHOLD_X) inPanel = true; // Sağ (Sarı)

            if (!inPanel) return;

            slotIndex = StoneReserveManager.Instance.GetTopStoneIndex(localPlayerID);
            StoneReserveManager.Instance.TryConsumeStone(localPlayerID);
            spawnPos = new Vector3(worldPos.x, 0.6f, worldPos.z);
        }

        draggedStone = MagnetPiece.CreatePreviewMagnet(spawnPos, localPlayerID);

        isDragging = true;
        draggingPlayerID = localPlayerID;
        draggingSlotIndex = slotIndex;

        AudioManager.Instance?.Play(AudioManager.SoundType.StonePick);
    }

    private void MoveDraggedStone(Vector2 screenPos)
    {
        if (draggedStone == null) { isDragging = false; return; }

        Vector3 worldPos = GetWorldPoint(screenPos);
        if (worldPos == Vector3.positiveInfinity) return;

        draggedStone.transform.position = new Vector3(worldPos.x, 0.6f, worldPos.z);

        bool inside = boardSetup.IsWithinBounds(worldPos);
        if (draggedStone.meshRenderer != null)
        {
            Color gl = inside ? GameManager.Instance.GetPlayerColor(draggingPlayerID) * 1.5f : Color.red * 0.5f;
            draggedStone.meshRenderer.material.SetColor("_EmissionColor", gl);
        }
    }

    private void TryDropStone(Vector2 screenPos, int localPlayerID)
    {
        if (draggedStone == null) { isDragging = false; return; }

        Vector3 worldPos = GetWorldPoint(screenPos);
        Vector3 dropPos = new Vector3(worldPos.x, 0.2f, worldPos.z);

        if (worldPos != Vector3.positiveInfinity && boardSetup.IsWithinBounds(dropPos))
        {
            // Başarılı. Görsel önizlemeyi sil, ServerRpc yolla!
            Destroy(draggedStone.gameObject);
            GameManager.Instance.TryPlaceStoneServerRpc(dropPos, localPlayerID, draggingSlotIndex);

            AudioManager.Instance?.Play(AudioManager.SoundType.StonePlaced);
        }
        else
        {
            // Başarısız, iade et
            Destroy(draggedStone.gameObject);
            StoneReserveManager.Instance?.ReturnStone(localPlayerID);
        }

        draggedStone = null;
        isDragging = false;
        draggingSlotIndex = -1;
    }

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

    private void CancelDrag()
    {
        if (handCursorObj != null) Destroy(handCursorObj);
        if (draggedStone != null)
        {
            Destroy(draggedStone.gameObject);
            if (draggingPlayerID > 0)
                StoneReserveManager.Instance?.ReturnStone(draggingPlayerID);
            draggedStone = null;
        }
        isDragging = false;
        draggingSlotIndex = -1;
    }

    public void ResetPreview()
    {
        CancelDrag();
    }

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
}
