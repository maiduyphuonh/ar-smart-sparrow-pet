#if UNITY_EDITOR
using System.IO;
using ARSmartPet.AR;
using ARSmartPet.Cloud;
using ARSmartPet.Core;
using ARSmartPet.MiniGame;
using ARSmartPet.Net;
using ARSmartPet.Pet;
using ARSmartPet.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace ARSmartPet.Editor
{
    /// <summary>
    /// Tiện ích 1-click trong Unity Editor để tạo Resources/AppConfig.asset và gắn AppServices (BackendClient + FirebaseRestClient) vào Scene.
    /// </summary>
    public static class AppConfigCreator
    {
        private const string AssetPath = "Assets/Resources/AppConfig.asset";

        [MenuItem("ARSmartPet/1. Create or Select AppConfig")]
        public static AppConfig CreateOrSelectAppConfig()
        {
            AppConfig asset = EnsureAppConfigAsset();
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            return asset;
        }

        [MenuItem("ARSmartPet/2. Setup N2 AppServices in Current Scene")]
        public static void SetupN2AppServicesInScene()
        {
            AppConfig config = EnsureAppConfigAsset();
            GameObject servicesObj = EnsureN2AppServicesInternal(config);

            EditorSceneManager.MarkSceneDirty(servicesObj.scene);
            Selection.activeObject = config;
            Debug.Log("[ARSmartPet] Đã gắn AppServices (BackendClient + FirebaseRestClient) và liên kết AppConfig.asset! Nhớ bấm Cmd+S để lưu Scene.");
        }

        [MenuItem("ARSmartPet/3. Setup N3 ARFoodScanner in Current Scene")]
        public static void SetupN3FoodScannerInScene()
        {
            GameObject servicesObj = EnsureN3FoodScannerInternal(out ARCameraManager arCam);
            if (servicesObj == null) return;

            EditorSceneManager.MarkSceneDirty(servicesObj.scene);
            Selection.activeGameObject = servicesObj;
            Debug.Log(
                $"[ARSmartPet] Đã gắn ARFoodScanner lên AppServices! ARCameraManager={(arCam != null ? arCam.name : "CHƯA TÌM THẤY")}. Nhớ bấm Cmd+S để lưu Scene."
            );
        }

        [MenuItem("ARSmartPet/4. Setup N4 HUD & PetStats in Current Scene")]
        public static void SetupN4HudAndStatsInScene()
        {
            GameObject servicesObj = EnsureN3FoodScannerInternal(out _);
            if (servicesObj == null) return;

            // Xoá selection hiện tại trước khi huỷ/tạo lại GameObject để tránh UIElements Inspector scheduler lỗi
            Selection.activeObject = null;

            // 1. Gắn PetStats & tắt các cờ OnGUI debug cũ
            PetStats petStats = servicesObj.GetComponent<PetStats>();
            if (petStats == null)
            {
                petStats = Undo.AddComponent<PetStats>(servicesObj);
            }

            FirebaseRestClient firebase = servicesObj.GetComponent<FirebaseRestClient>();
            ARFoodScanner scanner = servicesObj.GetComponent<ARFoodScanner>();
            ARPlacementController placer = Object.FindFirstObjectByType<ARPlacementController>();

            AssignObjectRef(petStats, "firebaseClient", firebase);
            AssignBool(firebase, "showDebugStatusBanner", false);
            AssignBool(scanner, "applyStatsDirectly", false);
            AssignBool(scanner, "showDebugScanOverlay", false);

            // 2. Gỡ ChatPanel & tắt ChatPanelUI cũ khỏi Scene
            RemoveLegacyChatPanelsInScene();

            // 3. Đảm bảo EventSystem dùng InputSystemUIInputModule (Unity 6)
            EnsureEventSystem();

            // 4. Dựng HUDCanvas 2D Portrait (SafeArea + TopBar + StatusBanner + BottomDock)
            HUDController hud = BuildHudCanvas(petStats, scanner, placer, firebase);

            EditorSceneManager.MarkSceneDirty(servicesObj.scene);
            if (!Application.isBatchMode && hud != null)
            {
                GameObject hudObj = hud.gameObject;
                EditorApplication.delayCall += () =>
                {
                    if (hudObj != null)
                    {
                        Selection.activeGameObject = hudObj;
                    }
                };
            }

            Debug.Log("[ARSmartPet] Đã hoàn tất Setup N4 (PetStats + HUDCanvas Portrait + gỡ ChatPanel/OnGUI cũ)! Nhớ bấm Cmd+S để lưu Scene.");
        }

        public static void ExecuteBatchN4Setup()
        {
            const string scenePath = "Assets/Scenes/SampleScene.unity";
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SetupN4HudAndStatsInScene();
            EnsureSceneInBuildSettings(scenePath);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[ARSmartPet] ExecuteBatchN4Setup hoàn tất và đã lưu SampleScene.unity + EditorBuildSettings.");
        }

        [MenuItem("ARSmartPet/5. Setup N5 MiniGame & Clean Legacy")]
        public static void SetupN5MiniGameAndCleanLegacy()
        {
            SetupN4HudAndStatsInScene();
            Selection.activeObject = null;

            PetStats petStats = Object.FindFirstObjectByType<PetStats>();
            HUDController hud = Object.FindFirstObjectByType<HUDController>();
            ARPlacementController placer = Object.FindFirstObjectByType<ARPlacementController>();

            CatchFruitOverlayUI miniGame = BuildMiniGameCanvas(hud, petStats, placer);
            DeleteLegacyScriptsIfPresent();

            EditorSceneManager.MarkSceneDirty(miniGame.gameObject.scene);
            if (!Application.isBatchMode && miniGame != null)
            {
                GameObject mgObj = miniGame.gameObject;
                EditorApplication.delayCall += () =>
                {
                    if (mgObj != null)
                    {
                        Selection.activeGameObject = mgObj;
                    }
                };
            }

            Debug.Log("[ARSmartPet] Đã hoàn tất Setup N5 (MiniGameCanvas Overlay) & dọn script thừa N6!");
        }

        public static void ExecuteBatchN5Setup()
        {
            const string scenePath = "Assets/Scenes/SampleScene.unity";
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SetupN5MiniGameAndCleanLegacy();
            EnsureSceneInBuildSettings(scenePath);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ARSmartPet] ExecuteBatchN5Setup hoàn tất và đã lưu SampleScene.unity.");
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].path == scenePath)
                {
                    if (!existing[i].enabled)
                    {
                        existing[i].enabled = true;
                        EditorBuildSettings.scenes = existing;
                    }
                    return;
                }
            }

            var updated = new EditorBuildSettingsScene[existing.Length + 1];
            existing.CopyTo(updated, 0);
            updated[existing.Length] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = updated;
        }

        private static AppConfig EnsureAppConfigAsset()
        {
            string dir = Path.GetDirectoryName(AssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            AppConfig asset = AssetDatabase.LoadAssetAtPath<AppConfig>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<AppConfig>();
                AssetDatabase.CreateAsset(asset, AssetPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[ARSmartPet] Đã tạo mới " + AssetPath);
            }

            return asset;
        }

        private static GameObject EnsureN2AppServicesInternal(AppConfig config)
        {
            GameObject servicesObj = GameObject.Find("AppServices");
            if (servicesObj == null)
            {
                servicesObj = new GameObject("AppServices");
                Undo.RegisterCreatedObjectUndo(servicesObj, "Create AppServices");
            }

            BackendClient backend = servicesObj.GetComponent<BackendClient>();
            if (backend == null)
            {
                backend = Undo.AddComponent<BackendClient>(servicesObj);
            }

            FirebaseRestClient firebase = servicesObj.GetComponent<FirebaseRestClient>();
            if (firebase == null)
            {
                firebase = Undo.AddComponent<FirebaseRestClient>(servicesObj);
            }

            AssignConfig(backend, config);
            AssignConfig(firebase, config);
            return servicesObj;
        }

        private static GameObject EnsureN3FoodScannerInternal(out ARCameraManager arCam)
        {
            AppConfig config = EnsureAppConfigAsset();
            GameObject servicesObj = EnsureN2AppServicesInternal(config);
            arCam = Object.FindFirstObjectByType<ARCameraManager>();

            if (servicesObj == null)
            {
                Debug.LogWarning("[ARSmartPet] Không tìm thấy AppServices trong Scene.");
                return null;
            }

            ARFoodScanner scanner = servicesObj.GetComponent<ARFoodScanner>();
            if (scanner == null)
            {
                scanner = Undo.AddComponent<ARFoodScanner>(servicesObj);
            }

            BackendClient backend = servicesObj.GetComponent<BackendClient>();
            FirebaseRestClient firebase = servicesObj.GetComponent<FirebaseRestClient>();

            AssignObjectRef(scanner, "arCameraManager", arCam);
            AssignObjectRef(scanner, "backendClient", backend);
            AssignObjectRef(scanner, "firebaseClient", firebase);
            return servicesObj;
        }

        private static void RemoveLegacyChatPanelsInScene()
        {
            GameObject chatObj = GameObject.Find("ChatPanel");
            if (chatObj != null)
            {
                Undo.DestroyObjectImmediate(chatObj);
            }

            MonoBehaviour[] allBehaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                MonoBehaviour mb = allBehaviours[i];
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName == "ChatPanelUI" || typeName == "PetChatController" || typeName == "ARPlaceTest")
                {
                    AssignBool(mb, "showQuickTestOverlay", false);
                    mb.enabled = false;
                }
            }
        }

        private static void EnsureEventSystem()
        {
            EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>();
            GameObject esObj;
            if (eventSystem == null)
            {
                esObj = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
                eventSystem = Undo.AddComponent<EventSystem>(esObj);
            }
            else
            {
                esObj = eventSystem.gameObject;
            }

            StandaloneInputModule legacyModule = esObj.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
            {
                Undo.DestroyObjectImmediate(legacyModule);
            }

            if (esObj.GetComponent<InputSystemUIInputModule>() == null)
            {
                Undo.AddComponent<InputSystemUIInputModule>(esObj);
            }
        }

        private static HUDController BuildHudCanvas(
            PetStats petStats,
            ARFoodScanner scanner,
            ARPlacementController placer,
            FirebaseRestClient firebase)
        {
            GameObject existing = GameObject.Find("HUDCanvas");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasObj = new GameObject("HUDCanvas");
            Undo.RegisterCreatedObjectUndo(canvasObj, "Create HUDCanvas");

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f; // Khớp chiều ngang trên màn hình dọc Portrait mọi tỷ lệ iPhone

            canvasObj.AddComponent<GraphicRaycaster>();
            HUDController hud = canvasObj.AddComponent<HUDController>();

            // SafeArea container (không gắn Image để không chặn chạm vùng AR giữa màn hình)
            GameObject safeObj = CreateUiObject("SafeArea", canvasObj.transform);
            RectTransform safeRect = safeObj.GetComponent<RectTransform>();
            StretchFull(safeRect);

            // TopBar (Height 196)
            GameObject topBar = CreatePanel("TopBar", safeObj.transform, new Color(0.08f, 0.11f, 0.16f, 0.80f), raycastTarget: true);
            RectTransform topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = new Vector2(0f, -16f);
            topRect.sizeDelta = new Vector2(-40f, 196f);

            // Row 1 inside TopBar: Cloud dot + status + Reset Button
            GameObject dotObj = CreatePanel("CloudDot", topBar.transform, new Color(0.24f, 0.85f, 0.56f, 1f), raycastTarget: false);
            RectTransform dotRect = dotObj.GetComponent<RectTransform>();
            dotRect.anchorMin = new Vector2(0f, 1f);
            dotRect.anchorMax = new Vector2(0f, 1f);
            dotRect.pivot = new Vector2(0f, 1f);
            dotRect.anchoredPosition = new Vector2(24f, -24f);
            dotRect.sizeDelta = new Vector2(20f, 20f);

            Text cloudText = CreateLabel("CloudStatusText", topBar.transform, "Lưu cục bộ", 24, TextAnchor.MiddleLeft, builtinFont);
            RectTransform cloudTextRect = cloudText.rectTransform;
            cloudTextRect.anchorMin = new Vector2(0f, 1f);
            cloudTextRect.anchorMax = new Vector2(0.65f, 1f);
            cloudTextRect.pivot = new Vector2(0f, 1f);
            cloudTextRect.anchoredPosition = new Vector2(56f, -12f);
            cloudTextRect.sizeDelta = new Vector2(-60f, 44f);

            Button resetBtn = CreateButton(
                "BtnResetPlace",
                topBar.transform,
                "Đặt lại",
                new Color(0.24f, 0.30f, 0.40f, 0.95f),
                24,
                builtinFont,
                out _
            );
            RectTransform resetRect = resetBtn.GetComponent<RectTransform>();
            resetRect.anchorMin = new Vector2(1f, 1f);
            resetRect.anchorMax = new Vector2(1f, 1f);
            resetRect.pivot = new Vector2(1f, 1f);
            resetRect.anchoredPosition = new Vector2(-20f, -12f);
            resetRect.sizeDelta = new Vector2(170f, 52f);

            // Row 2 inside TopBar: HorizontalLayoutGroup chứa Hunger, Mood, Coin co giãn đều không bao giờ đè nhau
            GameObject statsRow = CreateUiObject("StatsRow", topBar.transform);
            RectTransform statsRowRect = statsRow.GetComponent<RectTransform>();
            statsRowRect.anchorMin = new Vector2(0f, 0f);
            statsRowRect.anchorMax = new Vector2(1f, 1f);
            statsRowRect.offsetMin = new Vector2(20f, 14f);
            statsRowRect.offsetMax = new Vector2(-20f, -74f);

            HorizontalLayoutGroup statsLayout = statsRow.AddComponent<HorizontalLayoutGroup>();
            statsLayout.spacing = 18f;
            statsLayout.childAlignment = TextAnchor.MiddleCenter;
            statsLayout.childControlWidth = true;
            statsLayout.childControlHeight = true;
            statsLayout.childForceExpandWidth = false;
            statsLayout.childForceExpandHeight = true;

            CreateStatBlock(
                "HungerBlock",
                statsRow.transform,
                "Độ no: 80%",
                new Color(0.24f, 0.85f, 0.56f, 1f),
                builtinFont,
                out Slider hungerSlider,
                out Image hungerFill,
                out Text hungerValueText
            );

            CreateStatBlock(
                "MoodBlock",
                statsRow.transform,
                "Vui vẻ: 85%",
                new Color(0.24f, 0.85f, 0.56f, 1f),
                builtinFont,
                out Slider moodSlider,
                out Image moodFill,
                out Text moodValueText
            );

            GameObject coinBadge = CreatePanel("CoinBadge", statsRow.transform, new Color(0.16f, 0.20f, 0.28f, 0.90f), raycastTarget: false);
            LayoutElement coinLayout = coinBadge.AddComponent<LayoutElement>();
            coinLayout.preferredWidth = 220f;
            coinLayout.minWidth = 180f;

            Text coinText = CreateLabel("CoinText", coinBadge.transform, "Xu: 10", 30, TextAnchor.MiddleCenter, builtinFont);
            coinText.fontStyle = FontStyle.Bold;
            coinText.color = new Color(1f, 0.84f, 0.30f, 1f);
            StretchFull(coinText.rectTransform);

            // StatusBanner (ngay dưới TopBar)
            GameObject bannerObj = CreatePanel("StatusBanner", safeObj.transform, new Color(0.07f, 0.10f, 0.15f, 0.72f), raycastTarget: true);
            RectTransform bannerRect = bannerObj.GetComponent<RectTransform>();
            bannerRect.anchorMin = new Vector2(0f, 1f);
            bannerRect.anchorMax = new Vector2(1f, 1f);
            bannerRect.pivot = new Vector2(0.5f, 1f);
            bannerRect.anchoredPosition = new Vector2(0f, -226f);
            bannerRect.sizeDelta = new Vector2(-40f, 84f);

            Text bannerText = CreateLabel(
                "StatusBannerText",
                bannerObj.transform,
                "Quét mặt bàn thật và chạm màn hình để đặt chú chim Pip.",
                26,
                TextAnchor.MiddleCenter,
                builtinFont
            );
            StretchFull(bannerText.rectTransform, 18f);

            // BottomDock (Height 152)
            GameObject dockObj = CreatePanel("BottomDock", safeObj.transform, new Color(0.08f, 0.11f, 0.16f, 0.80f), raycastTarget: true);
            RectTransform dockRect = dockObj.GetComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(1f, 0f);
            dockRect.pivot = new Vector2(0.5f, 0f);
            dockRect.anchoredPosition = new Vector2(0f, 16f);
            dockRect.sizeDelta = new Vector2(-40f, 152f);

            HorizontalLayoutGroup layout = dockObj.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 18, 18);
            layout.spacing = 16f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            Button feedBtn = CreateButton("BtnFeed", dockObj.transform, "Cho Ăn", new Color(0.92f, 0.42f, 0.24f, 1f), 30, builtinFont, out _);
            Button scanBtn = CreateButton("BtnScanAI", dockObj.transform, "Quét Đồ Ăn", new Color(0.14f, 0.70f, 0.54f, 1f), 30, builtinFont, out Text scanLabel);
            Button miniGameBtn = CreateButton("BtnMiniGame", dockObj.transform, "Mini-Game", new Color(0.22f, 0.56f, 0.90f, 1f), 30, builtinFont, out _);

            // Nối SerializedFields cho HUDController
            AssignObjectRef(hud, "petStats", petStats);
            AssignObjectRef(hud, "foodScanner", scanner);
            AssignObjectRef(hud, "placementController", placer);
            AssignObjectRef(hud, "firebaseClient", firebase);
            AssignObjectRef(hud, "safeAreaRoot", safeRect);
            AssignObjectRef(hud, "hudContentRoot", safeObj);
            AssignObjectRef(hud, "hungerSlider", hungerSlider);
            AssignObjectRef(hud, "hungerFillImage", hungerFill);
            AssignObjectRef(hud, "hungerValueText", hungerValueText);
            AssignObjectRef(hud, "moodSlider", moodSlider);
            AssignObjectRef(hud, "moodFillImage", moodFill);
            AssignObjectRef(hud, "moodValueText", moodValueText);
            AssignObjectRef(hud, "coinValueText", coinText);
            AssignObjectRef(hud, "cloudDotImage", dotObj.GetComponent<Image>());
            AssignObjectRef(hud, "cloudStatusText", cloudText);
            AssignObjectRef(hud, "resetPlaceButton", resetBtn);
            AssignObjectRef(hud, "statusBannerText", bannerText);
            AssignObjectRef(hud, "feedButton", feedBtn);
            AssignObjectRef(hud, "scanFoodButton", scanBtn);
            AssignObjectRef(hud, "scanButtonLabel", scanLabel);
            AssignObjectRef(hud, "miniGameButton", miniGameBtn);

            return hud;
        }

        private static CatchFruitOverlayUI BuildMiniGameCanvas(
            HUDController hud,
            PetStats petStats,
            ARPlacementController placer)
        {
            GameObject existing = GameObject.Find("MiniGameCanvas");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasObj = new GameObject("MiniGameCanvas");
            Undo.RegisterCreatedObjectUndo(canvasObj, "Create MiniGameCanvas");

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;

            canvasObj.AddComponent<GraphicRaycaster>();
            CatchFruitOverlayUI miniGame = canvasObj.AddComponent<CatchFruitOverlayUI>();

            // PanelRoot nằm trong Canvas để CatchFruitOverlayUI luôn active & nhận event mở từ HUDController
            GameObject panelRoot = CreatePanel("PanelRoot", canvasObj.transform, new Color(0.05f, 0.08f, 0.14f, 0.88f), raycastTarget: true);
            StretchFull(panelRoot.GetComponent<RectTransform>());

            GameObject safeObj = CreateUiObject("SafeArea", panelRoot.transform);
            RectTransform safeRect = safeObj.GetComponent<RectTransform>();
            StretchFull(safeRect);

            // Header trên cùng
            GameObject headerObj = CreatePanel("MiniGameHeader", safeObj.transform, new Color(0.10f, 0.14f, 0.22f, 0.94f), raycastTarget: true);
            RectTransform headerRect = headerObj.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -16f);
            headerRect.sizeDelta = new Vector2(-40f, 136f);

            Text timerText = CreateLabel("TimerText", headerObj.transform, "Thời gian: 30s", 30, TextAnchor.MiddleLeft, builtinFont);
            timerText.fontStyle = FontStyle.Bold;
            timerText.color = new Color(1f, 0.84f, 0.30f, 1f);
            RectTransform timerRect = timerText.rectTransform;
            timerRect.anchorMin = new Vector2(0f, 0.5f);
            timerRect.anchorMax = new Vector2(0.45f, 1f);
            timerRect.offsetMin = new Vector2(24f, 4f);
            timerRect.offsetMax = new Vector2(0f, -8f);

            Text scoreText = CreateLabel("ScoreText", headerObj.transform, "Hứng được: 0", 28, TextAnchor.MiddleLeft, builtinFont);
            RectTransform scoreRect = scoreText.rectTransform;
            scoreRect.anchorMin = new Vector2(0f, 0f);
            scoreRect.anchorMax = new Vector2(0.42f, 0.5f);
            scoreRect.offsetMin = new Vector2(24f, 8f);
            scoreRect.offsetMax = new Vector2(0f, -2f);

            Text rewardText = CreateLabel("RewardText", headerObj.transform, "+0 Xu  |  +0 Vui", 26, TextAnchor.MiddleCenter, builtinFont);
            rewardText.color = new Color(0.32f, 0.92f, 0.62f, 1f);
            RectTransform rewardRect = rewardText.rectTransform;
            rewardRect.anchorMin = new Vector2(0.40f, 0f);
            rewardRect.anchorMax = new Vector2(0.76f, 1f);
            rewardRect.offsetMin = new Vector2(8f, 8f);
            rewardRect.offsetMax = new Vector2(-8f, -8f);

            Button closeBtn = CreateButton("BtnCloseMiniGame", headerObj.transform, "Đóng", new Color(0.78f, 0.28f, 0.32f, 1f), 26, builtinFont, out _);
            RectTransform closeRect = closeBtn.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-20f, 0f);
            closeRect.sizeDelta = new Vector2(160f, 68f);

            // Vùng chơi chính ở giữa
            GameObject playAreaObj = CreatePanel("PlayArea", safeObj.transform, new Color(0f, 0f, 0f, 0.01f), raycastTarget: true);
            RectTransform playAreaRect = playAreaObj.GetComponent<RectTransform>();
            playAreaRect.anchorMin = Vector2.zero;
            playAreaRect.anchorMax = Vector2.one;
            playAreaRect.offsetMin = new Vector2(20f, 24f);
            playAreaRect.offsetMax = new Vector2(-20f, -168f);
            playAreaObj.AddComponent<RectMask2D>();

            Text hintLabel = CreateLabel("DragHintText", playAreaObj.transform, "Kéo ngang để hứng trái cây!", 24, TextAnchor.LowerCenter, builtinFont);
            hintLabel.color = new Color(1f, 1f, 1f, 0.55f);
            RectTransform hintRect = hintLabel.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 18f);
            hintRect.sizeDelta = new Vector2(0f, 44f);

            // Giỏ hứng trái cây
            GameObject basketObj = CreatePanel("Basket", playAreaObj.transform, new Color(0.84f, 0.54f, 0.22f, 1f), raycastTarget: false);
            RectTransform basketRect = basketObj.GetComponent<RectTransform>();
            basketRect.anchorMin = new Vector2(0.5f, 0f);
            basketRect.anchorMax = new Vector2(0.5f, 0f);
            basketRect.pivot = new Vector2(0.5f, 0.5f);
            basketRect.anchoredPosition = new Vector2(0f, 140f);
            basketRect.sizeDelta = new Vector2(230f, 76f);

            GameObject rimObj = CreatePanel("BasketRim", basketObj.transform, new Color(0.98f, 0.80f, 0.34f, 1f), raycastTarget: false);
            RectTransform rimRect = rimObj.GetComponent<RectTransform>();
            rimRect.anchorMin = new Vector2(0f, 1f);
            rimRect.anchorMax = new Vector2(1f, 1f);
            rimRect.pivot = new Vector2(0.5f, 1f);
            rimRect.anchoredPosition = Vector2.zero;
            rimRect.sizeDelta = new Vector2(16f, 18f);

            Text basketLabel = CreateLabel("BasketLabel", basketObj.transform, "Giỏ Pip", 26, TextAnchor.MiddleCenter, builtinFont);
            basketLabel.fontStyle = FontStyle.Bold;
            StretchFull(basketLabel.rectTransform);

            // Bảng tổng kết cuối ván
            GameObject resultPanel = CreatePanel("ResultPanel", safeObj.transform, new Color(0.08f, 0.12f, 0.20f, 0.96f), raycastTarget: true);
            RectTransform resultRect = resultPanel.GetComponent<RectTransform>();
            resultRect.anchorMin = new Vector2(0.5f, 0.5f);
            resultRect.anchorMax = new Vector2(0.5f, 0.5f);
            resultRect.pivot = new Vector2(0.5f, 0.5f);
            resultRect.anchoredPosition = Vector2.zero;
            resultRect.sizeDelta = new Vector2(780f, 520f);

            Text resultSummary = CreateLabel("ResultSummaryText", resultPanel.transform, "Hoàn thành!", 34, TextAnchor.MiddleCenter, builtinFont);
            resultSummary.fontStyle = FontStyle.Bold;
            RectTransform summaryRect = resultSummary.rectTransform;
            summaryRect.anchorMin = new Vector2(0f, 0.38f);
            summaryRect.anchorMax = new Vector2(1f, 0.94f);
            summaryRect.offsetMin = new Vector2(36f, 12f);
            summaryRect.offsetMax = new Vector2(-36f, -20f);

            GameObject resultBtnRow = CreateUiObject("ResultButtons", resultPanel.transform);
            RectTransform btnRowRect = resultBtnRow.GetComponent<RectTransform>();
            btnRowRect.anchorMin = new Vector2(0f, 0f);
            btnRowRect.anchorMax = new Vector2(1f, 0.34f);
            btnRowRect.offsetMin = new Vector2(36f, 32f);
            btnRowRect.offsetMax = new Vector2(-36f, -12f);

            HorizontalLayoutGroup btnLayout = resultBtnRow.AddComponent<HorizontalLayoutGroup>();
            btnLayout.spacing = 24f;
            btnLayout.childControlWidth = true;
            btnLayout.childControlHeight = true;
            btnLayout.childForceExpandWidth = true;
            btnLayout.childForceExpandHeight = true;

            Button playAgainBtn = CreateButton("BtnPlayAgain", resultBtnRow.transform, "Chơi Lại", new Color(0.18f, 0.68f, 0.48f, 1f), 30, builtinFont, out _);
            Button backToArBtn = CreateButton("BtnBackToAR", resultBtnRow.transform, "Quay Lại AR", new Color(0.24f, 0.56f, 0.90f, 1f), 30, builtinFont, out _);

            resultPanel.SetActive(false);
            panelRoot.SetActive(false);

            AssignObjectRef(miniGame, "hudController", hud);
            AssignObjectRef(miniGame, "petStats", petStats);
            AssignObjectRef(miniGame, "placementController", placer);
            AssignObjectRef(miniGame, "panelRoot", panelRoot);
            AssignObjectRef(miniGame, "safeAreaRoot", safeRect);
            AssignObjectRef(miniGame, "playAreaRect", playAreaRect);
            AssignObjectRef(miniGame, "basketRect", basketRect);
            AssignObjectRef(miniGame, "timerText", timerText);
            AssignObjectRef(miniGame, "scoreText", scoreText);
            AssignObjectRef(miniGame, "rewardText", rewardText);
            AssignObjectRef(miniGame, "closeHeaderButton", closeBtn);
            AssignObjectRef(miniGame, "resultPanel", resultPanel);
            AssignObjectRef(miniGame, "resultSummaryText", resultSummary);
            AssignObjectRef(miniGame, "playAgainButton", playAgainBtn);
            AssignObjectRef(miniGame, "backToArButton", backToArBtn);

            return miniGame;
        }

        private static void DeleteLegacyScriptsIfPresent()
        {
            string[] legacyPaths =
            {
                "Assets/Scripts/UI/ChatPanelUI.cs",
                "Assets/PetChatController.cs",
                "Assets/ARPlaceTest.cs"
            };

            for (int i = 0; i < legacyPaths.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<MonoScript>(legacyPaths[i]) != null || File.Exists(legacyPaths[i]))
                {
                    bool deleted = AssetDatabase.DeleteAsset(legacyPaths[i]);
                    Debug.Log($"[ARSmartPet] Dọn script cũ '{legacyPaths[i]}': {(deleted ? "ĐÃ XOÁ" : "THẤT BẠI")}");
                }
            }
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color bgColor, bool raycastTarget)
        {
            GameObject go = CreateUiObject(name, parent);
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = raycastTarget;
            return go;
        }

        private static Text CreateLabel(string name, Transform parent, string textValue, int fontSize, TextAnchor anchor, Font font)
        {
            GameObject go = CreateUiObject(name, parent);
            Text txt = go.AddComponent<Text>();
            txt.text = textValue;
            txt.font = font;
            txt.fontSize = fontSize;
            txt.alignment = anchor;
            txt.color = Color.white;
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            return txt;
        }

        private static Button CreateButton(string name, Transform parent, string label, Color bgColor, int fontSize, Font font, out Text labelText)
        {
            GameObject go = CreatePanel(name, parent, bgColor, raycastTarget: true);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            labelText = CreateLabel("Label", go.transform, label, fontSize, TextAnchor.MiddleCenter, font);
            labelText.fontStyle = FontStyle.Bold;
            StretchFull(labelText.rectTransform, 8f);
            return btn;
        }

        private static void CreateStatBlock(
            string name,
            Transform parent,
            string initialLabel,
            Color fillColor,
            Font font,
            out Slider slider,
            out Image fillImage,
            out Text valueText)
        {
            GameObject block = CreateUiObject(name, parent);
            LayoutElement blockLayout = block.AddComponent<LayoutElement>();
            blockLayout.flexibleWidth = 1f;
            blockLayout.minWidth = 220f;

            valueText = CreateLabel("ValueText", block.transform, initialLabel, 24, TextAnchor.MiddleLeft, font);
            RectTransform labelRect = valueText.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 1f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.sizeDelta = new Vector2(0f, 38f);

            GameObject sliderObj = CreateUiObject("Slider", block.transform);
            RectTransform sliderRect = sliderObj.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0f, 0f);
            sliderRect.anchorMax = new Vector2(1f, 0f);
            sliderRect.pivot = new Vector2(0.5f, 0f);
            sliderRect.anchoredPosition = new Vector2(0f, 8f);
            sliderRect.sizeDelta = new Vector2(0f, 32f);

            slider = sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.wholeNumbers = true;
            slider.value = 80f;
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;

            GameObject bgObj = CreatePanel("Background", sliderObj.transform, new Color(0.18f, 0.22f, 0.29f, 1f), raycastTarget: false);
            StretchFull(bgObj.GetComponent<RectTransform>());

            GameObject fillArea = CreateUiObject("Fill Area", sliderObj.transform);
            StretchFull(fillArea.GetComponent<RectTransform>(), 3f);

            GameObject fillObj = CreatePanel("Fill", fillArea.transform, fillColor, raycastTarget: false);
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            StretchFull(fillRect);
            fillImage = fillObj.GetComponent<Image>();

            slider.fillRect = fillRect;
        }

        private static void StretchFull(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        private static void AssignConfig(Object target, AppConfig config)
        {
            AssignObjectRef(target, "config", config);
        }

        private static void AssignBool(Object target, string propertyName, bool value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            var prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.boolValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AssignObjectRef(Object target, string propertyName, Object value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            var prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
#endif
