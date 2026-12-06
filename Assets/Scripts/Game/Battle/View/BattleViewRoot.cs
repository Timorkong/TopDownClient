using UnityEngine;

namespace TopDown.View
{
    /// <summary>
    /// Battle 场景的表现层入口：集中挂载相机、出生点等场景引用，
    /// 后续战斗表现代码从这里取场景对象，而不是到处 Find。
    /// </summary>
    public sealed class BattleViewRoot : MonoBehaviour
    {
        public Camera battleCamera;
        public Transform playerSpawn;
        public Transform targetsRoot;
    }
}
