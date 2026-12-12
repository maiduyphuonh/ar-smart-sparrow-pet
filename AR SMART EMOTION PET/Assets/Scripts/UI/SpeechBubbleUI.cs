using System.Collections;
using TMPro;
using UnityEngine;

namespace ARSmartPet.UI
{
    /// <summary>
    /// Bóng thoại 3D (World-Space Canvas) lơ lửng trên đầu chú chim sẻ, tự xoay mặt về phía Camera AR.
    /// </summary>
    public class SpeechBubbleUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private CanvasGroup canvasGroup;

        private Transform _camTransform;
        private Coroutine _hideRoutine;
        private Vector3 _initialScale;

        private void Awake()
        {
            if (Camera.main != null)
            {
                _camTransform = Camera.main.transform;
            }
            _initialScale = transform.localScale;
            if (_initialScale == Vector3.zero) _initialScale = Vector3.one * 0.0015f;
            _initialScale *= 1.32f;

            if (messageText != null)
            {
                messageText.fontSize = Mathf.Max(messageText.fontSize, 32f);
                messageText.fontStyle |= TMPro.FontStyles.Bold;
            }

            HideImmediate();
        }

        private void LateUpdate()
        {
            if (_camTransform == null && Camera.main != null)
            {
                _camTransform = Camera.main.transform;
            }

            if (_camTransform != null && gameObject.activeSelf)
            {
                // Billboard khóa trục Y để bóng thoại luôn thẳng đứng hướng về phía người dùng
                Vector3 dir = _camTransform.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(-dir.normalized, Vector3.up);
                }
            }
        }

        public void Show(string text, float duration = 4.2f)
        {
            if (string.IsNullOrEmpty(text)) return;

            gameObject.SetActive(true);
            if (messageText != null) messageText.text = text;
            if (canvasGroup != null) canvasGroup.alpha = 1f;

            if (_hideRoutine != null) StopCoroutine(_hideRoutine);
            _hideRoutine = StartCoroutine(ShowAndHideRoutine(duration));
        }

        public void HideImmediate()
        {
            if (_hideRoutine != null) StopCoroutine(_hideRoutine);
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            transform.localScale = Vector3.zero;
        }

        private IEnumerator ShowAndHideRoutine(float duration)
        {
            // Scale pop mượt: 0 -> 1.1 -> 1.0
            float t = 0f;
            while (t < 0.15f)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / 0.15f);
                transform.localScale = _initialScale * Mathf.Lerp(0f, 1.1f, p);
                yield return null;
            }
            transform.localScale = _initialScale;

            yield return new WaitForSeconds(duration);

            // Thu nhỏ biến mất
            t = 0f;
            while (t < 0.15f)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / 0.15f);
                transform.localScale = _initialScale * (1f - p);
                yield return null;
            }
            HideImmediate();
        }
    }
}
