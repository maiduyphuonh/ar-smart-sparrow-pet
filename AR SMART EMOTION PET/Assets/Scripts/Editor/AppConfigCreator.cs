#if UNITY_EDITOR
using System.IO;
using ARSmartPet.AR;
using ARSmartPet.Cloud;
using ARSmartPet.Core;
using ARSmartPet.Net;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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

            EditorUtility.FocusProjectWindow();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            return asset;
        }

        [MenuItem("ARSmartPet/2. Setup N2 AppServices in Current Scene")]
        public static void SetupN2AppServicesInScene()
        {
            AppConfig config = CreateOrSelectAppConfig();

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

            // Gán tham chiếu AppConfig qua SerializedObject
            AssignConfig(backend, config);
            AssignConfig(firebase, config);

            EditorSceneManager.MarkSceneDirty(servicesObj.scene);
            Selection.activeObject = config;
            Debug.Log("[ARSmartPet] Đã gắn AppServices (BackendClient + FirebaseRestClient) và liên kết AppConfig.asset! Nhớ bấm Cmd+S để lưu Scene.");
        }

        [MenuItem("ARSmartPet/3. Setup N3 ARFoodScanner in Current Scene")]
        public static void SetupN3FoodScannerInScene()
        {
            // Đảm bảo AppServices, BackendClient và FirebaseRestClient đã tồn tại
            SetupN2AppServicesInScene();

            GameObject servicesObj = GameObject.Find("AppServices");
            if (servicesObj == null)
            {
                Debug.LogWarning("[ARSmartPet] Không tìm thấy AppServices trong Scene.");
                return;
            }

            ARFoodScanner scanner = servicesObj.GetComponent<ARFoodScanner>();
            if (scanner == null)
            {
                scanner = Undo.AddComponent<ARFoodScanner>(servicesObj);
            }

            ARCameraManager arCam = Object.FindFirstObjectByType<ARCameraManager>();
            BackendClient backend = servicesObj.GetComponent<BackendClient>();
            FirebaseRestClient firebase = servicesObj.GetComponent<FirebaseRestClient>();

            AssignObjectRef(scanner, "arCameraManager", arCam);
            AssignObjectRef(scanner, "backendClient", backend);
            AssignObjectRef(scanner, "firebaseClient", firebase);

            EditorSceneManager.MarkSceneDirty(servicesObj.scene);
            Selection.activeGameObject = servicesObj;
            EditorGUIUtility.PingObject(servicesObj);

            Debug.Log(
                $"[ARSmartPet] Đã gắn ARFoodScanner lên AppServices! ARCameraManager={(arCam != null ? arCam.name : "CHƯA TÌM THẤY")}. Nhớ bấm Cmd+S để lưu Scene."
            );
        }

        private static void AssignConfig(Object target, AppConfig config)
        {
            AssignObjectRef(target, "config", config);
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
