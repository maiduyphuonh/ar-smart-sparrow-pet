using System.Collections.Generic;
using UnityEngine;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Điều khiển biểu cảm mắt trên Layer 1 (Shapekey Layer) của AC_Sparrow.controller
    /// </summary>
    public class FaceShapekeyController : MonoBehaviour
    {
        private Animator _animator;
        private const int SHAPEKEY_LAYER = 1;
        private static readonly int EyesBlinkHash = Animator.StringToHash("Eyes_Blink");

        private static readonly Dictionary<string, string> EyeMap = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "happy", "Eyes_Happy" },
            { "sad", "Eyes_Sad" },
            { "cry", "Eyes_Cry" },
            { "sleep", "Eyes_Sleep" },
            { "sleepy", "Eyes_Sleep" },
            { "excited", "Eyes_Excited" },
            { "blink", "Eyes_Blink" },
            { "annoyed", "Eyes_Annoyed" },
            { "comfort", "Eyes_Sad" },
            { "spin", "Eyes_Spin" },
            { "dizzy", "Eyes_Spin" },
            { "dead", "Eyes_Dead" },
            { "trauma", "Eyes_Trauma" },
            { "shrink", "Eyes_Shrink" },
            { "squint", "Eyes_Squint" },
            { "rabid", "Eyes_Rabid" },
            { "sweat", "Sweat_L" },
            { "teardrop", "Teardrop_L" },
            { "lookup", "Eyes_LookUp" },
            { "lookdown", "Eyes_LookDown" }
        };

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
        }

        public void SetShape(string eyeOrMoodName)
        {
            if (_animator == null || string.IsNullOrEmpty(eyeOrMoodName)) return;

            string stateName = EyeMap.TryGetValue(eyeOrMoodName, out string mapped) ? mapped : eyeOrMoodName;
            int hash = Animator.StringToHash(stateName);

            if (_animator.layerCount > SHAPEKEY_LAYER && _animator.HasState(SHAPEKEY_LAYER, hash))
            {
                _animator.CrossFadeInFixedTime(hash, 0.15f, SHAPEKEY_LAYER, 0f);
            }
        }

        public void ResetToBlink()
        {
            if (_animator == null || _animator.layerCount <= SHAPEKEY_LAYER) return;
            _animator.CrossFadeInFixedTime(EyesBlinkHash, 0.15f, SHAPEKEY_LAYER, 0f);
        }
    }
}
