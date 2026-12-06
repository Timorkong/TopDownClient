using UnityEngine;
using UnityEngine.UI;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.UI
{
    /// <summary>登录界面：选择本地模式或联网模式。</summary>
    public sealed class LoginScreen : MonoBehaviour
    {
        public InputField nicknameInput;
        public Button localButton;
        public Button onlineButton;
        public Text statusText;

        private void Awake()
        {
            if (localButton != null) localButton.onClick.AddListener(EnterLocal);
            if (onlineButton != null) onlineButton.onClick.AddListener(EnterOnline);
        }

        private void Start()
        {
            string saved = PlayerPrefs.GetString("topdown.nickname", string.Empty);
            if (nicknameInput != null && !string.IsNullOrEmpty(saved))
            {
                nicknameInput.text = saved;
            }

            SetStatus("选择运行模式");
        }

        private void OnDestroy()
        {
            if (localButton != null) localButton.onClick.RemoveListener(EnterLocal);
            if (onlineButton != null) onlineButton.onClick.RemoveListener(EnterOnline);
        }

        private void EnterLocal()
        {
            string nickname = ReadNickname();
            PlayerPrefs.SetString("topdown.nickname", nickname);
            PlayerPrefs.Save();

            ISessionService session;
            if (ServiceLocator.TryGet<ISessionService>(out session))
            {
                session.BeginLocal(nickname);
            }

            IGameFlow flow;
            if (ServiceLocator.TryGet<IGameFlow>(out flow))
            {
                flow.SwitchTo(GameMode.MainMenu);
            }
        }

        private void EnterOnline()
        {
            // 联网登录/房间在 M2 接入；这里先给出明确提示，避免误以为已连接。
            SetStatus("联网模式开发中：M2 接入服务器与房间");
        }

        private string ReadNickname()
        {
            string nickname = nicknameInput != null ? nicknameInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(nickname))
            {
                nickname = "Player" + Random.Range(1000, 9999);
            }

            return nickname;
        }

        private void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
        }
    }
}
