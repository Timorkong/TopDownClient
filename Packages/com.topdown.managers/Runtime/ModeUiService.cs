using System.Collections.Generic;
using TopDown.Core;
using TopDown.Data;
using UnityEngine;

namespace TopDown.Managers
{
    /// <summary>
    /// 按游戏模式加载固定 UI Prefab（YooAsset）。
    /// 场景保持干净，不挂任何 UI Loader。
    /// </summary>
    public sealed class ModeUiService
    {
        private readonly EventBus events;
        private readonly ISessionService session;
        private readonly IPrefabService prefabs;
        private readonly Transform loadingRoot;
        private readonly Transform modeRoot;
        private int generation;

        public ModeUiService(EventBus events, ISessionService session, IPrefabService prefabs)
        {
            this.events = events;
            this.session = session;
            this.prefabs = prefabs;

            GameObject loading = new GameObject("LoadingUiRoot");
            Object.DontDestroyOnLoad(loading);
            loadingRoot = loading.transform;

            GameObject mode = new GameObject("ModeUiRoot");
            Object.DontDestroyOnLoad(mode);
            modeRoot = mode.transform;

            LoadInto(loadingRoot, PrefabLocations.LoadingCanvas, null);
            events.Subscribe<GameModeChanged>(OnModeChanged);
        }

        private void OnModeChanged(GameModeChanged changed)
        {
            generation++;

            for (int i = modeRoot.childCount - 1; i >= 0; i--)
            {
                Object.Destroy(modeRoot.GetChild(i).gameObject);
            }

            switch (changed.Mode)
            {
                case GameMode.Login:
                    LoadInto(modeRoot, PrefabLocations.LoginCanvas, null);
                    break;

                case GameMode.MainMenu:
                    LoadInto(modeRoot, PrefabLocations.MainMenuCanvas, null);
                    if (session != null && session.IsOnline)
                    {
                        LoadInto(modeRoot, PrefabLocations.RoomCanvas, null);
                    }
                    break;

                case GameMode.Town:
                    LoadInto(modeRoot, PrefabLocations.TownCanvas, null);
                    break;

                case GameMode.Battle:
                    LoadInto(modeRoot, PrefabLocations.BattleHudCanvas, null);
                    LoadInto(modeRoot, PrefabLocations.BattleExitCanvas, null);
                    break;
            }
        }

        private void LoadInto(Transform parent, string location, System.Action<GameObject> extra)
        {
            int requestGeneration = generation;
            prefabs.LoadPrefabAsync(location, prefab =>
            {
                if (prefab == null) return;
                if (parent == modeRoot && requestGeneration != generation) return;

                GameObject instance = Object.Instantiate(prefab, parent);
                instance.name = prefab.name;
                extra?.Invoke(instance);
            });
        }
    }
}
