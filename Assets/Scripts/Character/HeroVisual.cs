using UnityEngine;

namespace TopDown.Character
{
    /// <summary>
    /// 程序化灰盒角色：头盔、装甲躯干、四肢与右手枪。
    /// 姿势由代码驱动（待机/跑步/翻滚/后坐力），不依赖动画剪辑。
    /// 真实模型接入时替换 Visual 根节点即可，控制器接口不变。
    /// </summary>
    public class HeroVisual : MonoBehaviour
    {
        [Header("材质")]
        public Material armorMaterial;
        public Material accentMaterial;
        public Material visorMaterial;
        public Material gunMaterial;
        public Material muzzleMaterial;

        [Header("骨骼引用（构建时自动填充）")]
        public Transform visualRoot;
        public Transform hips;
        public Transform torso;
        public Transform head;
        public Transform shoulderR;
        public Transform elbowR;
        public Transform shoulderL;
        public Transform elbowL;
        public Transform hipR;
        public Transform kneeR;
        public Transform hipL;
        public Transform kneeL;
        public Transform weaponPivot;
        public Transform muzzle;
        public Transform muzzleFlash;

        public Transform Muzzle { get { return muzzle; } }
        public Transform WeaponPivot { get { return weaponPivot; } }

        private Quaternion shoulderRBase;
        private Quaternion shoulderLBase;
        private Quaternion elbowRBase;
        private Quaternion elbowLBase;
        private Vector3 hipsBasePosition;
        private Vector3 weaponBasePosition;

        private float runPhase;
        private float speed01;
        private float dodgeT = -1f;
        private float recoil;
        private float aimPitch;
        private float flashUntil = -1f;
        private bool cached;

        private void Awake()
        {
            if (visualRoot == null) BuildBody();
            CacheBase();
        }

        private void CacheBase()
        {
            if (cached || hips == null) return;
            cached = true;
            hipsBasePosition = hips.localPosition;
            weaponBasePosition = weaponPivot.localPosition;
            shoulderRBase = shoulderR.localRotation;
            shoulderLBase = shoulderL.localRotation;
            elbowRBase = elbowR.localRotation;
            elbowLBase = elbowL.localRotation;
        }

        public void SetLocomotion(float normalizedSpeed)
        {
            speed01 = Mathf.Clamp01(normalizedSpeed);
        }

        public void SetDodge(float t)
        {
            dodgeT = t;
        }

        public void SetRecoil(float value)
        {
            recoil = Mathf.Clamp01(value);
        }

        public void SetAimPitch(float degreesUp)
        {
            aimPitch = degreesUp;
        }

        public void FlashMuzzle(float seconds)
        {
            if (muzzleFlash == null) return;
            muzzleFlash.gameObject.SetActive(true);
            flashUntil = Time.time + seconds;
        }

        private void LateUpdate()
        {
            if (visualRoot == null) return;
            if (!cached)
            {
                CacheBase();
                return;
            }

            float dt = Time.deltaTime;
            float speed = Mathf.Clamp01(speed01);
            runPhase += dt * (4f + 8f * speed);

            if (dodgeT >= 0f)
            {
                float t = Mathf.Clamp01(dodgeT);
                hips.localRotation = Quaternion.Euler(360f * t, 0f, 0f);
                hips.localPosition = hipsBasePosition + Vector3.down * (0.2f * Mathf.Sin(Mathf.PI * t));
            }
            else
            {
                hips.localRotation = Quaternion.Slerp(hips.localRotation, Quaternion.identity, 1f - Mathf.Exp(-14f * dt));
                Vector3 breathing = hipsBasePosition + Vector3.up * (Mathf.Sin(Time.time * 1.8f) * 0.006f * (1f - speed));
                hips.localPosition = Vector3.Lerp(hips.localPosition, breathing, 1f - Mathf.Exp(-10f * dt));
            }

            float swing = Mathf.Sin(runPhase) * 38f * speed;
            hipL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            hipR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            kneeL.localRotation = Quaternion.Euler(Mathf.Max(0f, -Mathf.Sin(runPhase)) * 45f * speed, 0f, 0f);
            kneeR.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(runPhase)) * 45f * speed, 0f, 0f);

