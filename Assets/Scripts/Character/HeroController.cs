using UnityEngine;
using TopDown.Combat;
using TopDown.Mobile;

namespace TopDown.Character
{
    /// <summary>
    /// 竖屏移动端角色控制：摇杆移动、快滑闪避、自动瞄准与开火。
    /// 移动为相机相对方向；开火由 HUD 开火键驱动（编辑器可用 J 键测试）。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HeroController : MonoBehaviour
    {
        [Header("移动")]
        public float moveSpeed = 4.5f;
        public float acceleration = 25f;
        public float gravity = -20f;
        public float rotationSmooth = 0.06f;

        [Header("闪避")]
        public float dodgeDuration = 0.4f;
        public float dodgeStartSpeed = 10f;
        public float dodgeEndSpeed = 2.5f;
        public float invulnerableTime = 0.3f;
        public float dodgeCooldown = 0.7f;

        [Header("射击")]
        public float fireRate = 8f;
        public float range = 40f;
        public float aimRadius = 10f;

        [Header("引用")]
        public HeroVisual visual;
        public VirtualJoystick joystick;

        public bool IsDodging { get { return dodgeTime >= 0f; } }
        public bool IsInvulnerable { get { return Time.time < invulnerableUntil; } }
        public bool IsFiring { get { return firingHeld; } }
        public float CurrentSpeed { get { return planarVelocity.magnitude; } }
        public TargetDummy AimTarget { get { return aimTarget; } }

        public string StatusText
        {
            get
            {
                string dodge = IsDodging ? "翻滚中" : (Time.time < dodgeReadyTime ? "冷却" : "就绪");
                return "速度 " + CurrentSpeed.ToString("0.0") + "\n闪避 " + dodge +
                       "\n目标 " + (aimTarget != null ? aimTarget.name : "无") +
                       "\n瞄准 " + aimPitch.ToString("0") + "°";
            }
        }

        private CharacterController controller;
        private Vector3 planarVelocity;
        private float verticalVelocity;
        private float yawVelocity;
        private float dodgeTime = -1f;
        private float dodgeReadyTime;
        private float invulnerableUntil;
        private Vector3 dodgeDirection;
        private float fireReadyTime;
        private bool firingHeld;
        private float recoil;
        private TargetDummy aimTarget;
        private float scanTimer;
        private float aimPitch;
        private Camera cam;

        private bool useOverrideInput;
        private Vector2 overrideInput;

        private static Material lineMaterial;
        private static Material sparkMaterial;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (visual == null) visual = GetComponentInChildren<HeroVisual>();
            cam = Camera.main;
        }

        private void OnEnable()
        {
            if (joystick != null) joystick.Flicked += OnFlicked;
        }

        private void OnDisable()
        {
            if (joystick != null) joystick.Flicked -= OnFlicked;
        }

        public void SetFiring(bool value)
        {
            firingHeld = value;
        }

        public void SetMoveInput(Vector2 input)
        {
            overrideInput = Vector2.ClampMagnitude(input, 1f);
            useOverrideInput = true;
        }

        public void ClearMoveInput()
        {
            useOverrideInput = false;
            overrideInput = Vector2.zero;
        }

        public void TryDodge(Vector2 screenDirection)
        {
            OnFlicked(screenDirection);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            Vector2 input = GatherInput();

            if (dodgeTime >= 0f) UpdateDodge(dt);
            else UpdateLocomotion(input, dt);

            UpdateAim(dt);
            UpdateFiring(dt);
            UpdateRecoil(dt);

            if (visual != null)
            {
                visual.SetLocomotion(CurrentSpeed / Mathf.Max(0.01f, moveSpeed));
                visual.SetDodge(dodgeTime >= 0f ? Mathf.Clamp01(dodgeTime / dodgeDuration) : -1f);
            }
        }

        private Vector2 GatherInput()
        {
            if (useOverrideInput) return overrideInput;

            Vector2 input = Vector2.zero;
            if (joystick != null) input = joystick.Move;

            if (input.sqrMagnitude < 0.01f)
            {
                input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            }

            return Vector2.ClampMagnitude(input, 1f);
        }

