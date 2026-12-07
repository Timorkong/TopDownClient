using UnityEngine;
using TopDown.Core;

namespace TopDown.View
{
    /// <summary>怪物子弹表现对象，由 ComponentPool 复用。</summary>
    public sealed class MonsterBulletView : MonoBehaviour, IPoolable
    {
        public void OnSpawn()
        {
            gameObject.SetActive(true);
        }

        public void OnDespawn()
        {
            gameObject.SetActive(false);
        }
    }
}
