#if UNITY_EDITOR
using System.IO;
using ARSmartPet.AR;
using ARSmartPet.Cloud;
using ARSmartPet.Core;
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

            ChatPanelUI[] remaining = Object.FindObjectsByType<ChatPanelUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < remaining.Length; i++)
            {
                if (remaining[i] == null) continue;
                AssignBool(remaining[i], "showQuickTestOverlay", false);
                remaining[i].enabled = false;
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