        private void GetCameraBasis(out Vector3 forward, out Vector3 right)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                forward = Vector3.forward;
                right = Vector3.right;
                return;
            }

            forward = cam.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;

            right = cam.transform.right;
            right.y = 0f;
            right = right.sqrMagnitude < 0.0001f ? Vector3.right : right.normalized;
        }

        private void UpdateLocomotion(Vector2 input, float dt)
        {
            Vector3 forward, right;
            GetCameraBasis(out forward, out right);
            Vector3 wish = forward * input.y + right * input.x;

            planarVelocity = Vector3.MoveTowards(planarVelocity, wish * moveSpeed, acceleration * dt);

            Vector3 lookDirection = wish;
            if (aimTarget != null) lookDirection = aimTarget.AimPosition - transform.position;
            lookDirection.y = 0f;
            if (lookDirection.sqrMagnitude > 0.001f) RotateTowards(lookDirection, dt);

            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + gravity * dt;
            controller.Move((planarVelocity + Vector3.up * verticalVelocity) * dt);
        }

        private void UpdateDodge(float dt)
        {
            dodgeTime += dt;
            float t = Mathf.Clamp01(dodgeTime / dodgeDuration);
            float speed = Mathf.Lerp(dodgeStartSpeed, dodgeEndSpeed, t);

            planarVelocity = dodgeDirection * speed;
            transform.rotation = Quaternion.LookRotation(dodgeDirection, Vector3.up);

            verticalVelocity = controller.isGrounded ? -2f : verticalVelocity + gravity * dt;
            controller.Move((planarVelocity + Vector3.up * verticalVelocity) * dt);

            if (dodgeTime >= dodgeDuration)
            {
                dodgeTime = -1f;
                dodgeReadyTime = Time.time + dodgeCooldown;
                planarVelocity *= 0.25f;
            }
        }

        private void RotateTowards(Vector3 direction, float dt)
        {
            float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref yawVelocity, Mathf.Max(0.01f, rotationSmooth));
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void OnFlicked(Vector2 screenDirection)
        {
            if (dodgeTime >= 0f || Time.time < dodgeReadyTime) return;

            Vector3 forward, right;
            GetCameraBasis(out forward, out right);
            Vector3 direction = forward * screenDirection.y + right * screenDirection.x;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = transform.forward;

            StartDodge(direction.normalized);
        }

        private void StartDodge(Vector3 direction)
        {
            dodgeDirection = direction;
            dodgeTime = 0f;
            invulnerableUntil = Time.time + invulnerableTime;
            firingHeld = false;
            planarVelocity = direction * dodgeStartSpeed;
        }

        private void UpdateAim(float dt)
        {
            scanTimer -= dt;
            if (scanTimer <= 0f)
            {
                scanTimer = 0.25f;
                aimTarget = FindNearestTarget();
            }

            Vector3 muzzlePosition = visual != null && visual.Muzzle != null
                ? visual.Muzzle.position
                : transform.position + Vector3.up * 1.3f;

            Vector3 aimPoint = aimTarget != null
                ? aimTarget.AimPosition
                : transform.position + transform.forward * 8f + Vector3.up * 1.1f;

            Vector3 toTarget = aimPoint - muzzlePosition;
            float horizontal = new Vector2(toTarget.x, toTarget.z).magnitude;
            aimPitch = Mathf.Clamp(Mathf.Atan2(toTarget.y, Mathf.Max(0.1f, horizontal)) * Mathf.Rad2Deg, -30f, 30f);

            if (visual != null) visual.SetAimPitch(aimPitch);
        }

        private TargetDummy FindNearestTarget()
        {
            TargetDummy[] targets = FindObjectsOfType<TargetDummy>();
            TargetDummy best = null;
            float bestDistance = aimRadius;

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null) continue;
                float distance = Vector3.Distance(transform.position, targets[i].transform.position);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = targets[i];
                }
            }

            return best;
        }

        private void UpdateFiring(float dt)
        {
            if (Time.time < fireReadyTime) return;
            if (IsDodging) return;

            bool wantsFire = firingHeld || Input.GetKey(KeyCode.J);
            if (!wantsFire) return;

            Fire();
            fireReadyTime = Time.time + 1f / Mathf.Max(0.1f, fireRate);
        }

        private void UpdateRecoil(float dt)
        {
            recoil = Mathf.MoveTowards(recoil, 0f, dt / 0.12f);
            if (visual != null) visual.SetRecoil(recoil);
        }

        public bool TryFire()
        {
            if (IsDodging) return false;
            if (Time.time < fireReadyTime) return false;

            Fire();
            fireReadyTime = Time.time + 1f / Mathf.Max(0.1f, fireRate);
            return true;
        }

        private void Fire()
        {
            if (visual == null || visual.Muzzle == null) return;

            Vector3 origin = visual.Muzzle.position;
            Vector3 direction = visual.Muzzle.forward;
            if (aimTarget != null) direction = (aimTarget.AimPosition - origin).normalized;

            int mask = ~(1 << 2);
            RaycastHit hit;
            Vector3 end = origin + direction * range;

            if (Physics.Raycast(origin, direction, out hit, range, mask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                TargetDummy dummy = hit.collider.GetComponentInParent<TargetDummy>();
                if (dummy != null) dummy.Flash();
                SpawnSpark(hit.point);
            }

            SpawnTracer(origin, end);
            visual.FlashMuzzle(0.05f);
            recoil = 1f;
        }

        private void SpawnTracer(Vector3 start, Vector3 end)
        {
            GameObject go = new GameObject("Tracer");
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.startWidth = 0.05f;
            line.endWidth = 0.02f;
            line.numCapVertices = 2;
            line.material = GetLineMaterial();
            line.startColor = new Color(1f, 0.92f, 0.55f, 1f);
            line.endColor = new Color(1f, 0.6f, 0.2f, 0f);
            Destroy(go, 0.12f);
        }

        private void SpawnSpark(Vector3 position)
        {
            GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "HitSpark";
            spark.transform.position = position;
            spark.transform.localScale = Vector3.one * 0.12f;

            Collider collider = spark.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            Renderer renderer = spark.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = GetSparkMaterial();

            Destroy(spark, 0.1f);
        }

        private static Material GetLineMaterial()
        {
            if (lineMaterial != null) return lineMaterial;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            lineMaterial = new Material(shader);
            lineMaterial.name = "TracerMaterial";
            return lineMaterial;
        }

        private static Material GetSparkMaterial()
        {
            if (sparkMaterial != null) return sparkMaterial;
            sparkMaterial = new Material(Shader.Find("Standard"));
            sparkMaterial.name = "HitSparkMaterial";
            sparkMaterial.EnableKeyword("_EMISSION");
            sparkMaterial.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.2f) * 3f);
            return sparkMaterial;
        }
    }
}
