using System.Collections;
using UnityEngine;

namespace TopDown.Combat
{
    /// <summary>静态练习靶：被子弹命中时闪白，无血量系统。</summary>
    public class TargetDummy : MonoBehaviour
    {
        public Renderer[] renderers;
        public float flashDuration = 0.07f;
        public Vector3 aimOffset = new Vector3(0f, 0.35f, 0f);

        private MaterialPropertyBlock block;
        private Coroutine flashRoutine;
        private Color originalColor = Color.white;

        public Vector3 AimPosition
        {
            get { return transform.position + aimOffset; }
        }

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            if (renderers != null && renderers.Length > 0 && renderers[0] != null && renderers[0].sharedMaterial != null)
            {
                originalColor = renderers[0].sharedMaterial.color;
            }
        }

        public void Flash()
        {
            if (!isActiveAndEnabled) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(DoFlash());
        }

        private IEnumerator DoFlash()
        {
            SetColor(new Color(1f, 0.8f, 0.55f));
            yield return new WaitForSeconds(flashDuration);
            SetColor(originalColor);
            flashRoutine = null;
        }

        private void SetColor(Color color)
        {
            if (renderers == null) return;
            if (block == null) block = new MaterialPropertyBlock();

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].GetPropertyBlock(block);
                block.SetColor("_Color", color);
                renderers[i].SetPropertyBlock(block);
            }
        }
    }
}
