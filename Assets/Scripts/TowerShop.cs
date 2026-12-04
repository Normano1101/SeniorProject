using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class TowerShop : MonoBehaviour
{
    [SerializeField] private TowerManager towerManager;
    [SerializeField] private PathManager pathManager;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private PlayerHealth playerHealth;

    // Tower tooltip system
    [SerializeField] private TowerTooltip towerTooltip;

    // NEW: Tower placement marker system.
    // Shows the tile where the selected tower will be placed.
    [SerializeField] private SpriteRenderer placementMarker;

    // NEW: Green marker for valid placement.
    [SerializeField]
    private Color validPlacementColor =
        new Color(0f, 1f, 0f, 0.4f);

    // NEW: Red marker for invalid placement.
    [SerializeField]
    private Color invalidPlacementColor =
        new Color(1f, 0f, 0f, 0.4f);

    // NEW: Pixel-art sidebar sprites.
    [Header("Pixel Art Sidebar")]
    [SerializeField] private Sprite sidebarBackground;
    [SerializeField] private Sprite sectionBanner;
    [SerializeField] private Sprite infoPanel;

    // NEW: Tower button appearance for each state.
    [Header("Tower Button Sprites")]
    [SerializeField] private Sprite towerButtonNormal;
    [SerializeField] private Sprite towerButtonHover;
    [SerializeField] private Sprite towerButtonSelected;
    [SerializeField] private Sprite towerButtonDisabled;

    // NEW: Sidebar icons.
    [Header("Sidebar Icons")]
    [SerializeField] private Sprite coinIcon;
    [SerializeField] private Sprite healthBarSprite;
    [SerializeField] private Sprite checkIcon;
    [SerializeField] private Sprite cancelIcon;
    [SerializeField] private Sprite lockIcon;

    private const float PanelMargin = 12f;
    private const float CameraGap = 12f;
    private const float PanelHeight = 454f;

    private TowerKind? selectedKind;
    private TowerKind? hoveredTower;

    private string message =
        "Choose a tower, then click an open tile to place it.";

    private Camera gameplayCamera;
    private Rect originalCameraRect;
    private float originalOrthographicSize;
    private int lastScreenWidth;
    // NEW: Refresh the viewport when either screen dimension changes.
    private int lastScreenHeight;

    private void Awake()
    {
        if (towerManager == null)
        {
            towerManager = FindAnyObjectByType<TowerManager>();
        }

        if (pathManager == null)
        {
            pathManager = FindAnyObjectByType<PathManager>();
        }

        if (waveManager == null)
        {
            waveManager = FindAnyObjectByType<WaveManager>();
        }

        if (playerHealth == null)
        {
            playerHealth = FindAnyObjectByType<PlayerHealth>();
        }

        if (towerTooltip == null)
        {
            towerTooltip = FindAnyObjectByType<TowerTooltip>();
        }

        gameplayCamera = Camera.main;

        if (gameplayCamera != null)
        {
            originalCameraRect = gameplayCamera.rect;
            originalOrthographicSize =
                gameplayCamera.orthographicSize;

            UpdateCameraViewport();
        }

        // NEW: Hide the placement marker when the game starts.
        // The marker only appears when a tower is selected.
        if (placementMarker != null)
        {
            placementMarker.enabled = false;
        }
    }

    private void Update()
    {
        if (gameplayCamera != null &&
            (lastScreenWidth != Screen.width || lastScreenHeight != Screen.height))
        {
            UpdateCameraViewport();
        }

        if (selectedKind.HasValue &&
            Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            selectedKind = null;
            message = "Placement cancelled.";
        }

        // NEW: Update the placement marker every frame
        // so it follows the player's mouse.
        UpdatePlacementMarker();
    }

    private void OnGUI()
    {
        if (Time.timeScale <= 0f ||
            (playerHealth != null &&
             playerHealth.currentHealth <= 0))
        {
            HideTowerTooltip();
            return;
        }

        // NEW: Scale the layout to fill the available screen height.
        // NEW: Keep content inside the wooden frame with proportional padding.
        float uiScale = GetUIScale();

        Rect panelRect = GetPanelRect();

        // NEW: Wooden sidebar and title banner.
        if (sidebarBackground != null)
            DrawSidebarFrame(panelRect, sidebarBackground);
        else
            GUI.Box(panelRect, GUIContent.none);

        Rect bannerRect = new Rect(panelRect.x + panelRect.width * 0.13f,
            panelRect.y + 5f * uiScale, panelRect.width * 0.74f,
            26f * uiScale);
        // NEW V4: Fit the title text to the actual visible banner, not its outer layout box.
        Rect visibleBanner = FitSpriteRect(bannerRect, sectionBanner);
        DrawUISprite(visibleBanner, sectionBanner);
        Rect titleRect = new Rect(visibleBanner.x + visibleBanner.width * 0.15f,
            visibleBanner.y + visibleBanner.height * 0.18f,
            visibleBanner.width * 0.70f, visibleBanner.height * 0.64f);
        GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.fontSize = GetFontSize(14f, uiScale);
        titleStyle.normal.textColor = new Color(1f, 0.95f, 0.84f);
        titleStyle.padding = new RectOffset(0, 0, 0, 0);
        DrawBoldLabel(titleRect, "TOWER DEFENSE", titleStyle);

        int currency = CurrencyManager.Instance != null
            ? CurrencyManager.Instance.CurrentCurrency
            : 0;

        int health = playerHealth != null
            ? playerHealth.currentHealth
            : 0;

        int maxHealth = playerHealth != null
            ? playerHealth.maxHealth
            : 0;

        int wave = waveManager != null
            ? waveManager.currentWave
            : 1;

        // NEW: Coin icon beside the currency amount.
        DrawUISprite(new Rect(panelRect.x + panelRect.width * 0.13f,
            panelRect.y + 31f * uiScale, Mathf.Min(30f, 20f * uiScale),
            Mathf.Min(30f, 20f * uiScale)), coinIcon);
        DrawBoldLabel(new Rect(panelRect.x + panelRect.width * 0.13f + 32f,
            panelRect.y + 31f * uiScale, panelRect.width * 0.74f - 32f,
            22f * uiScale), "$ " + currency);

        // NEW: Draw only the remaining portion of the health sprite.
        Rect healthRect = new Rect(panelRect.x + panelRect.width * 0.13f,
            panelRect.y + 73f * uiScale, panelRect.width * 0.74f,
            9f * uiScale);
        if (healthBarSprite != null)
        {
            healthRect = FitSpriteRect(healthRect, healthBarSprite);
            GUI.DrawTexture(healthRect, Texture2D.blackTexture);
            DrawUISprite(healthRect, healthBarSprite,
                maxHealth > 0 ? Mathf.Clamp01((float)health / maxHealth) : 0f);
        }

        DrawBoldLabel(
            new Rect(
                panelRect.x + panelRect.width * 0.13f,
                panelRect.y + 54f * uiScale,
                panelRect.width * 0.74f,
                22f * uiScale
            ),
            "Base " + health + "/" + maxHealth
        );

        DrawBoldLabel(
            new Rect(
                panelRect.x + panelRect.width * 0.13f,
                panelRect.y + 83f * uiScale,
                panelRect.width * 0.74f,
                22f * uiScale
            ),
            "Wave " + wave
        );

        // Draw all three tower buttons.
        DrawTowerButton(
            TowerKind.Dart,
            "tower1",
            "$100 | Balanced",
            106f,
            uiScale,
            currency
        );

        DrawTowerButton(
            TowerKind.Rapid,
            "tower2",
            "$160 | Fast",
            174f,
            uiScale,
            currency
        );

        DrawTowerButton(
            TowerKind.Cannon,
            "tower3",
            "$220 | Splash",
            242f,
            uiScale,
            currency
        );

        if (waveManager != null && waveManager.IsIntermission)
        {
            int seconds = Mathf.CeilToInt(
                waveManager.IntermissionRemaining
            );

            DrawBoldLabel(
                new Rect(
                    panelRect.x + panelRect.width * 0.13f,
                    panelRect.y + 312f * uiScale,
                    panelRect.width * 0.74f,
                    22f * uiScale
                ),
                "Next wave in " + seconds + "s"
            );

            // NEW: Match the early-wave button to the pixel-art shop.
            Rect earlyRect = new Rect(panelRect.x + panelRect.width * 0.13f,
                panelRect.y + 336f * uiScale, panelRect.width * 0.74f,
                30f * uiScale);
            Sprite earlySprite = earlyRect.Contains(Event.current.mousePosition)
                && towerButtonHover != null ? towerButtonHover : towerButtonNormal;
            DrawUISprite(earlyRect, earlySprite);
            GUIStyle earlyStyle = new GUIStyle(earlySprite != null
                ? GUI.skin.label : GUI.skin.button);
            earlyStyle.alignment = TextAnchor.MiddleCenter;
            earlyStyle.fontSize = GetFontSize(12f, uiScale);
            earlyStyle.fontStyle = FontStyle.Bold;
            earlyStyle.normal.textColor = Color.white;
            if (GUI.Button(earlyRect, "Start next wave early (+$20)", earlyStyle))
            {
                // Check before calling: starting the wave ends the intermission.
                bool bonus = waveManager.EarlyStartEligible;
                waveManager.StartNextWaveEarly();

                message = bonus
                    ? "Early start bonus earned."
                    : "Wave started early (too late for bonus).";
            }
        }
        else if (waveManager != null)
        {
            DrawBoldLabel(
                new Rect(
                    panelRect.x + panelRect.width * 0.13f,
                    panelRect.y + 312f * uiScale,
                    panelRect.width * 0.74f,
                    22f * uiScale
                ),
                waveManager.IsSpawning
                    ? "Enemies remaining: " +
                      waveManager.enemiesRemaining
                    : "Preparing the next wave..."
            );
        }

        // NEW: Parchment instruction panel and readable text.
        DrawUISprite(new Rect(panelRect.x + panelRect.width * 0.10f,
            panelRect.y + 370f * uiScale, panelRect.width * 0.80f,
            68f * uiScale), infoPanel);
        GUIStyle messageStyle = new GUIStyle(GUI.skin.label);
        messageStyle.wordWrap = true;
        messageStyle.alignment = TextAnchor.MiddleLeft;
        messageStyle.clipping = TextClipping.Clip;
        messageStyle.normal.textColor = infoPanel != null
            ? new Color(0.25f, 0.15f, 0.10f) : Color.white;
        messageStyle.fontSize = GetFontSize(13f, uiScale);
        messageStyle.fontStyle = FontStyle.Bold;
        // NEW V6: Reserve space for a square cancel icon without overlapping text.
        float cancelSize = Mathf.Min(24f * uiScale, panelRect.width * 0.12f);
        bool showCancel = selectedKind.HasValue && cancelIcon != null;
        DrawBoldLabel(new Rect(panelRect.x + panelRect.width * 0.17f,
            panelRect.y + 382f * uiScale, panelRect.width * 0.66f - (showCancel ? cancelSize + 8f : 0f),
            44f * uiScale), message, messageStyle);

        // NEW: Cancel button for the selected tower.
        if (selectedKind.HasValue && cancelIcon != null)
        {
            // NEW V6: Use the same size on both axes and center vertically.
            Rect cancelRect = new Rect(panelRect.xMax - panelRect.width * 0.17f - cancelSize,
                panelRect.y + 404f * uiScale - cancelSize * 0.5f, cancelSize, cancelSize);
            DrawUISprite(cancelRect, cancelIcon);
            if (GUI.Button(cancelRect, GUIContent.none, GUIStyle.none))
            {
                selectedKind = null;
                message = "Placement cancelled.";
            }
        }

        Event currentEvent = Event.current;

        if (currentEvent.type == EventType.MouseDown &&
            currentEvent.button == 1)
        {
            selectedKind = null;
            message = "Placement cancelled.";
            currentEvent.Use();
        }
        else if (
            currentEvent.type == EventType.MouseDown &&
            currentEvent.button == 0 &&
            selectedKind.HasValue &&
            !panelRect.Contains(currentEvent.mousePosition) &&
            !IsPointerOverUi()
        )
        {
            PlaceSelectedTower(currentEvent.mousePosition);
            currentEvent.Use();
        }

        // Update tooltip after drawing the shop.
        if (currentEvent.type == EventType.Repaint)
        {
            UpdateTowerTooltip(uiScale);
        }
    }

    private void DrawTowerButton(
        TowerKind kind,
        string name,
        string details,
        float y,
        float uiScale,
        int currency)
    {
        Rect panelRect = GetPanelRect();

        Rect buttonRect = new Rect(
            panelRect.x + panelRect.width * 0.10f,
            panelRect.y + y * uiScale,
            panelRect.width * 0.80f,
            54f * uiScale
        );

        // NEW: Choose the button sprite based on its current state.
        bool canAfford = currency >= Tower.GetCost(kind) &&
            Time.timeScale > 0f;
        bool isHovered = buttonRect.Contains(Event.current.mousePosition);
        Sprite buttonSprite = towerButtonNormal;
        if (!canAfford && towerButtonDisabled != null)
            buttonSprite = towerButtonDisabled;
        else if (selectedKind == kind && towerButtonSelected != null)
            buttonSprite = towerButtonSelected;
        else if (isHovered && towerButtonHover != null)
            buttonSprite = towerButtonHover;

        DrawUISprite(buttonRect, buttonSprite);
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && canAfford;
        bool clicked = GUI.Button(buttonRect, GUIContent.none,
            buttonSprite != null ? GUIStyle.none : GUI.skin.button);
        GUI.enabled = previousEnabled;

        // NEW: Show a lock or check icon in the top-right corner.
        Sprite statusIcon = !canAfford ? lockIcon :
            (selectedKind == kind ? checkIcon : null);
        DrawUISprite(new Rect(buttonRect.xMax - buttonRect.width * 0.12f - 18f,
            buttonRect.y + 5f * uiScale, 18f, 18f), statusIcon);

        DrawTowerPreview(
            kind,
            new Rect(
                buttonRect.x + buttonRect.width * 0.08f,
                buttonRect.y + 4f * uiScale,
                buttonRect.width * 0.24f,
                46f * uiScale
            )
        );

        DrawBoldLabel(
            new Rect(
                buttonRect.x + buttonRect.width * 0.36f,
                buttonRect.y + 6f * uiScale,
                buttonRect.width * 0.48f,
                22f * uiScale
            ),
            name
        );

        DrawBoldLabel(
            new Rect(
                buttonRect.x + buttonRect.width * 0.36f,
                buttonRect.y + 27f * uiScale,
                buttonRect.width * 0.56f,
                22f * uiScale
            ),
            details
        );

        if (clicked)
        {
            selectedKind = kind;

            message =
                "Click an open tile to place. " +
                "Esc or right-click cancels.";
        }
    }

    // NEW: Draw an individual sprite from the sliced sprite sheet.
    // The optional fraction clips the sprite from right to left.
    // NEW: Fit a sprite inside a rectangle without changing its aspect ratio.
    private static Rect FitSpriteRect(Rect rect, Sprite sprite)
    {
        if (sprite == null) return rect;
        float scale = Mathf.Min(rect.width / sprite.rect.width,
            rect.height / sprite.rect.height);
        float w = sprite.rect.width * scale;
        float h = sprite.rect.height * scale;
        return new Rect(rect.center.x - w / 2f, rect.center.y - h / 2f, w, h);
    }

    // NEW V4: Nine-slice the wooden frame so the metal corners stay square
    // instead of stretching vertically with the full-height sidebar.
    private static void DrawSidebarFrame(Rect rect, Sprite sprite)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect src = sprite.textureRect;
        Texture2D tex = sprite.texture;
        // The original sheet has a tall wooden panel with metal corner plates.
        // Use equal pixel cuts to preserve the original corner proportions.
        // NEW V5: Use the sprite editor borders when available; otherwise
        // use smaller corners and snap every slice boundary to whole pixels.
        Vector4 b = sprite.border;
        float cut = Mathf.Round(Mathf.Min(src.width * 0.19f, src.height * 0.20f));
        float edge = Mathf.Round(rect.width * 0.15f);
        float[] sx = { src.x, src.x + (b.x > 0 ? b.x : cut), src.xMax - (b.z > 0 ? b.z : cut), src.xMax };
        float[] sy = { src.yMax, src.yMax - (b.w > 0 ? b.w : cut), src.y + (b.y > 0 ? b.y : cut), src.y };
        float[] dx = { Mathf.Round(rect.x), Mathf.Round(rect.x + edge), Mathf.Round(rect.xMax - edge), Mathf.Round(rect.xMax) };
        float[] dy = { Mathf.Round(rect.y), Mathf.Round(rect.y + edge), Mathf.Round(rect.yMax - edge), Mathf.Round(rect.yMax) };
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                Rect dest = new Rect(dx[col], dy[row], dx[col + 1] - dx[col], dy[row + 1] - dy[row]);
                Rect uv = new Rect(sx[col] / tex.width, sy[row + 1] / tex.height,
                    (sx[col + 1] - sx[col]) / tex.width, (sy[row] - sy[row + 1]) / tex.height);
                GUI.DrawTextureWithTexCoords(dest, tex, uv, true);
            }
    }

    private void DrawUISprite(Rect rect, Sprite sprite, float fraction = 1f)
    {
        if (sprite == null || fraction <= 0f ||
            Event.current.type != EventType.Repaint)
            return;

        Rect source = sprite.textureRect;
        Texture2D texture = sprite.texture;
        fraction = Mathf.Clamp01(fraction);
        rect.width *= fraction;
        Rect uv = new Rect(source.x / texture.width,
            source.y / texture.height,
            source.width / texture.width * fraction,
            source.height / texture.height);
        GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
    }

    // Detect which tower the mouse is hovering over.
    private void UpdateTowerTooltip(float uiScale)
    {
        TowerKind? newHoveredTower = null;

        if (Mouse.current != null)
        {
            Vector2 mousePosition =
                Mouse.current.position.ReadValue();

            // Convert screen coordinates to GUI coordinates.
            mousePosition.y =
                Screen.height - mousePosition.y;

            Rect panelRect = GetPanelRect();

            if (panelRect.Contains(mousePosition))
            {
                if (IsHoveringTower(
                    mousePosition, 106f, uiScale))
                {
                    newHoveredTower = TowerKind.Dart;
                }
                else if (IsHoveringTower(
                    mousePosition, 174f, uiScale))
                {
                    newHoveredTower = TowerKind.Rapid;
                }
                else if (IsHoveringTower(
                    mousePosition, 242f, uiScale))
                {
                    newHoveredTower = TowerKind.Cannon;
                }
            }
        }

        // NEW V5: Draw the tooltip in the same GUI pass as the shop,
        // so the wooden sidebar cannot cover the old Canvas tooltip.
        if (towerTooltip != null && hoveredTower != newHoveredTower)
            towerTooltip.HideTooltip();
        hoveredTower = newHoveredTower;
        if (!hoveredTower.HasValue) return;

        Rect panel = GetPanelRect();
        float width = Mathf.Min(340f, panel.x - 24f);
        if (width < 100f) return;
        float buttonY = hoveredTower == TowerKind.Dart ? 106f :
            hoveredTower == TowerKind.Rapid ? 174f : 242f;
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = GetFontSize(13f, uiScale);
        style.fontStyle = FontStyle.Bold;
        style.richText = true;
        style.wordWrap = true;
        style.padding = new RectOffset(0, 0, 0, 0);
        style.normal.textColor = new Color(1f, 0.95f, 0.84f);
        string description = GetTowerDescription(hoveredTower.Value)
            .Replace("Pros:", "<color=#A9E875>Pros:</color>")
            .Replace("Cons:", "<color=#FF9385>Cons:</color>");
        float height = style.CalcHeight(new GUIContent(description), width - 32f) + 32f;
        while (height > Screen.height - 24f && style.fontSize > 8)
        {
            style.fontSize--;
            height = style.CalcHeight(new GUIContent(description), width - 32f) + 32f;
        }
        Rect tip = new Rect(panel.x - width - 12f,
            Mathf.Clamp(panel.y + buttonY * uiScale, 12f,
                Mathf.Max(12f, Screen.height - height - 12f)), width, height);
        // Layered solid borders avoid stretching the tooltip artwork.
        Color old = GUI.color;
        GUI.color = new Color(0.15f, 0.08f, 0.04f);
        GUI.DrawTexture(tip, Texture2D.whiteTexture);
        GUI.color = new Color(0.91f, 0.68f, 0.39f);
        GUI.DrawTexture(new Rect(tip.x + 2, tip.y + 2, tip.width - 4, tip.height - 4), Texture2D.whiteTexture);
        GUI.color = new Color(0.23f, 0.13f, 0.09f);
        GUI.DrawTexture(new Rect(tip.x + 5, tip.y + 5, tip.width - 10, tip.height - 10), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(tip.x + 16, tip.y + 16, tip.width - 32, tip.height - 32), description, style);
    }

    private bool IsHoveringTower(
        Vector2 mousePosition,
        float y,
        float uiScale)
    {
        Rect panelRect = GetPanelRect();

        Rect buttonRect = new Rect(
            panelRect.x + panelRect.width * 0.10f,
            panelRect.y + y * uiScale,
            panelRect.width * 0.80f,
            54f * uiScale
        );

        return buttonRect.Contains(mousePosition);
    }

    // Tower descriptions displayed on hover.
    private string GetTowerDescription(TowerKind kind)
    {
        switch (kind)
        {
            case TowerKind.Dart:
                return
                    "BALANCED TOWER\n\n" +
                    "Pros:\n" +
                    "+ Affordable ($100)\n" +
                    "+ Reliable all-around damage\n\n" +
                    "Cons:\n" +
                    "- No special abilities\n" +
                    "- Less effective against groups";

            case TowerKind.Rapid:
                return
                    "FAST TOWER\n\n" +
                    "Pros:\n" +
                    "+ Attacks quickly\n" +
                    "+ Good against fast enemies\n\n" +
                    "Cons:\n" +
                    "- Costs more ($160)\n" +
                    "- Lower damage per hit";

            case TowerKind.Cannon:
                return
                    "SPLASH TOWER\n\n" +
                    "Pros:\n" +
                    "+ Damages multiple enemies\n" +
                    "+ Strong against groups\n\n" +
                    "Cons:\n" +
                    "- Most expensive ($220)\n" +
                    "- Less efficient against single enemies";

            default:
                return "";
        }
    }

    private void HideTowerTooltip()
    {
        hoveredTower = null;

        if (towerTooltip != null)
            towerTooltip.HideTooltip();
    }

    private void DrawTowerPreview(
        TowerKind kind,
        Rect previewRect)
    {
        Sprite sprite = towerManager != null
            ? towerManager.TowerSprite
            : null;

        if (sprite == null)
            return;

        // NEW: Keep tower artwork proportional instead of stretching it.
        previewRect = FitSpriteRect(previewRect, sprite);
        Rect spriteRect = sprite.textureRect;

        Rect textureCoordinates = new Rect(
            spriteRect.x / sprite.texture.width,
            spriteRect.y / sprite.texture.height,
            spriteRect.width / sprite.texture.width,
            spriteRect.height / sprite.texture.height
        );

        Color previousColor = GUI.color;

        GUI.color = GetTowerColor(kind);

        GUI.DrawTextureWithTexCoords(
            previewRect,
            sprite.texture,
            textureCoordinates,
            true
        );

        GUI.color = previousColor;
    }

    // =====================================================
    // NEW: TOWER PLACEMENT MARKER SYSTEM
    // =====================================================

    // NEW: Updates the marker's position, color,
    // and visibility based on the selected tower.
    private void UpdatePlacementMarker()
    {
        // Make sure the marker has been assigned.
        if (placementMarker == null)
            return;

        // Hide the marker when no tower is selected,
        // the game is paused, or the game is over.
        if (!selectedKind.HasValue ||
            gameplayCamera == null ||
            towerManager == null ||
            pathManager == null ||
            pathManager.pathTilemap == null ||
            Mouse.current == null ||
            Time.timeScale <= 0f ||
            (playerHealth != null &&
             playerHealth.currentHealth <= 0))
        {
            placementMarker.enabled = false;
            return;
        }

        // Get the current mouse position.
        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        // Convert screen coordinates to GUI coordinates.
        Vector2 guiPosition = new Vector2(
            mousePosition.x,
            Screen.height - mousePosition.y
        );

        // Hide the marker when hovering over the shop,
        // other UI elements, or outside the gameplay camera.
        if (GetPanelRect().Contains(guiPosition) ||
            !gameplayCamera.pixelRect.Contains(mousePosition) ||
            IsPointerOverUi())
        {
            placementMarker.enabled = false;
            return;
        }

        // Convert the mouse position into world coordinates.
        Vector3 screenPosition = new Vector3(
            mousePosition.x,
            mousePosition.y,
            -gameplayCamera.transform.position.z
        );

        Vector3 worldPosition =
            gameplayCamera.ScreenToWorldPoint(screenPosition);

        // Find the tile underneath the player's mouse.
        Vector3Int cell =
            pathManager.pathTilemap.WorldToCell(worldPosition);

        // Snap the marker to the center of the tile.
        // This uses the same grid logic as tower placement.
        Vector3 snappedPosition =
            pathManager.pathTilemap.GetCellCenterWorld(cell);

        snappedPosition.z = 0f;

        // Move the marker to the selected tile.
        placementMarker.transform.position = snappedPosition;

        // Check the existing tower placement rules.
        // Prevents valid highlights on paths and occupied tiles.
        bool canPlace = towerManager.CanPlaceAt(
            snappedPosition,
            out _
        );

        // Check whether the player can afford
        // the currently selected tower.
        CurrencyManager currency = CurrencyManager.Instance;

        bool canAfford = currency != null &&
            currency.CanAfford(
                Tower.GetCost(selectedKind.Value)
            );

        // Green means placement is allowed.
        // Red means placement is blocked or unaffordable.
        placementMarker.color = canPlace && canAfford
            ? validPlacementColor
            : invalidPlacementColor;

        // Show the marker after updating its position and color.
        placementMarker.enabled = true;
    }

    // =====================================================
    // END OF NEW TOWER PLACEMENT MARKER SYSTEM
    // =====================================================

    private void PlaceSelectedTower(Vector2 guiPosition)
    {
        if (Time.timeScale <= 0f)
        {
            message = "Resume the game before placing towers.";
            return;
        }

        if (towerManager == null ||
            pathManager == null ||
            pathManager.pathTilemap == null)
        {
            message = "Tower placement is not configured.";
            Debug.LogError(message);
            return;
        }

        if (gameplayCamera == null)
        {
            message = "A main camera is required to place towers.";
            Debug.LogError(message);
            return;
        }

        Vector2 screenPoint = new Vector2(
            guiPosition.x,
            Screen.height - guiPosition.y
        );

        if (!gameplayCamera.pixelRect.Contains(screenPoint))
            return;

        Vector3 screenPosition = new Vector3(
            screenPoint.x,
            screenPoint.y,
            -gameplayCamera.transform.position.z
        );

        Vector3 worldPosition =
            gameplayCamera.ScreenToWorldPoint(screenPosition);

        Vector3Int cell =
            pathManager.pathTilemap.WorldToCell(worldPosition);

        Vector3 snappedPosition =
            pathManager.pathTilemap.GetCellCenterWorld(cell);

        snappedPosition.z = 0f;

        if (!towerManager.TryPlaceTower(
            selectedKind.Value,
            snappedPosition,
            out string reason))
        {
            message = reason;
            SoundManager.Play(Sfx.Error);
            return;
        }

        SoundManager.Play(Sfx.TowerPlace);

        message =
            "Tower placed. Select another or keep building.";
    }

    // NEW: Full-height sidebar with responsive typography.
    private static float GetUIScale()
    {
        return Mathf.Max(0.1f, (Screen.height - 2f * PanelMargin) / PanelHeight);
    }

    private static int GetFontSize(float size, float scale)
    {
        return Mathf.Max(8, Mathf.RoundToInt(size * Mathf.Min(scale, GetPanelWidth() / 260f)));
    }

    private static void DrawBoldLabel(Rect rect, string text, GUIStyle style = null)
    {
        if (style != null)
        {
            // NEW: Shrink long labels only when needed to fit their box.
            style = new GUIStyle(style);
            while (style.fontSize > 8 && (style.wordWrap ? style.CalcHeight(new GUIContent(text), rect.width) > rect.height : style.CalcSize(new GUIContent(text)).x > rect.width))
                style.fontSize--;
            style.clipping = TextClipping.Clip;
            GUI.Label(rect, text, style);
            return;
        }
        // NEW: Cream bold lettering with a dark shadow for contrast.
        GUIStyle label = new GUIStyle(GUI.skin.label);
        label.fontStyle = FontStyle.Bold;
        label.fontSize = GetFontSize(14f, GetUIScale());
        label.alignment = TextAnchor.MiddleLeft;
        label.clipping = TextClipping.Clip;
        while (label.fontSize > 8 && label.CalcSize(new GUIContent(text)).x > rect.width)
            label.fontSize--;
        label.normal.textColor = new Color(0.18f, 0.09f, 0.05f);
        Rect shadow = rect;
        shadow.x += 1f;
        shadow.y += 2f;
        GUI.Label(shadow, text, label);
        label.normal.textColor = new Color(1f, 0.95f, 0.84f);
        GUI.Label(rect, text, label);
    }

    private Rect GetPanelRect()
    {
        float panelWidth = GetPanelWidth();

        // NEW: Scale the layout to fill the available screen height.
        // NEW: Keep content inside the wooden frame with proportional padding.
        float uiScale = GetUIScale();

        return new Rect(
            Screen.width - panelWidth - PanelMargin,
            PanelMargin,
            panelWidth,
            PanelHeight * uiScale
        );
    }

    private void UpdateCameraViewport()
    {
        float panelWidth = GetPanelWidth();

        float availableWidth = Mathf.Max(
            1f,
            Screen.width - panelWidth -
            PanelMargin - CameraGap
        );

        float widthRatio =
            availableWidth / Mathf.Max(1f, Screen.width);

        gameplayCamera.rect = new Rect(
            originalCameraRect.x,
            originalCameraRect.y,
            originalCameraRect.width * widthRatio,
            originalCameraRect.height
        );

        if (gameplayCamera.orthographic)
        {
            gameplayCamera.orthographicSize =
                originalOrthographicSize / widthRatio;
        }

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
    }

    private static float GetPanelWidth()
    {
        return Mathf.Min(
            Mathf.Min(480f, Screen.width * 0.32f),
            Mathf.Max(340f, Screen.height * 0.44f)
        );
    }

    private static Color GetTowerColor(TowerKind kind)
    {
        switch (kind)
        {
            case TowerKind.Rapid:
                return new Color(0.45f, 0.85f, 1f);

            case TowerKind.Cannon:
                return new Color(1f, 0.65f, 0.35f);

            default:
                return Color.white;
        }
    }

    // NEW: Hide the marker when the tower shop is disabled.
    // Prevents the marker from getting stuck on the map.
    private void OnDisable()
    {
        if (placementMarker != null)
        {
            placementMarker.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (gameplayCamera != null)
        {
            gameplayCamera.rect = originalCameraRect;

            gameplayCamera.orthographicSize =
                originalOrthographicSize;
        }
    }

    private static bool IsPointerOverUi()
    {
        return EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject();
    }
}
