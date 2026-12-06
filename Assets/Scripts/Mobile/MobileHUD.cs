using System;
using UnityEngine;
using UnityEngine.UI;
using TopDown.Character;

namespace TopDown.Mobile
{
    /// <summary>竖屏 HUD：安全区适配、开火键、摇杆联动与可选调试信息。</summary>
    public class MobileHUD : MonoBehaviour
    {
        public RectTransform safeAreaTarget;
        public VirtualJoystick joystick;
        public HoldButton fireButton;
        public HeroController hero;
        public Text debugText;

        private static Font cachedFont;

        private void Awake()
        {
            if (Input.touchSupported) Input.simulateMouseWithTouches = false;
            ApplySafeArea();
            EnsureFonts();
            Wire();
        }

        private void Wire()
        {
            if (hero == null) hero = FindObjectOfType<HeroController>();

            if (fireButton != null)
            {
                fireButton.onPress.RemoveAllListeners();
                fireButton.onPress.AddListener(OnFirePressed);
                fireButton.onRelease.RemoveAllListeners();
                fireButton.onRelease.AddListener(OnFireReleased);
            }
        }

        private void OnFirePressed()
        {
            if (hero != null) hero.SetFiring(true);
        }

        private void OnFireReleased()
        {
            if (hero != null) hero.SetFiring(false);
        }

        private void Update()
        {
            if (debugText != null && hero != null) debugText.text = hero.StatusText;
        }

        private void ApplySafeArea()
        {
            RectTransform target = safeAreaTarget != null ? safeAreaTarget : (RectTransform)transform;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            Rect safe = Screen.safeArea;
            Vector2 min = safe.position;
            Vector2 max = safe.position + safe.size;
            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;

            target.anchorMin = min;
            target.anchorMax = max;
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }

        private void EnsureFonts()
        {
            Font font = GetFont();
            if (font == null) return;
            Text[] texts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].font == null) texts[i].font = font;
            }
        }

        private static Font GetFont()
        {
            if (cachedFont != null) return cachedFont;
            try
            {
                cachedFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "PingFang SC", "Hiragino Sans GB", "Heiti SC", "Microsoft YaHei", "Arial" },
                    24);
            }
            catch (Exception)
            {
                cachedFont = null;
            }

            if (cachedFont == null)
            {
                try { cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch (Exception) { cachedFont = null; }
            }

            return cachedFont;
        }
    }
}
