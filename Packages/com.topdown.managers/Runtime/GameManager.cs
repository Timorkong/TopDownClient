using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.Managers
{
    /// <summary>
    /// 游戏入口：启动装配 + 模式切换 + 场景加载（替代独立 Bootstrap 层）。
    /// 由 Enter 场景创建，DontDestroyOnLoad 跨场景保留。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameManager : MonoBehaviour, IGameContext, IGameFlow
    {
        public static GameManager Instance { get; private set; }

        public EventBus Events { get; internal set; }
        public IResourceService Resources { get; internal set; }
        public GameModeFlow ModeFlow { get; internal set; }

        public GameMode CurrentMode
        {
            get { return ModeFlow != null ? ModeFlow.CurrentMode : GameMode.Boot; }
        }

        public bool IsLoading
        {
            get { return ModeFlow != null && ModeFlow.IsLoading; }
        }

        private Coroutine transition;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            ServiceInstaller.Install(this);
        }

        private void Start()
        {
            SwitchTo(GameMode.Login);
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.F1)) SwitchTo(GameMode.Town);
            if (Input.GetKeyDown(KeyCode.F2)) SwitchTo(GameMode.Battle);
#endif
        }

        public void SwitchTo(GameMode mode)
        {
            if (ModeFlow == null) return;

            if (ModeFlow.IsLoading)
            {
                Debug.LogWarning("[GameManager] already loading, ignore switch to " + mode);
                return;
            }

            if (ModeFlow.CurrentMode == mode)
            {
                Debug.Log("[GameManager] already in " + mode);
                return;
            }

            string sceneName = SceneNames.ForMode(mode);
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogError("[GameManager] no scene mapped for mode " + mode);
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("[GameManager] scene not in Build Settings: " + sceneName);
                ModeFlow.CancelLoad(ModeFlow.CurrentMode == GameMode.Loading ? GameMode.Town : ModeFlow.CurrentMode);
                return;
            }

            ModeFlow.BeginLoad(mode);
            transition = StartCoroutine(LoadRoutine(mode, sceneName));
        }

        private IEnumerator LoadRoutine(GameMode target, string sceneName)
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                ModeFlow.CancelLoad(GameMode.Town);
                transition = null;
                yield break;
            }

            operation.allowSceneActivation = true;

            while (!operation.isDone)
            {
                float progress = Mathf.Clamp01(operation.progress / 0.9f);
                Events.Publish(new LoadingProgressChanged(progress));
                yield return null;
            }

            Events.Publish(new LoadingProgressChanged(1f));
            ModeFlow.CompleteLoad();
            transition = null;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            if (transition != null) StopCoroutine(transition);
            ServiceLocator.Clear();
            Instance = null;
        }
    }
}
