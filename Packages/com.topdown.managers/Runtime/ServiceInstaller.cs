using UnityEngine;
using TopDown.Core;
using TopDown.Data;
using TopDown.Net;

namespace TopDown.Managers
{
    /// <summary>
    /// 启动装配：唯一 new 具体服务的地方。
    /// 后续替换为 YooAsset 资源服务时，只改这里的实现选择。
    /// </summary>
    public static class ServiceInstaller
    {
        public static void Install(GameManager manager)
        {
            EventBus events = new EventBus();
            IResourceService resources = new NullResourceService();
            IPrefabService prefabs = new YooAssetPrefabService();
            GameModeFlow flow = new GameModeFlow(events);
            ISessionService session = new SessionService();
            GameNetwork network = new GameNetwork();

            manager.Events = events;
            manager.Resources = resources;
            manager.ModeFlow = flow;

            ServiceLocator.Register(events);
            ServiceLocator.Register(resources);
            ServiceLocator.Register(prefabs);
            ServiceLocator.Register<IGameContext>(manager);
            ServiceLocator.Register<IGameFlow>(manager);
            ServiceLocator.Register(flow);
            ServiceLocator.Register(session);
            ServiceLocator.Register<INetworkService>(network);
            ServiceLocator.Register<IRoomService>(network);

            ModeUiService ui = new ModeUiService(events, session, prefabs);

            Debug.Log("[ServiceInstaller] services installed");
        }
    }
}
