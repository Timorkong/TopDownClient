using UnityEngine;
using TopDown.Data;

namespace TopDown.Managers
{
    /// <summary>传送门/副本入口：玩家进入触发器后切换到目标模式。</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ScenePortal : MonoBehaviour
    {
        public GameMode targetMode = GameMode.Battle;
        public string requiredTag = "Player";

        private bool triggered;

        private void OnTriggerEnter(Collider other)
        {
            if (triggered) return;
            if (GameManager.Instance == null) return;
            if (!string.IsNullOrEmpty(requiredTag) && !other.CompareTag(requiredTag)) return;

            triggered = true;
            GameManager.Instance.SwitchTo(targetMode);
        }

        private void OnDisable()
        {
            triggered = false;
        }
    }
}
