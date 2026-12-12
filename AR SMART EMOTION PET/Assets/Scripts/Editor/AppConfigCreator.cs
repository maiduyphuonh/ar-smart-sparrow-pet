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

        private static bool AbortIfPlaying(string actionName)
        {
            if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return false;
            }

            Debug.LogWarning($"[ARSmartPet] Không thể chạy '{actionName}' khi đang ở Play Mode! Hãy tắt Play (Stop) rồi chạy lại.");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Đang ở Play Mode",
                    $"Hãy bấm nút Stop để thoát Play Mode trước khi chạy '{actionName}' nhé!",
                    "Đã hiểu"
                );
            }
            return true;
        }

        private static void MarkSceneDirtySafe(UnityEngine.SceneManagement.Scene scene)
        {
            if (!Application.isPlaying && !EditorApplication.isPlaying && scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        [MenuItem("ARSmartPet/2. Setup N2 AppServices in Current Scene")]
        public static void SetupN2AppServicesInScene()
        {
            if (AbortIfPlaying("Setup N2 AppServices")) return;

            AppConfig config = EnsureAppConfigAsset();
            GameObject servicesObj = EnsureN2AppServicesInternal(config);

            MarkSceneDirtySafe(servicesObj.scene);
            Selection.activeObject = config;
            Debug.Log("[ARSmartPet] Đã gắn AppServices (BackendClient + FirebaseRestClient) và liên kết AppConfig.asset! Nhớ bấm Cmd+S để lưu Scene.");
        }

        [MenuItem("ARSmartPet/3. Setup N3 ARFoodScanner in Current Scene")]
        public static void SetupN3FoodScannerInScene()
        {
            if (AbortIfPlaying("Setup N3 ARFoodScanner")) return;

            GameObject servicesObj = EnsureN3FoodScannerInternal(out ARCameraManager arCam);
            if (servicesObj == null) return;

            MarkSceneDirtySafe(servicesObj.scene);
            Selection.activeGameObject = servicesObj;
            Debug.Log(
                $"[ARSmartPet] Đã gắn ARFoodScanner lên AppServices! ARCameraManager={(arCam != null ? arCam.name : "CHƯA TÌM THẤY")}. Nhớ bấm Cmd+S để lưu Scene."
            );
        }

        [MenuItem("ARSmartPet/4. Setup N4 HUD & PetStats in Current Scene")]
        public static void SetupN4HudAndStatsInScene()
        {
            if (AbortIfPlaying("Setup N4 HUD & PetStats")) return;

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

            MarkSceneDirtySafe(servicesObj.scene);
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
            if (AbortIfPlaying("Setup N5 MiniGame & Clean Legacy")) return;

            SetupN4HudAndStatsInScene();
            Selection.activeObject = null;

            PetStats petStats = Object.FindFirstObjectByType<PetStats>();
            HUDController hud = Object.FindFirstObjectByType<HUDController>();
            ARPlacementController placer = Object.FindFirstObjectByType<ARPlacementController>();

            CatchFruitOverlayUI miniGame = BuildMiniGameCanvas(hud, petStats, placer);
            DeleteLegacyScriptsIfPresent();

            MarkSceneDirtySafe(miniGame.gameObject.scene);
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

            if (servicesObj.GetComponent<PetAudioManager>() == null)
            {
                Undo.AddComponent<PetAudioManager>(servicesObj);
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

            // TopBar gọn nhẹ (Height 156, mở rộng khung nhìn AR > 72%)
            GameObject topBar = CreatePanel("TopBar", safeObj.transform, new Color(0.08f, 0.14f, 0.16f, 0.74f), raycastTarget: true);
            RectTransform topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = new Vector2(0f, -12f);
            topRect.sizeDelta = new Vector2(-36f, 156f);

            // Row 1 inside TopBar: Cloud dot + status + LevelBadge + Mute + Reset
            GameObject dotObj = CreatePanel("CloudDot", topBar.transform, new Color(0.24f, 0.85f, 0.56f, 1f), raycastTarget: false);
            RectTransform dotRect = dotObj.GetComponent<RectTransform>();
            dotRect.anchorMin = new Vector2(0f, 1f);
            dotRect.anchorMax = new Vector2(0f, 1f);
            dotRect.pivot = new Vector2(0f, 1f);
            dotRect.anchoredPosition = new Vector2(20f, -21f);
            dotRect.sizeDelta = new Vector2(18f, 18f);

            Text cloudText = CreateLabel("CloudStatusText", topBar.transform, "Lưu cục bộ", 22, TextAnchor.MiddleLeft, builtinFont);
            RectTransform cloudTextRect = cloudText.rectTransform;
            cloudTextRect.anchorMin = new Vector2(0f, 1f);
            cloudTextRect.anchorMax = new Vector2(0.42f, 1f);
            cloudTextRect.pivot = new Vector2(0f, 1f);
            cloudTextRect.anchoredPosition = new Vector2(48f, -10f);
            cloudTextRect.sizeDelta = new Vector2(-50f, 40f);

            // Huy hiệu Cấp độ (LevelBadge + Crown Icon)
            GameObject levelBadge = CreatePanel("LevelBadge", topBar.transform, new Color(0.24f, 0.20f, 0.09f, 0.92f), raycastTarget: false);
            RectTransform lvlRect = levelBadge.GetComponent<RectTransform>();
            lvlRect.anchorMin = new Vector2(1f, 1f);
            lvlRect.anchorMax = new Vector2(1f, 1f);
            lvlRect.pivot = new Vector2(1f, 1f);
            lvlRect.anchoredPosition = new Vector2(-334f, -10f);
            lvlRect.sizeDelta = new Vector2(138f, 44f);

            CreateIconImage("LevelIcon", levelBadge.transform, new Vector2(10f, 0f), new Vector2(0f, 0.5f), new Vector2(28f, 28f));

            Text levelText = CreateLabel("LevelText", levelBadge.transform, "LV 1", 22, TextAnchor.MiddleCenter, builtinFont);
            levelText.fontStyle = FontStyle.Bold;
            levelText.color = new Color(1f, 0.88f, 0.36f, 1f);
            RectTransform lvlTxtRt = levelText.rectTransform;
            lvlTxtRt.anchorMin = Vector2.zero;
            lvlTxtRt.anchorMax = Vector2.one;
            lvlTxtRt.offsetMin = new Vector2(36f, 0f);
            lvlTxtRt.offsetMax = new Vector2(-8f, 0f);

            Button muteBtn = CreateButton(
                "BtnMuteAudio",
                topBar.transform,
                "Loa: Bật",
                new Color(0.18f, 0.44f, 0.54f, 0.96f),
                21,
                builtinFont,
                out _
            );
            RectTransform muteRect = muteBtn.GetComponent<RectTransform>();
            muteRect.anchorMin = new Vector2(1f, 1f);
            muteRect.anchorMax = new Vector2(1f, 1f);
            muteRect.pivot = new Vector2(1f, 1f);
            muteRect.anchoredPosition = new Vector2(-180f, -10f);
            muteRect.sizeDelta = new Vector2(142f, 44f);

            Button resetBtn = CreateButton(
                "BtnResetPlace",
                topBar.transform,
                "Đặt lại",
                new Color(0.26f, 0.34f, 0.44f, 0.96f),
                22,
                builtinFont,
                out _
            );
            RectTransform resetRect = resetBtn.GetComponent<RectTransform>();
            resetRect.anchorMin = new Vector2(1f, 1f);
            resetRect.anchorMax = new Vector2(1f, 1f);
            resetRect.pivot = new Vector2(1f, 1f);
            resetRect.anchoredPosition = new Vector2(-18f, -10f);
            resetRect.sizeDelta = new Vector2(150f, 44f);

            // Row 2 inside TopBar: HorizontalLayoutGroup chứa Hunger, Mood, Coin co giãn đều không bao giờ đè nhau
            GameObject statsRow = CreateUiObject("StatsRow", topBar.transform);
            RectTransform statsRowRect = statsRow.GetComponent<RectTransform>();
            statsRowRect.anchorMin = new Vector2(0f, 0f);
            statsRowRect.anchorMax = new Vector2(1f, 1f);
            statsRowRect.offsetMin = new Vector2(18f, 10f);
            statsRowRect.offsetMax = new Vector2(-18f, -60f);

            HorizontalLayoutGroup statsLayout = statsRow.AddComponent<HorizontalLayoutGroup>();
            statsLayout.spacing = 14f;
            statsLayout.childAlignment = TextAnchor.MiddleCenter;
            statsLayout.childControlWidth = true;
            statsLayout.childControlHeight = true;
            statsLayout.childForceExpandWidth = false;
            statsLayout.childForceExpandHeight = true;

            CreateStatBlock(
                "HungerBlock",
                statsRow.transform,
                "HungerIcon",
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
                "MoodIcon",
                "Vui vẻ: 85%",
                new Color(0.24f, 0.85f, 0.56f, 1f),
                builtinFont,
                out Slider moodSlider,
                out Image moodFill,
                out Text moodValueText
            );

            GameObject coinBadge = CreatePanel("CoinBadge", statsRow.transform, new Color(0.14f, 0.22f, 0.24f, 0.90f), raycastTarget: false);
            LayoutElement coinLayout = coinBadge.AddComponent<LayoutElement>();
            coinLayout.preferredWidth = 268f;
            coinLayout.minWidth = 228f;

            CreateIconImage("AppleBadgeIcon", coinBadge.transform, new Vector2(10f, 0f), new Vector2(0f, 0.5f), new Vector2(28f, 28f));
            CreateIconImage("CoinBadgeIcon", coinBadge.transform, new Vector2(-10f, 0f), new Vector2(1f, 0.5f), new Vector2(28f, 28f));

            Text coinText = CreateLabel("CoinText", coinBadge.transform, "2 Táo | 10 Xu", 22, TextAnchor.MiddleCenter, builtinFont);
            coinText.fontStyle = FontStyle.Bold;
            coinText.color = new Color(1f, 0.86f, 0.32f, 1f);
            RectTransform ctRt = coinText.rectTransform;
            ctRt.anchorMin = Vector2.zero;
            ctRt.anchorMax = Vector2.one;
            ctRt.offsetMin = new Vector2(36f, 0f);
            ctRt.offsetMax = new Vector2(-36f, 0f);

            // StatusBanner dạng Toast nổi gọn gàng, tự mờ sau 3.8s và không chặn chạm AR
            GameObject bannerObj = CreatePanel("StatusBanner", safeObj.transform, new Color(0.06f, 0.11f, 0.14f, 0.84f), raycastTarget: false);
            RectTransform bannerRect = bannerObj.GetComponent<RectTransform>();
            bannerRect.anchorMin = new Vector2(0f, 1f);
            bannerRect.anchorMax = new Vector2(1f, 1f);
            bannerRect.pivot = new Vector2(0.5f, 1f);
            bannerRect.anchoredPosition = new Vector2(0f, -180f);
            bannerRect.sizeDelta = new Vector2(-76f, 94f);

            CanvasGroup bannerGroup = bannerObj.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;

            Text bannerText = CreateLabel(
                "StatusBannerText",
                bannerObj.transform,
                "Quét mặt bàn thật và chạm màn hình để đặt chú chim Pip.",
                28,
                TextAnchor.MiddleCenter,
                builtinFont
            );
            bannerText.fontStyle = FontStyle.Bold;
            StretchFull(bannerText.rectTransform, 14f);

            // Khay điều khiển Cổng AR Portal (hiện phía trên ThrowTrayBar chỉ khi cổng đang mở)
            GameObject portalBarObj = CreatePanel("PortalBar", safeObj.transform, new Color(0.11f, 0.12f, 0.24f, 0.84f), raycastTarget: true);
            RectTransform portalBarRect = portalBarObj.GetComponent<RectTransform>();
            portalBarRect.anchorMin = new Vector2(0f, 0f);
            portalBarRect.anchorMax = new Vector2(1f, 0f);
            portalBarRect.pivot = new Vector2(0.5f, 0f);
            portalBarRect.anchoredPosition = new Vector2(0f, 234f);
            portalBarRect.sizeDelta = new Vector2(-170f, 70f);

            HorizontalLayoutGroup portalBarLayout = portalBarObj.AddComponent<HorizontalLayoutGroup>();
            portalBarLayout.padding = new RectOffset(10, 10, 8, 8);
            portalBarLayout.spacing = 12f;
            portalBarLayout.childControlWidth = true;
            portalBarLayout.childControlHeight = true;
            portalBarLayout.childForceExpandWidth = true;
            portalBarLayout.childForceExpandHeight = true;

            Button portalScaleBtn = CreateButton("BtnPortalScale", portalBarObj.transform, "Cỡ: Sàn 1:1", new Color(0.22f, 0.46f, 0.64f, 1f), 22, builtinFont, out _);
            Button portalTravelBtn = CreateButton("BtnPortalTravel", portalBarObj.transform, "Vào Rừng", new Color(0.18f, 0.68f, 0.42f, 1f), 22, builtinFont, out _);
            portalBarObj.SetActive(false);

            // Khay 2 Ô Ném Vật gọn ngay phía trên BottomDock: Ô 1 Táo + Ô 2 Vật Random (có Icon trực quan)
            GameObject throwTrayObj = CreatePanel("ThrowTrayBar", safeObj.transform, new Color(0.08f, 0.14f, 0.16f, 0.76f), raycastTarget: true);
            RectTransform throwTrayRect = throwTrayObj.GetComponent<RectTransform>();
            throwTrayRect.anchorMin = new Vector2(0f, 0f);
            throwTrayRect.anchorMax = new Vector2(1f, 0f);
            throwTrayRect.pivot = new Vector2(0.5f, 0f);
            throwTrayRect.anchoredPosition = new Vector2(0f, 142f);
            throwTrayRect.sizeDelta = new Vector2(-136f, 82f);

            HorizontalLayoutGroup trayLayout = throwTrayObj.AddComponent<HorizontalLayoutGroup>();
            trayLayout.padding = new RectOffset(12, 12, 10, 10);
            trayLayout.spacing = 14f;
            trayLayout.childControlWidth = true;
            trayLayout.childControlHeight = true;
            trayLayout.childForceExpandWidth = true;
            trayLayout.childForceExpandHeight = true;

            Button feedBtn = CreateButtonWithIcon("BtnThrowApple", throwTrayObj.transform, "Ném Táo (2)", new Color(0.92f, 0.34f, 0.26f, 1f), 24, builtinFont, out Image feedIconImg, out _);
            Button slot2Btn = CreateButtonWithIcon("BtnThrowRandom", throwTrayObj.transform, "Bóng Nước", new Color(0.20f, 0.62f, 0.90f, 1f), 24, builtinFont, out Image slot2IconImg, out _);

            // BottomDock (Height 118) — 4 nút gọn đều
            GameObject dockObj = CreatePanel("BottomDock", safeObj.transform, new Color(0.08f, 0.14f, 0.16f, 0.76f), raycastTarget: true);
            RectTransform dockRect = dockObj.GetComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(1f, 0f);
            dockRect.pivot = new Vector2(0.5f, 0f);
            dockRect.anchoredPosition = new Vector2(0f, 14f);
            dockRect.sizeDelta = new Vector2(-36f, 118f);

            HorizontalLayoutGroup layout = dockObj.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 14, 14);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            Button locomotionBtn = CreateButton("BtnLocomotion", dockObj.transform, "Đi / Chạy", new Color(0.22f, 0.64f, 0.44f, 1f), 23, builtinFont, out _);
            Button scanBtn = CreateButton("BtnScanAI", dockObj.transform, "Quét AI", new Color(0.14f, 0.70f, 0.58f, 1f), 23, builtinFont, out Text scanLabel);
            Button portalToggleBtn = CreateButton("BtnPortalAR", dockObj.transform, "Cổng AR", new Color(0.52f, 0.34f, 0.88f, 1f), 23, builtinFont, out _);
            Button miniGameBtn = CreateButton("BtnMiniGame", dockObj.transform, "Mini-Game", new Color(0.24f, 0.56f, 0.92f, 1f), 23, builtinFont, out _);

            ARPortalController portalCtrl = placer != null
                ? (placer.GetComponent<ARPortalController>() ?? Undo.AddComponent<ARPortalController>(placer.gameObject))
                : Object.FindFirstObjectByType<ARPortalController>();

            // Nối SerializedFields cho HUDController
            AssignObjectRef(hud, "petStats", petStats);
            AssignObjectRef(hud, "foodScanner", scanner);
            AssignObjectRef(hud, "placementController", placer);
            AssignObjectRef(hud, "firebaseClient", firebase);
            AssignObjectRef(hud, "portalController", portalCtrl);
            AssignObjectRef(hud, "safeAreaRoot", safeRect);
            AssignObjectRef(hud, "hudContentRoot", safeObj);
            AssignObjectRef(hud, "hungerSlider", hungerSlider);
            AssignObjectRef(hud, "hungerFillImage", hungerFill);
            AssignObjectRef(hud, "hungerValueText", hungerValueText);
            AssignObjectRef(hud, "moodSlider", moodSlider);
            AssignObjectRef(hud, "moodFillImage", moodFill);
            AssignObjectRef(hud, "moodValueText", moodValueText);
            AssignObjectRef(hud, "coinValueText", coinText);
            AssignObjectRef(hud, "levelBadgeText", levelText);
            AssignObjectRef(hud, "cloudDotImage", dotObj.GetComponent<Image>());
            AssignObjectRef(hud, "cloudStatusText", cloudText);
            AssignObjectRef(hud, "muteAudioButton", muteBtn);
            AssignObjectRef(hud, "resetPlaceButton", resetBtn);
            AssignObjectRef(hud, "statusBannerText", bannerText);
            AssignObjectRef(hud, "statusBannerGroup", bannerGroup);
            AssignObjectRef(hud, "locomotionButton", locomotionBtn);
            AssignObjectRef(hud, "scanFoodButton", scanBtn);
            AssignObjectRef(hud, "scanButtonLabel", scanLabel);
            AssignObjectRef(hud, "portalToggleButton", portalToggleBtn);
            AssignObjectRef(hud, "miniGameButton", miniGameBtn);
            AssignObjectRef(hud, "portalBarRoot", portalBarObj);
            AssignObjectRef(hud, "portalScaleButton", portalScaleBtn);
            AssignObjectRef(hud, "portalTravelButton", portalTravelBtn);
            AssignObjectRef(hud, "feedButton", feedBtn);
            AssignObjectRef(hud, "feedButtonIcon", feedIconImg);
            AssignObjectRef(hud, "throwSlot2Button", slot2Btn);
            AssignObjectRef(hud, "throwSlot2Icon", slot2IconImg);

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
            QuickPeckMiniGameUI quickPeck = canvasObj.AddComponent<QuickPeckMiniGameUI>();

            // PanelRoot nằm trong Canvas với nền bầu trời 2D đặc (che hẳn nền camera AR)
            GameObject panelRoot = CreatePanel("PanelRoot", canvasObj.transform, new Color(0.24f, 0.62f, 0.94f, 1f), raycastTarget: true);
            StretchFull(panelRoot.GetComponent<RectTransform>());

            GameObject safeObj = CreateUiObject("SafeArea", panelRoot.transform);
            RectTransform safeRect = safeObj.GetComponent<RectTransform>();
            StretchFull(safeRect);

            // --- 1. GAME 1 CONTENT ROOT (Đá Bóng Hái Táo Trên Tán Cây — Tree Bounce) ---
            GameObject runnerContentRoot = CreateUiObject("RunnerContentRoot", safeObj.transform);
            StretchFull(runnerContentRoot.GetComponent<RectTransform>());

            // Header trên cùng (Điểm/Đợt + 3 Tim bóng + Thưởng + Tạm dừng)
            GameObject headerObj = CreatePanel("MiniGameHeader", runnerContentRoot.transform, new Color(0.09f, 0.16f, 0.22f, 0.92f), raycastTarget: true);
            RectTransform headerRect = headerObj.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -16f);
            headerRect.sizeDelta = new Vector2(-40f, 144f);

            Text timerText = CreateLabel("TimerText", headerObj.transform, "Đợt 1  |  Điểm: 0", 28, TextAnchor.MiddleLeft, builtinFont);
            timerText.fontStyle = FontStyle.Bold;
            timerText.color = new Color(1f, 0.86f, 0.32f, 1f);
            RectTransform timerRect = timerText.rectTransform;
            timerRect.anchorMin = new Vector2(0f, 0.5f);
            timerRect.anchorMax = new Vector2(0.42f, 1f);
            timerRect.offsetMin = new Vector2(22f, 4f);
            timerRect.offsetMax = new Vector2(0f, -8f);

            Text scoreText = CreateLabel("ScoreText", headerObj.transform, "Kỷ lục: 0", 25, TextAnchor.MiddleLeft, builtinFont);
            RectTransform scoreRect = scoreText.rectTransform;
            scoreRect.anchorMin = new Vector2(0f, 0f);
            scoreRect.anchorMax = new Vector2(0.38f, 0.5f);
            scoreRect.offsetMin = new Vector2(22f, 8f);
            scoreRect.offsetMax = new Vector2(0f, -2f);

            // Hàng 3 Tim bóng ở giữa trên
            GameObject bounceHeartsRow = CreateUiObject("BounceHeartsRow", headerObj.transform);
            RectTransform bhrRt = bounceHeartsRow.GetComponent<RectTransform>();
            bhrRt.anchorMin = new Vector2(0.42f, 0.52f);
            bhrRt.anchorMax = new Vector2(0.76f, 0.96f);
            bhrRt.offsetMin = Vector2.zero;
            bhrRt.offsetMax = Vector2.zero;
            HorizontalLayoutGroup bhlg = bounceHeartsRow.AddComponent<HorizontalLayoutGroup>();
            bhlg.spacing = 12f;
            bhlg.childAlignment = TextAnchor.MiddleCenter;
            bhlg.childControlWidth = false;
            bhlg.childControlHeight = false;
            Image[] bounceHeartImgs = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject hObj = CreateUiObject($"BounceHeart_{i}", bounceHeartsRow.transform);
                hObj.GetComponent<RectTransform>().sizeDelta = new Vector2(40f, 40f);
                Image hImg = hObj.AddComponent<Image>();
                hImg.preserveAspect = true;
                hImg.raycastTarget = false;
                hImg.color = Color.white;
                bounceHeartImgs[i] = hImg;
            }

            Text rewardText = CreateLabel("RewardText", headerObj.transform, "+0 Táo | +0 Xu", 25, TextAnchor.MiddleCenter, builtinFont);
            rewardText.color = new Color(0.36f, 0.94f, 0.64f, 1f);
            RectTransform rewardRect = rewardText.rectTransform;
            rewardRect.anchorMin = new Vector2(0.40f, 0f);
            rewardRect.anchorMax = new Vector2(0.78f, 0.52f);
            rewardRect.offsetMin = Vector2.zero;
            rewardRect.offsetMax = Vector2.zero;

            Button closeBtn = CreateButton("BtnPauseRunner", headerObj.transform, "Tạm dừng", new Color(0.88f, 0.54f, 0.18f, 1f), 24, builtinFont, out _);
            RectTransform closeRect = closeBtn.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-20f, 0f);
            closeRect.sizeDelta = new Vector2(174f, 68f);

            // Vùng sân cỏ Tree Bounce (nền trời 2D sáng, tách biệt hoàn toàn với AR)
            GameObject playAreaObj = CreatePanel("PlayArea", runnerContentRoot.transform, new Color(0.36f, 0.74f, 0.98f, 1f), raycastTarget: true);
            RectTransform playAreaRect = playAreaObj.GetComponent<RectTransform>();
            playAreaRect.anchorMin = Vector2.zero;
            playAreaRect.anchorMax = Vector2.one;
            playAreaRect.offsetMin = new Vector2(20f, 24f);
            playAreaRect.offsetMax = new Vector2(-20f, -174f);
            playAreaObj.AddComponent<RectMask2D>();
            playAreaObj.AddComponent<TreeBouncePad>();

            // Thảm cỏ đáy sân (neo sát cạnh dưới của PlayArea mọi tỷ lệ iPhone)
            GameObject groundObj = CreatePanel("RunnerGround", playAreaObj.transform, new Color(0.18f, 0.44f, 0.24f, 0.96f), raycastTarget: false);
            RectTransform groundRect = groundObj.GetComponent<RectTransform>();
            groundRect.anchorMin = new Vector2(0f, 0f);
            groundRect.anchorMax = new Vector2(1f, 0f);
            groundRect.pivot = new Vector2(0.5f, 0f);
            groundRect.anchoredPosition = Vector2.zero;
            groundRect.sizeDelta = new Vector2(0f, 108f);

            Text hintLabel = CreateLabel("DragHintText", playAreaObj.transform, "Chạm sân để sút bóng — kéo trái/phải đỡ bóng hái Táo!", 25, TextAnchor.MiddleCenter, builtinFont);
            hintLabel.fontStyle = FontStyle.Bold;
            hintLabel.color = new Color(1f, 0.98f, 0.88f, 0.94f);
            RectTransform hintRect = hintLabel.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 24f);
            hintRect.sizeDelta = new Vector2(-32f, 54f);

            // Khung hiển thị chim Sparrow 3D đứng trên ván đỡ bóng
            GameObject birdObj = CreateUiObject("RunnerBird", playAreaObj.transform);
            RectTransform birdRect = birdObj.GetComponent<RectTransform>();
            birdRect.anchorMin = new Vector2(0.5f, 0.5f);
            birdRect.anchorMax = new Vector2(0.5f, 0.5f);
            birdRect.pivot = new Vector2(0.5f, 0.5f);
            birdRect.anchoredPosition = new Vector2(0f, -340f);
            birdRect.sizeDelta = new Vector2(160f, 160f);
            birdObj.AddComponent<RawImage>().raycastTarget = false;

            // Bảng tổng kết cuối ván Runner
            GameObject resultPanel = CreatePanel("ResultPanel", runnerContentRoot.transform, new Color(0.08f, 0.12f, 0.20f, 0.96f), raycastTarget: true);
            RectTransform resultRect = resultPanel.GetComponent<RectTransform>();
            resultRect.anchorMin = new Vector2(0.5f, 0.5f);
            resultRect.anchorMax = new Vector2(0.5f, 0.5f);
            resultRect.pivot = new Vector2(0.5f, 0.5f);
            resultRect.anchoredPosition = Vector2.zero;
            resultRect.sizeDelta = new Vector2(860f, 520f);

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
            btnRowRect.offsetMin = new Vector2(28f, 32f);
            btnRowRect.offsetMax = new Vector2(-28f, -12f);

            HorizontalLayoutGroup btnLayout = resultBtnRow.AddComponent<HorizontalLayoutGroup>();
            btnLayout.spacing = 16f;
            btnLayout.childControlWidth = true;
            btnLayout.childControlHeight = true;
            btnLayout.childForceExpandWidth = true;
            btnLayout.childForceExpandHeight = true;

            Button playAgainBtn = CreateButton("BtnPlayAgain", resultBtnRow.transform, "Chơi Lại", new Color(0.18f, 0.68f, 0.48f, 1f), 28, builtinFont, out _);
            Button runnerBackToMenuBtn = CreateButton("BtnRunnerBackMenu", resultBtnRow.transform, "Đổi Game", new Color(0.76f, 0.50f, 0.20f, 1f), 28, builtinFont, out _);
            Button backToArBtn = CreateButton("BtnBackToAR", resultBtnRow.transform, "Về AR", new Color(0.24f, 0.56f, 0.90f, 1f), 28, builtinFont, out _);

            GameObject runnerPausePanel = CreatePausePanel(
                "PausePanel",
                runnerContentRoot.transform,
                builtinFont,
                out Button rPauseResumeBtn,
                out Button rPauseRestartBtn,
                out Button rPauseMenuBtn,
                out Button rPauseExitBtn
            );

            // --- 2. MINI-GAME MENU PANEL (Cozy Game Hub chuyên nghiệp, tách 3 cột rõ ràng) ---
            GameObject menuPanel = CreatePanel("MiniGameMenuPanel", safeObj.transform, new Color(0.08f, 0.13f, 0.22f, 0.98f), raycastTarget: true);
            StretchFull(menuPanel.GetComponent<RectTransform>());

            Text menuTitle = CreateLabel("MenuTitleText", menuPanel.transform, "KHU VUI CHƠI CỦA PIP", 44, TextAnchor.MiddleCenter, builtinFont);
            menuTitle.fontStyle = FontStyle.Bold;
            menuTitle.color = new Color(1f, 0.90f, 0.40f, 1f);
            Shadow mtShadow = menuTitle.gameObject.AddComponent<Shadow>();
            mtShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            mtShadow.effectDistance = new Vector2(2f, -3f);
            RectTransform menuTitleRect = menuTitle.rectTransform;
            menuTitleRect.anchorMin = new Vector2(0f, 1f);
            menuTitleRect.anchorMax = new Vector2(1f, 1f);
            menuTitleRect.pivot = new Vector2(0.5f, 1f);
            menuTitleRect.anchoredPosition = new Vector2(0f, -72f);
            menuTitleRect.sizeDelta = new Vector2(-60f, 76f);

            // Thanh viên thuốc hiển thị trạng thái Pip (Độ no | Táo | Xu)
            GameObject statusPill = CreatePanel("MenuStatusPill", menuPanel.transform, new Color(0.08f, 0.14f, 0.24f, 0.88f), raycastTarget: false);
            RectTransform spRt = statusPill.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0.5f, 1f);
            spRt.anchorMax = new Vector2(0.5f, 1f);
            spRt.pivot = new Vector2(0.5f, 1f);
            spRt.anchoredPosition = new Vector2(0f, -168f);
            spRt.sizeDelta = new Vector2(880f, 68f);

            CreateIconImage("MenuHungerIcon", statusPill.transform, new Vector2(26f, 0f), new Vector2(0f, 0.5f), new Vector2(36f, 36f));
            CreateIconImage("MenuCoinIcon", statusPill.transform, new Vector2(-26f, 0f), new Vector2(1f, 0.5f), new Vector2(36f, 36f));

            Text menuStatusText = CreateLabel("MenuStatusText", statusPill.transform, "Độ no: 80%   |   2 Táo   |   10 Xu", 26, TextAnchor.MiddleCenter, builtinFont);
            menuStatusText.fontStyle = FontStyle.Bold;
            menuStatusText.color = new Color(1f, 0.94f, 0.72f, 1f);
            RectTransform mstRt = menuStatusText.rectTransform;
            mstRt.anchorMin = Vector2.zero;
            mstRt.anchorMax = Vector2.one;
            mstRt.offsetMin = new Vector2(72f, 0f);
            mstRt.offsetMax = new Vector2(-72f, 0f);

            Text menuHintText = CreateLabel("MenuHintText", menuPanel.transform, "Chọn 1 trò chơi bên dưới để kiếm thêm Táo & Xu cho Pip!", 24, TextAnchor.MiddleCenter, builtinFont);
            menuHintText.color = new Color(0.90f, 0.96f, 1f, 0.90f);
            RectTransform menuHintRect = menuHintText.rectTransform;
            menuHintRect.anchorMin = new Vector2(0f, 1f);
            menuHintRect.anchorMax = new Vector2(1f, 1f);
            menuHintRect.pivot = new Vector2(0.5f, 1f);
            menuHintRect.anchoredPosition = new Vector2(0f, -252f);
            menuHintRect.sizeDelta = new Vector2(-80f, 62f);

            // Khung chứa 2 Thẻ Game cân đối giữa màn hình
            GameObject cardsContainer = CreateUiObject("MenuCardsContainer", menuPanel.transform);
            RectTransform ccRt = cardsContainer.GetComponent<RectTransform>();
            ccRt.anchorMin = new Vector2(0.5f, 0.5f);
            ccRt.anchorMax = new Vector2(0.5f, 0.5f);
            ccRt.pivot = new Vector2(0.5f, 0.5f);
            ccRt.anchoredPosition = new Vector2(0f, -35f);
            ccRt.sizeDelta = new Vector2(960f, 740f);

            VerticalLayoutGroup ccLayout = cardsContainer.AddComponent<VerticalLayoutGroup>();
            ccLayout.spacing = 36f;
            ccLayout.childControlWidth = true;
            ccLayout.childControlHeight = true;
            ccLayout.childForceExpandWidth = true;
            ccLayout.childForceExpandHeight = true;

            Button playRunnerBtn = CreateCozyGameCard(
                "GameCardRunner",
                cardsContainer.transform,
                "RunnerCardIcon",
                "BtnPlayRunner",
                "ĐÁ BÓNG HÁI TÁO",
                "Kéo Pip đỡ & sút bóng đập rụng Táo, Dâu trên tán cây",
                "-50% Độ no",
                "Kỷ lục: 0",
                new Color(0.10f, 0.28f, 0.26f, 0.94f),
                new Color(0.18f, 0.56f, 0.44f, 0.95f),
                new Color(0.90f, 0.40f, 0.26f, 0.94f),
                new Color(0.18f, 0.74f, 0.44f, 1f),
                builtinFont,
                out Text runnerInfoText,
                out Text runnerBestTagText
            );

            Button playQuickPeckBtn = CreateCozyGameCard(
                "GameCardSkyGlide",
                cardsContainer.transform,
                "PeckCardIcon",
                "BtnPlayQuickPeck",
                "BAY LƯỢN HỨNG SAO",
                "Chạm giữ bay lượn hứng Sao, Táo & né Mây Sét",
                "-25% Độ no",
                "Kỷ lục: 0",
                new Color(0.20f, 0.14f, 0.36f, 0.94f),
                new Color(0.46f, 0.28f, 0.72f, 0.95f),
                new Color(0.86f, 0.54f, 0.18f, 0.94f),
                new Color(0.84f, 0.36f, 0.60f, 1f),
                builtinFont,
                out Text quickPeckInfoText,
                out Text quickPeckBestTagText
            );

            Button menuBackBtn = CreateButton("BtnMenuBackToAR", menuPanel.transform, "Quay Lại AR", new Color(0.80f, 0.30f, 0.36f, 1f), 30, builtinFont, out _);
            RectTransform menuBackRect = menuBackBtn.GetComponent<RectTransform>();
            menuBackRect.anchorMin = new Vector2(0.5f, 0f);
            menuBackRect.anchorMax = new Vector2(0.5f, 0f);
            menuBackRect.pivot = new Vector2(0.5f, 0f);
            menuBackRect.anchoredPosition = new Vector2(0f, 72f);
            menuBackRect.sizeDelta = new Vector2(440f, 94f);

            // --- 3. SKY GLIDE PANEL (Game 2: Chim Bay Lượn Hứng Sao Hoàng Hôn) ---
            GameObject peckPanel = CreatePanel("QuickPeckPanel", safeObj.transform, new Color(0.32f, 0.18f, 0.44f, 1f), raycastTarget: true);
            StretchFull(peckPanel.GetComponent<RectTransform>());

            GameObject peckHeader = CreatePanel("PeckHeader", peckPanel.transform, new Color(0.14f, 0.10f, 0.24f, 0.90f), raycastTarget: true);
            RectTransform peckHeaderRect = peckHeader.GetComponent<RectTransform>();
            peckHeaderRect.anchorMin = new Vector2(0f, 1f);
            peckHeaderRect.anchorMax = new Vector2(1f, 1f);
            peckHeaderRect.pivot = new Vector2(0.5f, 1f);
            peckHeaderRect.anchoredPosition = new Vector2(0f, -16f);
            peckHeaderRect.sizeDelta = new Vector2(-40f, 148f);

            Text peckTimerText = CreateLabel("PeckTimerText", peckHeader.transform, "Bay: 35s", 30, TextAnchor.MiddleLeft, builtinFont);
            peckTimerText.fontStyle = FontStyle.Bold;
            peckTimerText.color = new Color(1f, 0.86f, 0.34f, 1f);
            RectTransform ptRt = peckTimerText.rectTransform;
            ptRt.anchorMin = new Vector2(0f, 0.5f);
            ptRt.anchorMax = new Vector2(0.33f, 1f);
            ptRt.offsetMin = new Vector2(24f, 4f);
            ptRt.offsetMax = new Vector2(0f, -8f);

            Text peckScoreText = CreateLabel("PeckScoreText", peckHeader.transform, "Điểm: 0", 26, TextAnchor.MiddleLeft, builtinFont);
            RectTransform psRt = peckScoreText.rectTransform;
            psRt.anchorMin = new Vector2(0f, 0f);
            psRt.anchorMax = new Vector2(0.34f, 0.5f);
            psRt.offsetMin = new Vector2(24f, 8f);
            psRt.offsetMax = new Vector2(0f, -2f);

            // Hàng 3 Tim mạng ở giữa trên của Header
            GameObject heartsRow = CreateUiObject("SkyHeartsRow", peckHeader.transform);
            RectTransform hrRt = heartsRow.GetComponent<RectTransform>();
            hrRt.anchorMin = new Vector2(0.34f, 0.52f);
            hrRt.anchorMax = new Vector2(0.58f, 0.96f);
            hrRt.offsetMin = Vector2.zero;
            hrRt.offsetMax = Vector2.zero;
            HorizontalLayoutGroup hlg = heartsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            Image[] heartImgs = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject hObj = CreateUiObject($"SkyHeart_{i}", heartsRow.transform);
                RectTransform hRt = hObj.GetComponent<RectTransform>();
                hRt.sizeDelta = new Vector2(40f, 40f);
                Image hImg = hObj.AddComponent<Image>();
                hImg.preserveAspect = true;
                hImg.raycastTarget = false;
                hImg.color = Color.white;
                heartImgs[i] = hImg;
            }

            Text peckComboText = CreateLabel("PeckComboText", peckHeader.transform, "Tim: 3/3", 25, TextAnchor.MiddleCenter, builtinFont);
            peckComboText.fontStyle = FontStyle.Bold;
            peckComboText.color = new Color(1f, 0.72f, 0.82f, 1f);
            RectTransform pcRt = peckComboText.rectTransform;
            pcRt.anchorMin = new Vector2(0.34f, 0f);
            pcRt.anchorMax = new Vector2(0.58f, 0.5f);
            pcRt.offsetMin = Vector2.zero;
            pcRt.offsetMax = Vector2.zero;

            Text peckRewardText = CreateLabel("PeckRewardText", peckHeader.transform, "+0 Táo | +0 Xu", 24, TextAnchor.MiddleCenter, builtinFont);
            peckRewardText.color = new Color(0.42f, 0.96f, 0.68f, 1f);
            RectTransform prRt = peckRewardText.rectTransform;
            prRt.anchorMin = new Vector2(0.57f, 0f);
            prRt.anchorMax = new Vector2(0.80f, 1f);
            prRt.offsetMin = Vector2.zero;
            prRt.offsetMax = Vector2.zero;

            Button peckCloseBtn = CreateButton("BtnPausePeck", peckHeader.transform, "Tạm dừng", new Color(0.88f, 0.54f, 0.18f, 1f), 24, builtinFont, out _);
            RectTransform peckCloseRect = peckCloseBtn.GetComponent<RectTransform>();
            peckCloseRect.anchorMin = new Vector2(1f, 0.5f);
            peckCloseRect.anchorMax = new Vector2(1f, 0.5f);
            peckCloseRect.pivot = new Vector2(1f, 0.5f);
            peckCloseRect.anchoredPosition = new Vector2(-20f, 0f);
            peckCloseRect.sizeDelta = new Vector2(172f, 68f);

            // Thanh tiến trình đếm ngược 35 giây ngay dưới PeckHeader
            GameObject timerBarBg = CreatePanel("TimerBarBg", peckPanel.transform, new Color(0.10f, 0.08f, 0.20f, 0.86f), raycastTarget: false);
            RectTransform tbBgRt = timerBarBg.GetComponent<RectTransform>();
            tbBgRt.anchorMin = new Vector2(0f, 1f);
            tbBgRt.anchorMax = new Vector2(1f, 1f);
            tbBgRt.pivot = new Vector2(0.5f, 1f);
            tbBgRt.anchoredPosition = new Vector2(0f, -174f);
            tbBgRt.sizeDelta = new Vector2(-56f, 24f);

            GameObject timerBarFillObj = CreatePanel("TimerBarFill", timerBarBg.transform, new Color(0.32f, 0.90f, 0.62f, 1f), raycastTarget: false);
            StretchFull(timerBarFillObj.GetComponent<RectTransform>(), 3f);
            Image timerBarFillImg = timerBarFillObj.GetComponent<Image>();
            timerBarFillImg.type = Image.Type.Filled;
            timerBarFillImg.fillMethod = Image.FillMethod.Horizontal;
            timerBarFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            timerBarFillImg.fillAmount = 1f;

            Text phaseBannerText = CreateLabel("PhaseBannerText", peckPanel.transform, "Chạm giữ để bay lên, thả tay lượn xuống — né Mây Sét & Gai!", 25, TextAnchor.MiddleCenter, builtinFont);
            phaseBannerText.fontStyle = FontStyle.Bold;
            RectTransform pbRt = phaseBannerText.rectTransform;
            pbRt.anchorMin = new Vector2(0f, 1f);
            pbRt.anchorMax = new Vector2(1f, 1f);
            pbRt.pivot = new Vector2(0.5f, 1f);
            pbRt.anchoredPosition = new Vector2(0f, -206f);
            pbRt.sizeDelta = new Vector2(-40f, 50f);

            // Vùng bay hoàng hôn toàn khung (có RectMask2D và nhận chạm giữ bay)
            GameObject peckPlayArea = CreatePanel("PeckPlayArea", peckPanel.transform, new Color(0.46f, 0.22f, 0.52f, 1f), raycastTarget: true);
            RectTransform peckPlayRect = peckPlayArea.GetComponent<RectTransform>();
            peckPlayRect.anchorMin = Vector2.zero;
            peckPlayRect.anchorMax = Vector2.one;
            peckPlayRect.offsetMin = new Vector2(20f, 24f);
            peckPlayRect.offsetMax = new Vector2(-20f, -262f);
            peckPlayArea.AddComponent<RectMask2D>();
            peckPlayArea.AddComponent<SkyGlideTouchPad>();

            // Chim sẻ 3D bay lượn (kích thước đồng bộ với Runner)
            GameObject peckBirdObj = CreateUiObject("PeckBird", peckPlayArea.transform);
            RectTransform peckBirdRect = peckBirdObj.GetComponent<RectTransform>();
            peckBirdRect.anchorMin = new Vector2(0.5f, 0.5f);
            peckBirdRect.anchorMax = new Vector2(0.5f, 0.5f);
            peckBirdRect.pivot = new Vector2(0.5f, 0.5f);
            peckBirdRect.anchoredPosition = new Vector2(-280f, 40f);
            peckBirdRect.sizeDelta = new Vector2(180f, 180f);
            peckBirdObj.AddComponent<RawImage>().raycastTarget = false;

            // Bảng tổng kết Quick Peck
            GameObject peckResultPanel = CreatePanel("PeckResultPanel", peckPanel.transform, new Color(0.08f, 0.12f, 0.20f, 0.96f), raycastTarget: true);
            RectTransform prPanelRect = peckResultPanel.GetComponent<RectTransform>();
            prPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
            prPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
            prPanelRect.pivot = new Vector2(0.5f, 0.5f);
            prPanelRect.anchoredPosition = Vector2.zero;
            prPanelRect.sizeDelta = new Vector2(860f, 520f);

            Text peckResultSummary = CreateLabel("PeckResultSummaryText", peckResultPanel.transform, "Hết giờ!", 34, TextAnchor.MiddleCenter, builtinFont);
            peckResultSummary.fontStyle = FontStyle.Bold;
            RectTransform prsRect = peckResultSummary.rectTransform;
            prsRect.anchorMin = new Vector2(0f, 0.38f);
            prsRect.anchorMax = new Vector2(1f, 0.94f);
            prsRect.offsetMin = new Vector2(36f, 12f);
            prsRect.offsetMax = new Vector2(-36f, -20f);

            GameObject peckBtnRow = CreateUiObject("PeckResultButtons", peckResultPanel.transform);
            RectTransform pbrRect = peckBtnRow.GetComponent<RectTransform>();
            pbrRect.anchorMin = new Vector2(0f, 0f);
            pbrRect.anchorMax = new Vector2(1f, 0.34f);
            pbrRect.offsetMin = new Vector2(28f, 32f);
            pbrRect.offsetMax = new Vector2(-28f, -12f);

            HorizontalLayoutGroup pbrLayout = peckBtnRow.AddComponent<HorizontalLayoutGroup>();
            pbrLayout.spacing = 16f;
            pbrLayout.childControlWidth = true;
            pbrLayout.childControlHeight = true;
            pbrLayout.childForceExpandWidth = true;
            pbrLayout.childForceExpandHeight = true;

            Button peckPlayAgainBtn = CreateButton("BtnPeckPlayAgain", peckBtnRow.transform, "Chơi Lại", new Color(0.18f, 0.68f, 0.48f, 1f), 28, builtinFont, out _);
            Button peckBackMenuBtn = CreateButton("BtnPeckBackMenu", peckBtnRow.transform, "Đổi Game", new Color(0.76f, 0.50f, 0.20f, 1f), 28, builtinFont, out _);
            Button peckBackArBtn = CreateButton("BtnPeckBackAR", peckBtnRow.transform, "Về AR", new Color(0.24f, 0.56f, 0.90f, 1f), 28, builtinFont, out _);

            GameObject peckPausePanel = CreatePausePanel(
                "PeckPausePanel",
                peckPanel.transform,
                builtinFont,
                out Button pPauseResumeBtn,
                out Button pPauseRestartBtn,
                out Button pPauseMenuBtn,
                out Button pPauseExitBtn
            );

            resultPanel.SetActive(false);
            peckResultPanel.SetActive(false);
            runnerPausePanel.SetActive(false);
            peckPausePanel.SetActive(false);
            peckPanel.SetActive(false);
            runnerContentRoot.SetActive(false);
            menuPanel.SetActive(false);
            panelRoot.SetActive(false);

            GameObject sparrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Quirky Series Ultimate/FREE/Prefabs/Sparrow.prefab"
            );

            // Nối refs cho CatchFruitOverlayUI (Cozy Menu Hub + Tree Bounce)
            AssignObjectRef(miniGame, "hudController", hud);
            AssignObjectRef(miniGame, "petStats", petStats);
            AssignObjectRef(miniGame, "placementController", placer);
            AssignObjectRef(miniGame, "sparrowPrefab", sparrowPrefab);
            AssignObjectRef(miniGame, "menuPanel", menuPanel);
            AssignObjectRef(miniGame, "menuHintText", menuHintText);
            AssignObjectRef(miniGame, "menuStatusText", menuStatusText);
            AssignObjectRef(miniGame, "playRunnerButton", playRunnerBtn);
            AssignObjectRef(miniGame, "runnerInfoText", runnerInfoText);
            AssignObjectRef(miniGame, "runnerBestTagText", runnerBestTagText);
            AssignObjectRef(miniGame, "playQuickPeckButton", playQuickPeckBtn);
            AssignObjectRef(miniGame, "quickPeckInfoText", quickPeckInfoText);
            AssignObjectRef(miniGame, "quickPeckBestTagText", quickPeckBestTagText);
            AssignObjectRef(miniGame, "menuBackToArButton", menuBackBtn);
            AssignObjectRef(miniGame, "runnerContentRoot", runnerContentRoot);
            AssignObjectRef(miniGame, "quickPeckUI", quickPeck);
            AssignObjectRef(miniGame, "panelRoot", panelRoot);
            AssignObjectRef(miniGame, "safeAreaRoot", safeRect);
            AssignObjectRef(miniGame, "playAreaRect", playAreaRect);
            AssignObjectRef(miniGame, "groundRect", groundRect);
            AssignObjectRef(miniGame, "runnerBirdRect", birdRect);
            AssignObjectRef(miniGame, "timerText", timerText);
            AssignObjectRef(miniGame, "scoreText", scoreText);
            AssignObjectRef(miniGame, "rewardText", rewardText);
            AssignObjectRef(miniGame, "closeHeaderButton", closeBtn);
            AssignObjectRef(miniGame, "pausePanel", runnerPausePanel);
            AssignObjectRef(miniGame, "pauseResumeButton", rPauseResumeBtn);
            AssignObjectRef(miniGame, "pauseRestartButton", rPauseRestartBtn);
            AssignObjectRef(miniGame, "pauseMenuButton", rPauseMenuBtn);
            AssignObjectRef(miniGame, "pauseExitArButton", rPauseExitBtn);
            AssignObjectRef(miniGame, "resultPanel", resultPanel);
            AssignObjectRef(miniGame, "resultSummaryText", resultSummary);
            AssignObjectRef(miniGame, "playAgainButton", playAgainBtn);
            AssignObjectRef(miniGame, "runnerBackToMenuButton", runnerBackToMenuBtn);
            AssignObjectRef(miniGame, "backToArButton", backToArBtn);

            SerializedObject mgSo = new SerializedObject(miniGame);
            SerializedProperty bounceHeartsProp = mgSo.FindProperty("ballHeartIcons");
            if (bounceHeartsProp != null)
            {
                bounceHeartsProp.arraySize = 3;
                for (int i = 0; i < 3; i++)
                {
                    bounceHeartsProp.GetArrayElementAtIndex(i).objectReferenceValue = bounceHeartImgs[i];
                }
                mgSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Nối refs cho QuickPeckMiniGameUI
            AssignObjectRef(quickPeck, "petStats", petStats);
            AssignObjectRef(quickPeck, "sparrowPrefab", sparrowPrefab);
            AssignObjectRef(quickPeck, "panelRoot", peckPanel);
            AssignObjectRef(quickPeck, "timerText", peckTimerText);
            AssignObjectRef(quickPeck, "scoreText", peckScoreText);
            AssignObjectRef(quickPeck, "comboText", peckComboText);
            AssignObjectRef(quickPeck, "rewardText", peckRewardText);
            AssignObjectRef(quickPeck, "phaseBannerText", phaseBannerText);
            AssignObjectRef(quickPeck, "timerBarFill", timerBarFillImg);
            AssignObjectRef(quickPeck, "closeHeaderButton", peckCloseBtn);
            AssignObjectRef(quickPeck, "pausePanel", peckPausePanel);
            AssignObjectRef(quickPeck, "pauseResumeButton", pPauseResumeBtn);
            AssignObjectRef(quickPeck, "pauseRestartButton", pPauseRestartBtn);
            AssignObjectRef(quickPeck, "pauseMenuButton", pPauseMenuBtn);
            AssignObjectRef(quickPeck, "pauseExitArButton", pPauseExitBtn);
            AssignObjectRef(quickPeck, "playAreaRect", peckPlayRect);
            AssignObjectRef(quickPeck, "peckBirdRect", peckBirdRect);
            AssignObjectRef(quickPeck, "resultPanel", peckResultPanel);
            AssignObjectRef(quickPeck, "resultSummaryText", peckResultSummary);
            AssignObjectRef(quickPeck, "playAgainButton", peckPlayAgainBtn);
            AssignObjectRef(quickPeck, "backToMenuButton", peckBackMenuBtn);
            AssignObjectRef(quickPeck, "backToArButton", peckBackArBtn);

            SerializedObject qpSo = new SerializedObject(quickPeck);
            SerializedProperty heartsProp = qpSo.FindProperty("heartIcons");
            if (heartsProp != null)
            {
                heartsProp.arraySize = 3;
                for (int i = 0; i < 3; i++)
                {
                    heartsProp.GetArrayElementAtIndex(i).objectReferenceValue = heartImgs[i];
                }
                qpSo.ApplyModifiedPropertiesWithoutUndo();
            }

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

        private static Image CreateIconImage(string name, Transform parent, Vector2 anchoredPos, Vector2 anchorPoint, Vector2 size)
        {
            GameObject iconObj = CreateUiObject(name, parent);
            RectTransform rt = iconObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorPoint;
            rt.anchorMax = anchorPoint;
            rt.pivot = anchorPoint;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = iconObj.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static Button CreateButtonWithIcon(
            string name,
            Transform parent,
            string label,
            Color bgColor,
            int fontSize,
            Font font,
            out Image iconImage,
            out Text labelText)
        {
            GameObject go = CreatePanel(name, parent, bgColor, raycastTarget: true);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            iconImage = CreateIconImage("Icon", go.transform, new Vector2(18f, 0f), new Vector2(0f, 0.5f), new Vector2(46f, 46f));

            labelText = CreateLabel("Label", go.transform, label, fontSize, TextAnchor.MiddleCenter, font);
            labelText.fontStyle = FontStyle.Bold;
            RectTransform lblRt = labelText.rectTransform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(68f, 6f);
            lblRt.offsetMax = new Vector2(-10f, -6f);
            return btn;
        }

        private static Button CreateCozyGameCard(
            string cardName,
            Transform parent,
            string iconObjName,
            string playBtnName,
            string titleStr,
            string descStr,
            string costTagStr,
            string bestTagStr,
            Color cardBgColor,
            Color iconCircleColor,
            Color costPillColor,
            Color playBtnColor,
            Font font,
            out Text descLabel,
            out Text bestTagLabel)
        {
            GameObject card = CreatePanel(cardName, parent, cardBgColor, raycastTarget: false);

            // Cột trái: Vòng tròn huy hiệu chứa Icon lớn
            GameObject circle = CreatePanel("IconCircle", card.transform, iconCircleColor, raycastTarget: false);
            RectTransform cRt = circle.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0.5f);
            cRt.anchorMax = new Vector2(0f, 0.5f);
            cRt.pivot = new Vector2(0f, 0.5f);
            cRt.anchoredPosition = new Vector2(28f, 0f);
            cRt.sizeDelta = new Vector2(138f, 138f);

            CreateIconImage(iconObjName, circle.transform, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(96f, 96f));

            // Cột giữa: Tên game + Mô tả + Hàng 2 Tag (-No & Kỷ lục)
            Text title = CreateLabel("CardTitle", card.transform, titleStr, 31, TextAnchor.MiddleLeft, font);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.92f, 0.54f, 1f);
            RectTransform tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.offsetMin = new Vector2(190f, -86f);
            tRt.offsetMax = new Vector2(-224f, -26f);

            descLabel = CreateLabel("CardDesc", card.transform, descStr, 23, TextAnchor.MiddleLeft, font);
            descLabel.color = new Color(0.92f, 0.96f, 1f, 0.92f);
            RectTransform dRt = descLabel.rectTransform;
            dRt.anchorMin = new Vector2(0f, 0.34f);
            dRt.anchorMax = new Vector2(1f, 0.72f);
            dRt.offsetMin = new Vector2(190f, 0f);
            dRt.offsetMax = new Vector2(-224f, 0f);

            GameObject tagRow = CreateUiObject("TagRow", card.transform);
            RectTransform trRt = tagRow.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 0f);
            trRt.anchorMax = new Vector2(1f, 0f);
            trRt.pivot = new Vector2(0f, 0f);
            trRt.offsetMin = new Vector2(190f, 28f);
            trRt.offsetMax = new Vector2(-224f, 80f);

            HorizontalLayoutGroup tHlg = tagRow.AddComponent<HorizontalLayoutGroup>();
            tHlg.spacing = 14f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = true;
            tHlg.childForceExpandHeight = true;

            GameObject costPill = CreatePanel("TagPillCost", tagRow.transform, costPillColor, raycastTarget: false);
            Text costTxt = CreateLabel("CostTagText", costPill.transform, costTagStr, 21, TextAnchor.MiddleCenter, font);
            costTxt.fontStyle = FontStyle.Bold;
            StretchFull(costTxt.rectTransform, 6f);

            GameObject bestPill = CreatePanel("TagPillBest", tagRow.transform, new Color(0.14f, 0.24f, 0.38f, 0.92f), raycastTarget: false);
            bestTagLabel = CreateLabel("BestTagText", bestPill.transform, bestTagStr, 21, TextAnchor.MiddleCenter, font);
            bestTagLabel.fontStyle = FontStyle.Bold;
            bestTagLabel.color = new Color(1f, 0.90f, 0.44f, 1f);
            StretchFull(bestTagLabel.rectTransform, 6f);

            // Cột phải: Nút CHƠI nổi khối glossy 3D tách bạch
            Button playBtn = CreateButton(playBtnName, card.transform, "CHƠI", playBtnColor, 30, font, out _);
            RectTransform pbRt = playBtn.GetComponent<RectTransform>();
            pbRt.anchorMin = new Vector2(1f, 0.5f);
            pbRt.anchorMax = new Vector2(1f, 0.5f);
            pbRt.pivot = new Vector2(1f, 0.5f);
            pbRt.anchoredPosition = new Vector2(-26f, 0f);
            pbRt.sizeDelta = new Vector2(178f, 102f);

            return playBtn;
        }

        private static GameObject CreatePausePanel(
            string panelName,
            Transform parent,
            Font font,
            out Button resumeBtn,
            out Button restartBtn,
            out Button menuBtn,
            out Button exitArBtn)
        {
            GameObject overlay = CreatePanel(panelName, parent, new Color(0.03f, 0.06f, 0.12f, 0.78f), raycastTarget: true);
            StretchFull(overlay.GetComponent<RectTransform>());

            GameObject card = CreatePanel("PauseCard", overlay.transform, new Color(0.10f, 0.15f, 0.24f, 0.98f), raycastTarget: true);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(720f, 680f);

            Text title = CreateLabel("PauseTitle", card.transform, "TẠM DỪNG", 40, TextAnchor.MiddleCenter, font);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.86f, 0.32f, 1f);
            RectTransform tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -24f);
            tRt.sizeDelta = new Vector2(0f, 74f);

            GameObject btnList = CreateUiObject("PauseButtons", card.transform);
            RectTransform blRt = btnList.GetComponent<RectTransform>();
            blRt.anchorMin = Vector2.zero;
            blRt.anchorMax = Vector2.one;
            blRt.offsetMin = new Vector2(48f, 40f);
            blRt.offsetMax = new Vector2(-48f, -116f);

            VerticalLayoutGroup vlg = btnList.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 22f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            resumeBtn = CreateButton("BtnResume", btnList.transform, "Tiếp tục chơi", new Color(0.18f, 0.68f, 0.48f, 1f), 30, font, out _);
            restartBtn = CreateButton("BtnPauseRestart", btnList.transform, "Chơi lại từ đầu", new Color(0.24f, 0.56f, 0.90f, 1f), 30, font, out _);
            menuBtn = CreateButton("BtnPauseMenu", btnList.transform, "Đổi trò chơi khác", new Color(0.78f, 0.52f, 0.20f, 1f), 30, font, out _);
            exitArBtn = CreateButton("BtnPauseExitAR", btnList.transform, "Thoát về AR", new Color(0.76f, 0.28f, 0.32f, 1f), 30, font, out _);

            return overlay;
        }

        private static void CreateStatBlock(
            string name,
            Transform parent,
            string iconObjName,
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

            CreateIconImage(iconObjName, block.transform, new Vector2(0f, -3f), new Vector2(0f, 1f), new Vector2(26f, 26f));

            valueText = CreateLabel("ValueText", block.transform, initialLabel, 22, TextAnchor.MiddleLeft, font);
            valueText.fontStyle = FontStyle.Bold;
            RectTransform labelRect = valueText.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 1f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.anchoredPosition = new Vector2(16f, 0f);
            labelRect.sizeDelta = new Vector2(-32f, 34f);

            GameObject sliderObj = CreateUiObject("Slider", block.transform);
            RectTransform sliderRect = sliderObj.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0f, 0f);
            sliderRect.anchorMax = new Vector2(1f, 0f);
            sliderRect.pivot = new Vector2(0.5f, 0f);
            sliderRect.anchoredPosition = new Vector2(0f, 6f);
            sliderRect.sizeDelta = new Vector2(0f, 26f);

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
