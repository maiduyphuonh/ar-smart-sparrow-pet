using System;
using System.Collections;
using System.Text;
using ARSmartPet.AR;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ARSmartPet.UI
{
    /// <summary>
    /// Giao diện Chat AR của Phương: gửi tin nhắn tới DeepSeek Backend và điều khiển chú chim sẻ phản hồi.
    /// Hỗ trợ cả Canvas UI chính thức lẫn chế độ test nhanh trên iPhone/Editor.
    /// </summary>
    public class ChatPanelUI : MonoBehaviour
    {
        [Header("Backend Connection")]
        [Tooltip("Thay bằng IP Wi-Fi của máy Mac khi test trên iPhone thật (VD: http://192.168.1.5:8000/api/v1/chat)")]
        public string chatApiUrl = "http://127.0.0.1:8000/api/v1/chat";

        [Header("Canvas UI References (Tùy chọn)")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_InputField messageInput;
        [SerializeField] private Button sendButton;
        [SerializeField] private TMP_Text chatHistoryText;

        [Header("Chế độ Test Nhanh trên Màn Hình")]
        [SerializeField] private bool showQuickTestOverlay = true;

        private bool _isSending = false;
        private string _lastReply = "Chíp chíp! Chào bạn, hãy chạm vào mình hoặc trò chuyện nhé!";

        [Serializable]
        private class ChatPayload
        {
            public string message;
        }

        [Serializable]
        private class ChatResponse
        {
            public string reply;
            public string emotion;
            public string animation;
            public string eyes;
        }

        private void Awake()
        {
            if (sendButton != null)
            {
                sendButton.onClick.AddListener(OnSendButtonClicked);
            }
        }

        public void Open()
        {
            if (panelRoot != null) panelRoot.SetActive(true);
        }

        public void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void OnSendButtonClicked()
        {
            if (messageInput == null || string.IsNullOrWhiteSpace(messageInput.text)) return;
            string text = messageInput.text.Trim();
            messageInput.text = string.Empty;
            SendMessageToDeepSeek(text);
        }

        public void SendMessageToDeepSeek(string userText)
        {
            if (_isSending || string.IsNullOrEmpty(userText)) return;
            AppendBubble("Bạn", userText);
            StartCoroutine(PostChatRoutine(userText));
        }

        private IEnumerator PostChatRoutine(string userText)
        {
            _isSending = true;
            if (sendButton != null) sendButton.interactable = false;

            string jsonBody = JsonUtility.ToJson(new ChatPayload { message = userText });

            using (UnityWebRequest req = new UnityWebRequest(chatApiUrl, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 15;

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    // Fallback offline an toàn để không bao giờ đứng app khi demo
                    HandlePetResponse(new ChatResponse
                    {
                        reply = "Chíp chíp! Mình đang lắng nghe bạn đây, cố lên nhé!",
                        emotion = "comfort",
                        animation = "Bounce",
                        eyes = "Eyes_Happy"
                    });
                }
                else
                {
                    try
                    {
                        var res = JsonUtility.FromJson<ChatResponse>(req.downloadHandler.text);
                        HandlePetResponse(res);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[ChatPanelUI] Lỗi parse JSON: " + e.Message);
                    }
                }
            }

            _isSending = false;
            if (sendButton != null) sendButton.interactable = true;
        }

        private void HandlePetResponse(ChatResponse res)
        {
            if (res == null) return;
            _lastReply = res.reply;
            AppendBubble("Pip 🐦", res.reply);

            var pet = ARPetController.Instance;
            if (pet != null)
            {
                pet.LookAtCamera();
                pet.PlayAnim(res.animation, 2.5f);
                pet.SetEye(res.eyes);
                pet.Speak(res.reply, 3.5f);

                if (res.emotion == "happy" || res.emotion == "excited")
                {
                    pet.BurstHearts(10);
                }
                else if (res.emotion == "sad" || res.emotion == "comfort")
                {
                    pet.Shake();
                }
            }
        }

        private void AppendBubble(string sender, string text)
        {
            if (chatHistoryText != null)
            {
                chatHistoryText.text += $"\n<b>{sender}:</b> {text}";
            }
        }

        private void OnDisable()
        {
            ARPlacementController.ClearGuiBlockRect("ChatPanelUI");
        }

        // Các nút test nhanh giúp Phương test trực tiếp trên iPhone
        private void OnGUI()
        {
            if (!showQuickTestOverlay)
            {
                ARPlacementController.ClearGuiBlockRect("ChatPanelUI");
                return;
            }

            float w = Screen.width;
            ARPlacementController.SetGuiBlockRect("ChatPanelUI", new Rect(0f, 0f, w, 415f));
            GUIStyle boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 26, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            GUIStyle btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 24 };

            GUI.Box(new Rect(30, 80, w - 60, 140), "🐦 Pip: " + _lastReply, boxStyle);

            float btnW = (w - 90) / 3f;
            float btnY = 235;

            if (GUI.Button(new Rect(30, btnY, btnW, 80), "🍎 Cho Ăn", btnStyle))
            {
                if (ARPetController.Instance != null)
                {
                    ARPetController.Instance.FeedApple();
                    _lastReply = "Chíp chíp! Táo giòn ngọt quá!";
                }
            }

            if (GUI.Button(new Rect(45 + btnW, btnY, btnW, 80), "😄 Vui Vẻ", btnStyle))
            {
                SendMessageToDeepSeek("Hôm nay mình đạt điểm cao vui quá!");
            }

            if (GUI.Button(new Rect(60 + btnW * 2, btnY, btnW, 80), "😢 Buồn Bã", btnStyle))
            {
                SendMessageToDeepSeek("Hôm nay mình làm bài không tốt, buồn quá");
            }

            if (GUI.Button(new Rect(30, btnY + 95, 220, 65), "📍 Đặt lại chỗ", btnStyle))
            {
                var placer = FindFirstObjectByType<ARPlacementController>();
                if (placer != null)
                {
                    placer.ResetPlacement();
                    _lastReply = "Hãy quét mặt bàn và chạm để đặt mình ở chỗ mới nhé!";
                }
            }
        }
    }
}
