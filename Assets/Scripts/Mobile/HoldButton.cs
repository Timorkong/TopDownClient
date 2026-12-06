using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TopDown.Mobile
{
    /// <summary>按压/松开事件的按钮（开火键用），支持长按连续触发。</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public UnityEvent onPress = new UnityEvent();
        public UnityEvent onRelease = new UnityEvent();
        public Image targetGraphic;
        public Color normalColor = new Color(1f, 1f, 1f, 1f);
        public Color pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        public bool interactable = true;

        private bool isDown;

        private void OnEnable()
        {
            if (targetGraphic != null) targetGraphic.color = normalColor;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!interactable) return;
            isDown = true;
            if (targetGraphic != null) targetGraphic.color = pressedColor;
            onPress.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void Release()
        {
            if (!isDown) return;
            isDown = false;
            if (targetGraphic != null) targetGraphic.color = normalColor;
            onRelease.Invoke();
        }
    }
}
