using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class PetChatController : MonoBehaviour
{
    [Header("Server API Configuration")]
    [Tooltip("Địa chỉ Backend Docker. Khi test trong Unity Editor để localhost:8000. Khi test trên iPhone thật, đổi thành IP mạng WiFi của máy tính (ví dụ: http://192.168.1.5:8000)")]
    public string serverUrl = "http://127.0.0.1:8000/api/v1/chat";

    [Header("Tham chiếu Thú cưng")]
    [Tooltip("Để trống nếu thú cưng được sinh ra tự động từ AR")]
    public Animator petAnimator;

    [Header("Trạng thái phản hồi từ DeepSeek")]
    [TextArea(2, 5)]
    public string lastReply = "Chíp chíp! Chào bạn, hãy nói chuyện với mình nhé!";
    public string lastEmotion = "happy";

    [Serializable]
    private class ChatPayload
    {
        public string message;
    }

    [Serializable]
    private class ChatResult
    {
        public string reply;
        public string emotion;
        public string animation;
        public string eyes;
    }

    /// <summary>
    /// Gửi tin nhắn từ người dùng đến DeepSeek AI
    /// </summary>
    public void SendMessageToPet(string userText)
    {
        if (string.IsNullOrEmpty(userText)) return;
        StartCoroutine(PostChatRoutine(userText));
    }

    private IEnumerator PostChatRoutine(string userText)
    {
        ChatPayload payload = new ChatPayload { message = userText };
        string jsonBody = JsonUtility.ToJson(payload);

        using (UnityWebRequest request = new UnityWebRequest(serverUrl, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("[PetChat] Lỗi kết nối Server: " + request.error);
                lastReply = "Chíp chíp! Hình như server đang bận một chút, mình vẫn ở đây với bạn nè!";
            }
            else
            {
                string jsonResponse = request.downloadHandler.text;
                Debug.Log("[PetChat] Phản hồi từ DeepSeek: " + jsonResponse);

                try
                {
                    ChatResult res = JsonUtility.FromJson<ChatResult>(jsonResponse);
                    lastReply = res.reply;
                    lastEmotion = res.emotion;

                    // Kích hoạt cử động và biểu cảm chú chim sẻ
                    ApplyPetAction(res.animation, res.eyes);
                }
                catch (Exception e)
                {
                    Debug.LogError("[PetChat] Lỗi đọc JSON: " + e.Message);
                }
            }
        }
    }

    /// <summary>
    /// Kích hoạt Animation tương ứng cho chú chim sẻ
    /// </summary>
    private void ApplyPetAction(string animationName, string eyeName)
    {
        // Tự động tìm Animator nếu chưa gán
        if (petAnimator == null)
        {
            GameObject pet = GameObject.FindWithTag("Player");
            if (pet == null) pet = GameObject.Find("Sparrow");
            if (pet != null) petAnimator = pet.GetComponentInChildren<Animator>();
        }

        if (petAnimator != null)
        {
            if (!string.IsNullOrEmpty(animationName))
            {
                petAnimator.Play(animationName);
            }

            if (!string.IsNullOrEmpty(eyeName))
            {
                petAnimator.Play(eyeName);
            }
        }
    }

    // Giao diện test nhanh trực tiếp trên màn hình (để bạn bấm thử ngay không cần gõ)
    private void OnGUI()
    {
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 14 };
        GUIStyle btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 13 };

        // Hộp thoại hiển thị câu nói của chú chim
        GUI.Box(new Rect(20, 20, Screen.width - 40, 70), "🐦 Pip (DeepSeek AI): " + lastReply, boxStyle);

        // Nút test 1: Tâm sự buồn
        if (GUI.Button(new Rect(20, 100, 150, 40), "Nói: 'Hôm nay buồn quá'", btnStyle))
        {
            SendMessageToPet("Hôm nay tôi mệt và buồn quá bạn ơi");
        }

        // Nút test 2: Khen ngợi vui vẻ
        if (GUI.Button(new Rect(180, 100, 150, 40), "Nói: 'Chào chim sẻ cute'", btnStyle))
        {
            SendMessageToPet("Chào Pip, hôm nay bạn trông đáng yêu thế!");
        }

        // Nút test 3: Cho ăn
        if (GUI.Button(new Rect(340, 100, 150, 40), "Nói: 'Ăn táo nhé'", btnStyle))
        {
            SendMessageToPet("Mình vừa cho bạn một quả táo ngon nè");
        }
    }
}
