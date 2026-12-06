using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.UI
{
    /// <summary>登录界面：本地模式直接进入；联网模式连接服务器并登录。</summary>
    public sealed class LoginScreen : MonoBehaviour
    {
        private const string DefaultServerUrl = "ws://127.0.0.1:7777/ws";

        public InputField nicknameInput;
        public InputField serverInput;
        public Button localButton;
        public Button onlineButton;
        public Text statusText;

        private bool busy;

        private void Awake()
        {
            if (localButton != null) localButton.onClick.AddListener(EnterLocal);
            if (onlineButton != null) onlineButton.onClick.AddListener(EnterOnline);
        }

        private void Start()
        {
            string savedName = PlayerPrefs.GetString("topdown.nickname", string.Empty);
            if (nicknameInput != null && !string.IsNullOrEmpty(savedName)) nicknameInput.text = savedName;

            string savedServer = PlayerPrefs.GetString("topdown.server", DefaultServerUrl);
            if (serverInput != null)
            {
                serverInput.characterLimit = 128;
                serverInput.text = savedServer;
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
            if (busy) return;

            string nickname = ReadNickname();
            PlayerPrefs.SetString("topdown.nickname", nickname);
            PlayerPrefs.Save();

            ISessionService session;
            if (ServiceLocator.TryGet<ISessionService>(out session)) session.BeginLocal(nickname);

            IGameFlow flow;
            if (ServiceLocator.TryGet<IGameFlow>(out flow)) flow.SwitchTo(GameMode.MainMenu);
        }

        private async void EnterOnline()
        {
            if (busy) return;

            string nickname = ReadNickname();
            string url = ReadServerUrl();
            PlayerPrefs.SetString("topdown.nickname", nickname);
            PlayerPrefs.SetString("topdown.server", url);
            PlayerPrefs.Save();

            ISessionService session;
            INetworkService network;
            if (!ServiceLocator.TryGet<ISessionService>(out session) ||
                !ServiceLocator.TryGet<INetworkService>(out network))
            {
                SetStatus("网络服务未初始化");
                return;
            }

            busy = true;
            SetButtons(false);
            SetStatus("连接服务器中...");

            bool success = false;
            try
            {
                success = await network.ConnectAndLoginAsync(url, nickname);
            }
            catch (Exception exception)
            {
                SetStatus("连接异常：" + exception.Message);
            }

            busy = false;
            SetButtons(true);

            if (!success)
            {
                SetStatus("连接失败，请确认服务器已启动（" + url + "）");
                return;
            }

            session.BeginOnline(nickname, network.PlayerId);
            SetStatus("已登录，进入大厅...");

            IGameFlow flow;
            if (ServiceLocator.TryGet<IGameFlow>(out flow)) flow.SwitchTo(GameMode.MainMenu);
        }

        private string ReadNickname()
        {
            string nickname = nicknameInput != null ? nicknameInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(nickname)) nickname = "Player" + UnityEngine.Random.Range(1000, 9999);
            return nickname;
        }

        private string ReadServerUrl()
        {
            string url = serverInput != null ? serverInput.text.Trim() : string.Empty;
            return string.IsNullOrEmpty(url) ? DefaultServerUrl : url;
        }

        private void SetButtons(bool enabled)
        {
            if (localButton != null) localButton.interactable = enabled;
            if (onlineButton != null) onlineButton.interactable = enabled;
        }

        private void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
        }
    }
}
