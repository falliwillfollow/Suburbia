using System.Collections.Generic;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class HouseResidentNpcController : MonoBehaviour
    {
        private enum ResidentState
        {
            WaitingForWorld,
            Sitting,
            WalkingToDoor,
            Greeting,
            ReturningToSeat
        }

        [SerializeField] private float walkSpeed = 0.92f;
        [SerializeField] private float turnSpeedDegrees = 200f;
        [SerializeField] private float waypointReachDistance = 0.16f;

        private static readonly Dictionary<int, HouseResidentNpcController> Registry = new();
        private static readonly Dictionary<Color32, Material> MaterialCache = new();

        private HouseResidentPlan _plan;
        private bool _isConfigured;
        private int _appearanceSeed;
        private ResidentState _state = ResidentState.WaitingForWorld;
        private Transform _visitor;
        private float _greetingTimer;
        private float _moveBlend;
        private float _walkPhase;
        private float _seatBlend = 1f;

        private Transform _rigRoot;
        private Transform _hip;
        private Transform _torso;
        private Transform _head;
        private Transform _leftArmPivot;
        private Transform _rightArmPivot;
        private Transform _leftLegPivot;
        private Transform _rightLegPivot;

        public static int RegisteredCount => Registry.Count;
        public int HouseIndex => _isConfigured ? _plan.HouseIndex : -1;
        public bool IsGreeting => _state == ResidentState.Greeting;
        public bool IsBusy => _state == ResidentState.WalkingToDoor || _state == ResidentState.Greeting || _state == ResidentState.ReturningToSeat;

        public static HouseResidentNpcController FindByHouseIndex(int houseIndex)
        {
            if (Registry.TryGetValue(houseIndex, out HouseResidentNpcController resident) && resident != null)
            {
                return resident;
            }

            return null;
        }

        public void Configure(HouseResidentPlan plan, int appearanceSeed)
        {
            if (_isConfigured && _plan.HouseIndex != plan.HouseIndex)
            {
                Registry.Remove(_plan.HouseIndex);
            }

            _plan = plan;
            _appearanceSeed = appearanceSeed;
            _isConfigured = true;
            _visitor = null;
            _greetingTimer = 0f;
            _moveBlend = 0f;
            _seatBlend = 1f;

            BuildRig();
            ApplyPalette(appearanceSeed);

            Registry[plan.HouseIndex] = this;
            if (IsWorldReady())
            {
                SnapToSeatImmediate();
            }
            else
            {
                _state = ResidentState.WaitingForWorld;
            }
        }

        public bool BeginDoorAnswer(Transform visitor, float greetingSeconds)
        {
            if (!_isConfigured || _state != ResidentState.Sitting)
            {
                return false;
            }

            _visitor = visitor;
            _greetingTimer = Mathf.Max(0.5f, greetingSeconds);
            _state = ResidentState.WalkingToDoor;
            return true;
        }

        public void EndGreetingAndReturn()
        {
            if (_state == ResidentState.Greeting)
            {
                _state = ResidentState.ReturningToSeat;
            }
        }

        private void OnDestroy()
        {
            if (_isConfigured)
            {
                Registry.Remove(_plan.HouseIndex);
            }
        }

        private void Awake()
        {
            BuildRig();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (!_isConfigured)
            {
                ApplyAnimation(dt);
                return;
            }

            if (_state == ResidentState.WaitingForWorld)
            {
                if (IsWorldReady())
                {
                    SnapToSeatImmediate();
                }

                ApplyAnimation(dt);
                return;
            }

            switch (_state)
            {
                case ResidentState.Sitting:
                    _moveBlend = 0f;
                    _seatBlend = Mathf.MoveTowards(_seatBlend, 1f, dt * 3.5f);
                    FaceTarget(_plan.DoorAnswerWorld, dt);
                    break;
                case ResidentState.WalkingToDoor:
                    _seatBlend = Mathf.MoveTowards(_seatBlend, 0f, dt * 4f);
                    if (MoveTowards(_plan.DoorAnswerWorld, dt))
                    {
                        _state = ResidentState.Greeting;
                    }

                    break;
                case ResidentState.Greeting:
                    _moveBlend = 0f;
                    _seatBlend = Mathf.MoveTowards(_seatBlend, 0f, dt * 4f);
                    if (_visitor != null)
                    {
                        FaceTarget(_visitor.position, dt);
                    }
                    else
                    {
                        FaceTarget(_plan.DoorFaceWorld, dt);
                    }

                    _greetingTimer -= dt;
                    if (_greetingTimer <= 0f)
                    {
                        _state = ResidentState.ReturningToSeat;
                    }

                    break;
                case ResidentState.ReturningToSeat:
                    _seatBlend = Mathf.MoveTowards(_seatBlend, 0f, dt * 4f);
                    if (MoveTowards(_plan.SeatWorld, dt))
                    {
                        _state = ResidentState.Sitting;
                        _visitor = null;
                    }

                    break;
            }

            SnapToGround(dt);
            ApplyAnimation(dt);
        }

        private bool IsWorldReady()
        {
            VoxelWorld world = Object.FindFirstObjectByType<VoxelWorld>();
            return world != null && world.IsInitialized;
        }

        private bool MoveTowards(Vector3 target, float dt)
        {
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance <= waypointReachDistance)
            {
                _moveBlend = 0f;
                FaceTarget(target, dt);
                return true;
            }

            Vector3 dir = toTarget / Mathf.Max(distance, 0.0001f);
            Quaternion desired = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeedDegrees * dt);

            float step = Mathf.Min(distance, walkSpeed * dt);
            transform.position += dir * step;
            _moveBlend = Mathf.Clamp01(step / Mathf.Max(walkSpeed * dt, 0.0001f));
            return false;
        }

        private void FaceTarget(Vector3 target, float dt)
        {
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            Quaternion desired = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeedDegrees * Mathf.Max(0.01f, dt));
        }

        private void SnapToSeatImmediate()
        {
            transform.position = _plan.SeatWorld;
            SnapToGroundImmediate();

            Vector3 lookTarget = _plan.DoorAnswerWorld;
            lookTarget.y = transform.position.y;
            Vector3 toLook = lookTarget - transform.position;
            toLook.y = 0f;
            if (toLook.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(toLook.normalized, Vector3.up);
            }

            _state = ResidentState.Sitting;
            _seatBlend = 1f;
            _moveBlend = 0f;
        }

        private void SnapToGround(float dt)
        {
            Vector3 rayOrigin = transform.position + Vector3.up * 2.4f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                float targetY = hit.point.y + 0.01f;
                Vector3 pos = transform.position;
                pos.y = Mathf.Lerp(pos.y, targetY, Mathf.Clamp01(dt * 14f));
                transform.position = pos;
            }
        }

        private void SnapToGroundImmediate()
        {
            Vector3 rayOrigin = transform.position + Vector3.up * 2.4f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                Vector3 pos = transform.position;
                pos.y = hit.point.y + 0.01f;
                transform.position = pos;
            }
        }

        private void BuildRig()
        {
            if (_rigRoot != null)
            {
                return;
            }

            _rigRoot = new GameObject("RigRoot").transform;
            _rigRoot.SetParent(transform, false);
            _rigRoot.localPosition = Vector3.zero;

            _hip = new GameObject("Hip").transform;
            _hip.SetParent(_rigRoot, false);
            _hip.localPosition = new Vector3(0f, 0.95f, 0f);

            _torso = CreateCubePart("Torso", _hip, new Vector3(0f, 0.18f, 0f), new Vector3(0.44f, 0.74f, 0.22f), new Color32(78, 102, 128, 255));
            CreateCubePart("Pelvis", _hip, new Vector3(0f, -0.2f, 0f), new Vector3(0.42f, 0.26f, 0.22f), new Color32(40, 44, 58, 255));

            Transform neck = new GameObject("Neck").transform;
            neck.SetParent(_hip, false);
            neck.localPosition = new Vector3(0f, 0.67f, 0f);
            _head = CreateCubePart("Head", neck, new Vector3(0f, 0.18f, 0f), new Vector3(0.30f, 0.36f, 0.28f), new Color32(218, 184, 153, 255));
            CreateCubePart("Hair", _head, new Vector3(0f, 0.18f, 0f), new Vector3(0.31f, 0.12f, 0.29f), new Color32(66, 44, 32, 255));

            _leftArmPivot = CreateLimbPivot("LeftArmPivot", _hip, new Vector3(-0.29f, 0.44f, 0f));
            CreateCubePart("LeftArm", _leftArmPivot, new Vector3(0f, -0.32f, 0f), new Vector3(0.14f, 0.62f, 0.14f), new Color32(82, 108, 138, 255));

            _rightArmPivot = CreateLimbPivot("RightArmPivot", _hip, new Vector3(0.29f, 0.44f, 0f));
            CreateCubePart("RightArm", _rightArmPivot, new Vector3(0f, -0.32f, 0f), new Vector3(0.14f, 0.62f, 0.14f), new Color32(82, 108, 138, 255));

            _leftLegPivot = CreateLimbPivot("LeftLegPivot", _hip, new Vector3(-0.12f, -0.34f, 0f));
            CreateCubePart("LeftLeg", _leftLegPivot, new Vector3(0f, -0.34f, 0f), new Vector3(0.16f, 0.68f, 0.16f), new Color32(42, 52, 72, 255));
            CreateCubePart("LeftFoot", _leftLegPivot, new Vector3(0f, -0.72f, 0.09f), new Vector3(0.18f, 0.10f, 0.30f), new Color32(32, 36, 44, 255));

            _rightLegPivot = CreateLimbPivot("RightLegPivot", _hip, new Vector3(0.12f, -0.34f, 0f));
            CreateCubePart("RightLeg", _rightLegPivot, new Vector3(0f, -0.34f, 0f), new Vector3(0.16f, 0.68f, 0.16f), new Color32(42, 52, 72, 255));
            CreateCubePart("RightFoot", _rightLegPivot, new Vector3(0f, -0.72f, 0.09f), new Vector3(0.18f, 0.10f, 0.30f), new Color32(32, 36, 44, 255));
        }

        private void ApplyPalette(int seed)
        {
            if (_torso == null || _head == null)
            {
                return;
            }

            int variant = Mathf.Abs(seed) % 6;
            Color32 shirtColor;
            Color32 pantsColor;
            Color32 hairColor;
            switch (variant)
            {
                case 0:
                    shirtColor = new Color32(72, 102, 138, 255);
                    pantsColor = new Color32(44, 56, 76, 255);
                    hairColor = new Color32(58, 39, 30, 255);
                    break;
                case 1:
                    shirtColor = new Color32(116, 84, 126, 255);
                    pantsColor = new Color32(40, 49, 70, 255);
                    hairColor = new Color32(52, 36, 28, 255);
                    break;
                case 2:
                    shirtColor = new Color32(96, 120, 86, 255);
                    pantsColor = new Color32(46, 54, 68, 255);
                    hairColor = new Color32(82, 60, 42, 255);
                    break;
                case 3:
                    shirtColor = new Color32(122, 90, 74, 255);
                    pantsColor = new Color32(46, 50, 64, 255);
                    hairColor = new Color32(34, 26, 24, 255);
                    break;
                case 4:
                    shirtColor = new Color32(84, 112, 118, 255);
                    pantsColor = new Color32(44, 52, 66, 255);
                    hairColor = new Color32(78, 54, 38, 255);
                    break;
                default:
                    shirtColor = new Color32(126, 98, 86, 255);
                    pantsColor = new Color32(42, 50, 70, 255);
                    hairColor = new Color32(60, 42, 32, 255);
                    break;
            }

            SetSharedColor(_torso, shirtColor);
            SetSharedColor(_leftArmPivot, shirtColor);
            SetSharedColor(_rightArmPivot, shirtColor);
            SetSharedColor(_leftLegPivot, pantsColor);
            SetSharedColor(_rightLegPivot, pantsColor);
            SetChildColor(_head, "Hair", hairColor);
        }

        private static void SetChildColor(Transform root, string childName, Color32 color)
        {
            Transform child = root.Find(childName);
            if (child == null)
            {
                return;
            }

            MeshRenderer renderer = child.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetOrCreateMaterial(color);
            }
        }

        private static void SetSharedColor(Transform partRoot, Color32 color)
        {
            if (partRoot == null)
            {
                return;
            }

            MeshRenderer[] renderers = partRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = GetOrCreateMaterial(color);
            }
        }

        private static Transform CreateLimbPivot(string name, Transform parent, Vector3 localPos)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;
            return pivot;
        }

        private static Transform CreateCubePart(string name, Transform parent, Vector3 localPos, Vector3 localScale, Color32 color)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = GetOrCreateMaterial(color);
            return part.transform;
        }

        private static Material GetOrCreateMaterial(Color32 color)
        {
            if (MaterialCache.TryGetValue(color, out Material existing) && existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader)
            {
                name = $"ResidentMat_{color.r}_{color.g}_{color.b}"
            };

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.24f);
            }

            MaterialCache[color] = material;
            return material;
        }

        private void ApplyAnimation(float dt)
        {
            float locomotion = Mathf.Clamp01(_moveBlend);
            _walkPhase += dt * Mathf.Lerp(0.8f, 2f, locomotion);

            float walkSin = Mathf.Sin(_walkPhase * Mathf.PI * 2f);
            float standLegSwing = walkSin * (18f * locomotion);
            float standArmSwing = -walkSin * (14f * locomotion);

            // Seat pose aims for thighs forward and a relaxed upper body, not a kneeling posture.
            float sitLegPose = -62f;
            float leftSitArmPose = -38f;
            float rightSitArmPose = -34f;

            float leftLegRotation = Mathf.Lerp(standLegSwing, sitLegPose, _seatBlend);
            float rightLegRotation = Mathf.Lerp(-standLegSwing, sitLegPose, _seatBlend);
            float leftArmRotation = Mathf.Lerp(standArmSwing, leftSitArmPose, _seatBlend);
            float rightArmRotation = Mathf.Lerp(-standArmSwing, rightSitArmPose, _seatBlend);
            float seatedLegSplay = Mathf.Lerp(0f, 4f, _seatBlend);

            if (_leftLegPivot != null)
            {
                _leftLegPivot.localRotation = Quaternion.Euler(leftLegRotation, 0f, -seatedLegSplay);
            }

            if (_rightLegPivot != null)
            {
                _rightLegPivot.localRotation = Quaternion.Euler(rightLegRotation, 0f, seatedLegSplay);
            }

            if (_leftArmPivot != null)
            {
                _leftArmPivot.localRotation = Quaternion.Euler(leftArmRotation, 0f, -4f);
            }

            if (_rightArmPivot != null)
            {
                _rightArmPivot.localRotation = Quaternion.Euler(rightArmRotation, 0f, 4f);
            }

            if (_head != null)
            {
                float headBob = (0.01f * locomotion) * Mathf.Sin(_walkPhase * Mathf.PI * 2f);
                Vector3 local = _head.localPosition;
                local.y = 0.18f + headBob;
                _head.localPosition = local;
            }

            if (_torso != null)
            {
                float sitLean = Mathf.Lerp(0f, 7f, _seatBlend);
                _torso.localRotation = Quaternion.Euler(sitLean, 0f, 0f);
            }

            if (_hip != null)
            {
                Vector3 hipPos = _hip.localPosition;
                hipPos.y = Mathf.Lerp(0.95f, 0.76f, _seatBlend);
                hipPos.z = Mathf.Lerp(0f, -0.04f, _seatBlend);
                _hip.localPosition = hipPos;
            }
        }
    }
}
