using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
#endif

public class ARPlaceTest : MonoBehaviour
{
    [Header("3D Prefab to Spawn")]
    public GameObject objectToPlace;

    private ARRaycastManager raycastManager;
    private GameObject spawnedObject;
    private static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        #if ENABLE_INPUT_SYSTEM
        EnhancedTouchSupport.Enable();
        #endif
    }

    void OnDestroy()
    {
        #if ENABLE_INPUT_SYSTEM
        EnhancedTouchSupport.Disable();
        #endif
    }

    void Update()
    {
        Vector2 touchPosition = Vector2.zero;
        bool hasTouch = false;

        // 1. Nhận diện Touch theo New Input System của Unity 6
        #if ENABLE_INPUT_SYSTEM
        if (Touch.activeTouches.Count > 0)
        {
            var touch = Touch.activeTouches[0];
            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                touchPosition = touch.screenPosition;
                hasTouch = true;
            }
        }
        else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            touchPosition = Touchscreen.current.primaryTouch.position.ReadValue();
            hasTouch = true;
        }
        #endif

        // 2. Fallback cho hệ thống Touch cũ
        if (!hasTouch && Input.touchCount > 0)
        {
            var legacyTouch = Input.GetTouch(0);
            if (legacyTouch.phase == UnityEngine.TouchPhase.Began)
            {
                touchPosition = legacyTouch.position;
                hasTouch = true;
            }
        }

        // 3. Khi phát hiện chạm tay, bắn tia Raycast đặt vật thể
        if (hasTouch)
        {
            if (raycastManager != null && raycastManager.Raycast(touchPosition, hits, TrackableType.Planes))
            {
                Pose hitPose = hits[0].pose;

                if (spawnedObject == null)
                {
                    // Sinh ra khối 3D trên mặt bàn
                    spawnedObject = Instantiate(objectToPlace, hitPose.position, hitPose.rotation);
                }
                else
                {
                    // Di chuyển khối 3D tới điểm chạm mới
                    spawnedObject.transform.position = hitPose.position;
                }
            }
        }
    }
}
