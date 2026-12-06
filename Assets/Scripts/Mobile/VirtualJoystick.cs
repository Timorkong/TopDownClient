using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TopDown.Mobile
{
    /// <summary>
    /// 浮动虚拟摇杆：在下半屏任意位置按下出现，拖动输出方向，
    /// 短时间大幅拖动（快滑）派发 Flicked 事件用于闪避。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("视觉")]
        public RectTransform baseRing;
        public RectTransform knob;
        public CanvasGroup baseGroup;
        public CanvasGroup knobGroup;

        [Header("尺寸（参考像素）")]
        public float baseRadius = 110f;
        public float knobRadius = 48f;
        public float idleAlpha = 0.18f;

        [Header("手势")]
        public float deadZone = 0.15f;
        public float flickDistance = 90f;
        public float flickWindow = 0.18f;
        public float flickSpeed = 900f;

        public Vector2 Move { get; private set; }
        public bool IsDragging { get; private set; }
        public event Action<Vector2> Flicked;

        private bool inputEnabled = true;

        public bool InputEnabled
        {
            get { return inputEnabled; }
            set
            {
                if (inputEnabled == value) return;
                inputEnabled = value;
                if (!value) ResetInput();
            }
        }

        private RectTransform zone;
        private Canvas canvas;
        private int activePointer = -1;
        private Vector2 pressLocal;
        private Vector2 knobTarget;
        private float pressTime;
        private bool flicked;

        private void Awake()
        {
            zone = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            ApplyIdleVisual();
        }

        private void OnDisable()
        {
            ResetInput();
        }

        public void ResetInput()
        {
            activePointer = -1;
            IsDragging = false;
            Move = Vector2.zero;
            flicked = false;
            ApplyIdleVisual();
        }

        private void ApplyIdleVisual()
        {
            knobTarget = Vector2.zero;
            if (baseRing != null) baseRing.anchoredPosition = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            if (baseGroup != null) baseGroup.alpha = idleAlpha;
            if (knobGroup != null) knobGroup.alpha = 0f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (baseGroup != null)
            {
                baseGroup.alpha = Mathf.MoveTowards(baseGroup.alpha, IsDragging ? 1f : idleAlpha, dt * (IsDragging ? 12f : 4f));
            }

            if (knob != null && knobGroup != null)
            {
                knob.anchoredPosition = Vector2.Lerp(knob.anchoredPosition, knobTarget, 1f - Mathf.Exp(-24f * dt));
                knobGroup.alpha = Mathf.MoveTowards(knobGroup.alpha, IsDragging ? 1f : 0f, dt * 10f);
            }
        }

        private Vector2 ToLocal(Vector2 screenPoint)
        {
            Camera cam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, screenPoint, cam, out local)) return local;
            return screenPoint;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!inputEnabled || activePointer != -1) return;

            activePointer = eventData.pointerId;
            pressLocal = ToLocal(eventData.position);
            knobTarget = pressLocal;
            pressTime = Time.unscaledTime;
            flicked = false;
            IsDragging = true;
            Move = Vector2.zero;

            if (baseRing != null) baseRing.anchoredPosition = pressLocal;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!inputEnabled || eventData.pointerId != activePointer) return;

            Vector2 current = ToLocal(eventData.position);
            Vector2 delta = current - pressLocal;
            Vector2 clamped = Vector2.ClampMagnitude(delta, baseRadius);

            knobTarget = pressLocal + clamped;
            Vector2 move = clamped / baseRadius;
            Move = move.magnitude < deadZone ? Vector2.zero : move;

            if (flicked) return;

            float duration = Time.unscaledTime - pressTime;
            if (duration > flickWindow || delta.magnitude < flickDistance) return;

            float speed = delta.magnitude / Mathf.Max(0.0001f, duration);
            if (speed < flickSpeed) return;

            flicked = true;
            Move = Vector2.zero;
            if (Flicked != null) Flicked(delta.normalized);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer) return;
            ResetInput();
        }
    }
}