            float sway = Mathf.Sin(runPhase) * 4f * speed;
            shoulderR.localRotation = shoulderRBase * Quaternion.Euler(-6f * recoil, 0f, sway);
            shoulderL.localRotation = shoulderLBase * Quaternion.Euler(0f, 0f, -sway);
            elbowR.localRotation = elbowRBase * Quaternion.Euler(-6f * recoil, 0f, 0f);
            elbowL.localRotation = elbowLBase;

            torso.localRotation = Quaternion.Euler(6f * speed + 3f * Mathf.Sin(runPhase * 2f) * speed, 0f, 0f);
            head.localRotation = Quaternion.Euler(-4f * speed, 0f, 0f);

            Vector3 weaponPosition = weaponBasePosition;
            weaponPosition.z -= 0.06f * recoil;
            weaponPivot.localPosition = Vector3.Lerp(weaponPivot.localPosition, weaponPosition, 1f - Mathf.Exp(-20f * dt));
            weaponPivot.localRotation = Quaternion.Euler(-aimPitch + 12f * recoil, 0f, 0f);

            if (muzzleFlash != null && muzzleFlash.gameObject.activeSelf && Time.time > flashUntil)
            {
                muzzleFlash.gameObject.SetActive(false);
            }
        }

        public void BuildBody()
        {
            if (visualRoot != null) return;

            GameObject root = new GameObject("Visual");
            root.transform.SetParent(transform, false);
            visualRoot = root.transform;

            hips = Pivot(visualRoot, "Hips", new Vector3(0f, 0.9f, 0f));

            torso = Pivot(hips, "Torso", new Vector3(0f, 0.12f, 0f));
            Part(torso, "Chest", PrimitiveType.Capsule, new Vector3(0f, 0.24f, 0f), new Vector3(0.38f, 0.26f, 0.28f), armorMaterial);
            Part(torso, "Belt", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.08f, 0.26f), accentMaterial);
            Part(torso, "Backpack", PrimitiveType.Cube, new Vector3(0f, 0.32f, -0.2f), new Vector3(0.26f, 0.3f, 0.14f), armorMaterial);

            head = Pivot(torso, "Head", new Vector3(0f, 0.55f, 0f));
            Part(head, "Helmet", PrimitiveType.Sphere, new Vector3(0f, 0.12f, 0f), new Vector3(0.26f, 0.26f, 0.26f), armorMaterial);
            Part(head, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.13f, 0.115f), new Vector3(0.18f, 0.06f, 0.04f), visorMaterial);

            shoulderR = Pivot(torso, "ShoulderR", new Vector3(0.27f, 0.42f, 0f));
            Part(torso, "PadR", PrimitiveType.Sphere, new Vector3(0.29f, 0.46f, 0f), new Vector3(0.22f, 0.16f, 0.22f), armorMaterial);
            Part(shoulderR, "UpperArmR", PrimitiveType.Capsule, new Vector3(0f, -0.16f, 0f), new Vector3(0.13f, 0.16f, 0.13f), armorMaterial);
            elbowR = Pivot(shoulderR, "ElbowR", new Vector3(0f, -0.32f, 0f));
            Part(elbowR, "ForearmR", PrimitiveType.Capsule, new Vector3(0f, -0.14f, 0f), new Vector3(0.11f, 0.15f, 0.11f), armorMaterial);
            Part(elbowR, "HandR", PrimitiveType.Cube, new Vector3(0f, -0.3f, 0f), new Vector3(0.1f, 0.1f, 0.1f), accentMaterial);

            shoulderL = Pivot(torso, "ShoulderL", new Vector3(-0.27f, 0.42f, 0f));
            Part(torso, "PadL", PrimitiveType.Sphere, new Vector3(-0.29f, 0.46f, 0f), new Vector3(0.22f, 0.16f, 0.22f), armorMaterial);
            Part(shoulderL, "UpperArmL", PrimitiveType.Capsule, new Vector3(0f, -0.16f, 0f), new Vector3(0.13f, 0.16f, 0.13f), armorMaterial);
            elbowL = Pivot(shoulderL, "ElbowL", new Vector3(0f, -0.32f, 0f));
            Part(elbowL, "ForearmL", PrimitiveType.Capsule, new Vector3(0f, -0.14f, 0f), new Vector3(0.11f, 0.15f, 0.11f), armorMaterial);
            Part(elbowL, "HandL", PrimitiveType.Cube, new Vector3(0f, -0.3f, 0f), new Vector3(0.1f, 0.1f, 0.1f), accentMaterial);

            hipR = Pivot(hips, "HipR", new Vector3(0.12f, -0.02f, 0f));
            Part(hipR, "ThighR", PrimitiveType.Capsule, new Vector3(0f, -0.2f, 0f), new Vector3(0.15f, 0.2f, 0.15f), armorMaterial);
            kneeR = Pivot(hipR, "KneeR", new Vector3(0f, -0.4f, 0f));
            Part(kneeR, "ShinR", PrimitiveType.Capsule, new Vector3(0f, -0.2f, 0f), new Vector3(0.13f, 0.2f, 0.13f), armorMaterial);
            Part(kneeR, "FootR", PrimitiveType.Cube, new Vector3(0f, -0.41f, 0.06f), new Vector3(0.15f, 0.07f, 0.24f), accentMaterial);

            hipL = Pivot(hips, "HipL", new Vector3(-0.12f, -0.02f, 0f));
            Part(hipL, "ThighL", PrimitiveType.Capsule, new Vector3(0f, -0.2f, 0f), new Vector3(0.15f, 0.2f, 0.15f), armorMaterial);
            kneeL = Pivot(hipL, "KneeL", new Vector3(0f, -0.4f, 0f));
            Part(kneeL, "ShinL", PrimitiveType.Capsule, new Vector3(0f, -0.2f, 0f), new Vector3(0.13f, 0.2f, 0.13f), armorMaterial);
            Part(kneeL, "FootL", PrimitiveType.Cube, new Vector3(0f, -0.41f, 0.06f), new Vector3(0.15f, 0.07f, 0.24f), accentMaterial);

            weaponPivot = Pivot(torso, "WeaponPivot", new Vector3(0.1f, 0.3f, 0.3f));
            Part(weaponPivot, "GunBody", PrimitiveType.Cube, new Vector3(0f, 0f, 0.18f), new Vector3(0.1f, 0.12f, 0.38f), gunMaterial);
            Part(weaponPivot, "GunBarrel", PrimitiveType.Cylinder, new Vector3(0f, 0.015f, 0.44f), new Vector3(0.04f, 0.19f, 0.04f), gunMaterial, Quaternion.Euler(90f, 0f, 0f));
            Part(weaponPivot, "GunGrip", PrimitiveType.Cube, new Vector3(0f, -0.11f, 0.02f), new Vector3(0.07f, 0.2f, 0.09f), gunMaterial);
            Part(weaponPivot, "GunSight", PrimitiveType.Cube, new Vector3(0f, 0.09f, 0.24f), new Vector3(0.035f, 0.045f, 0.1f), accentMaterial);

            // 默认持枪姿势：双臂前伸托枪（后续动画以此为基准姿态）
            shoulderR.localRotation = Quaternion.Euler(-58f, 0f, -20f);
            elbowR.localRotation = Quaternion.Euler(-45f, 0f, 0f);
            shoulderL.localRotation = Quaternion.Euler(-58f, 0f, 20f);
            elbowL.localRotation = Quaternion.Euler(-50f, 0f, 0f);

            muzzle = Pivot(weaponPivot, "Muzzle", new Vector3(0f, 0.015f, 0.66f));
            muzzleFlash = Part(muzzle, "MuzzleFlash", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.11f, 0.11f, 0.16f), muzzleMaterial);
            muzzleFlash.gameObject.SetActive(false);

            CacheBase();
        }

        private static Transform Pivot(Transform parent, string name, Vector3 localPosition)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        private static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material, Quaternion? localRotation = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;

            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }

            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.localScale = localScale;
            if (localRotation.HasValue) t.localRotation = localRotation.Value;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;

            return t;
        }
    }
}
