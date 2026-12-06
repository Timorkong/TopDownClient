using UnityEngine;
using UnityEngine.UI;

namespace TopDown.UI
{
    /// <summary>给运行时生成的 Text 兜底中文字体（动态系统字体）。</summary>
    [RequireComponent(typeof(Text))]
    public sealed class AutoFont : MonoBehaviour
    {
        private static Font cached;

        private void Awake()
        {
            Text text = GetComponent<Text>();
            if (text == null || text.font != null) return;

            if (cached == null)
            {
                try
                {
                    cached = Font.CreateDynamicFontFromOSFont(
                        new[] { "PingFang SC", "Hiragino Sans GB", "Heiti SC", "Microsoft YaHei", "Arial" }, 24);
                }
                catch (System.Exception)
                {
                    cached = null;
                }
            }

            if (cached != null) text.font = cached;
        }
    }
}
