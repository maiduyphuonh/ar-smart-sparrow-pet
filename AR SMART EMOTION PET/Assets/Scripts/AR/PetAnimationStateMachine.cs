using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARSmartPet.AR
{
    /// <summary>
    /// Điều khiển trạng thái chuyển động thân thể (Layer 0) và tự động quay về Idle_A
    /// mà không cần chỉnh sửa AC_Sparrow.controller gốc.
    /// </summary>
    public class PetAnimationStateMachine : MonoBehaviour
    {
        public event Action<string> OnAnimFinished;

        private Animator _animator;
        private FaceShapekeyController _faceController;

        private const int BASE_LAYER = 0;
        private static readonly int IdleHash = Animator.StringToHash("Idle_A");

        private float _actionTimer = 0f;
        private string _currentAction = "Idle_A";
        private bool _isPlayingAction = false;

        public bool IsPlayingAction => _isPlayingAction;
        public string CurrentAction => _currentAction;

        private static readonly Dictionary<string, string> ActionMap = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "idle", "Idle_A" },
            { "idle_b", "Idle_B" },
            { "idle_c", "Idle_C" },
            { "happy", "Bounce" },
            { "excited", "Jump" },
            { "sad", "Idle_B" },
            { "comfort", "Bounce" },
            { "eat", "Eat" },
            { "eating", "Eat" },
            { "play", "Jump" },
            { "jump", "Jump" },
            { "sleep", "Sit" },
            { "sleepy", "Sit" },
            { "sit", "Sit" },
            { "react", "Clicked" },
            { "clicked", "Clicked" },
            { "walk", "Walk" },
            { "run", "Run" },
            { "roll", "Roll" },
            { "spin", "Spin" },
            { "fly", "Fly" },
            { "hit", "Hit" },
            { "death", "Death" },
            { "fear", "Fear" },
            { "attack", "Attack" },
            { "swim", "Swim" }
        };

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            _faceController = GetComponent<FaceShapekeyController>();
        }

        private void Update()
        {
            if (!_isPlayingAction) return;

            _actionTimer -= Time.deltaTime;
            if (_actionTimer <= 0f)
            {
                ReturnToIdle();
            }
        }

        public void Play(string actionTag, float holdSeconds = 2.5f, bool loopAsIdle = false)
        {
            if (_animator == null || string.IsNullOrEmpty(actionTag)) return;

            string stateName = ActionMap.TryGetValue(actionTag, out string mapped) ? mapped : actionTag;
            int hash = Animator.StringToHash(stateName);

            if (_animator.HasState(BASE_LAYER, hash))
            {
                _animator.CrossFadeInFixedTime(hash, 0.15f, BASE_LAYER, 0f);
                _currentAction = stateName;

                // Nếu là trạng thái nghỉ (Idle_A/Idle_B/Sit) thì giữ nguyên cho đến khi có tương tác mới
                if (!loopAsIdle && !stateName.StartsWith("Idle"))
                {
                    _actionTimer = holdSeconds;
                    _isPlayingAction = true;
                }
                else
                {
                    _isPlayingAction = false;
                }
            }
        }

        public void ReturnToIdle()
        {
            string finishedAction = _currentAction;
            _isPlayingAction = false;
            _currentAction = "Idle_A";

            if (_animator != null)
            {
                _animator.CrossFadeInFixedTime(IdleHash, 0.25f, BASE_LAYER, 0f);
            }

            if (_faceController != null)
            {
                _faceController.ResetToBlink();
            }

            OnAnimFinished?.Invoke(finishedAction);
        }
    }
}
