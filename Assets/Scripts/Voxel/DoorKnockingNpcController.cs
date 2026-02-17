using System.Collections.Generic;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class DoorKnockingNpcController : MonoBehaviour
    {
        private enum NpcState
        {
            WaitingForWorld,
            Walking,
            Knocking,
            Greeting
        }

        [SerializeField] private float walkSpeed = 1.1f;
        [SerializeField] private float turnSpeedDegrees = 220f;
        [SerializeField] private float waypointReachDistance = 0.2f;
        [SerializeField] private float knockDurationSeconds = 1.9f;
        [SerializeField] private float knockCadence = 1.75f;
        [SerializeField] private float greetingPauseSeconds = 3f;
        [SerializeField] private float residentArrivalTimeoutSeconds = 8f;

        private static readonly Dictionary<Color32, Material> MaterialCache = new();

        private readonly List<NpcPatrolStop> _route = new(24);

        private NpcState _state = NpcState.WaitingForWorld;
        private int _routeIndex;
        private float _moveBlend;
        private float _walkPhase;
        private float _knockTimer;
        private float _knockPhase;
        private float _greetingTimer;
        private float _residentWaitTimer;
        private int _activeDoorHouseIndex = -1;
        private Vector3 _activeDoorLookTarget;
        private HouseResidentNpcController _activeResident;

        private Transform _rigRoot;
        private Transform _torso;
        private Transform _head;
        private Transform _leftArmPivot;
        private Transform _leftForearmPivot;
        private Transform _rightArmPivot;
        private Transform _rightForearmPivot;
        private Transform _leftLegPivot;
        private Transform _rightLegPivot;

        public int RouteCount => _route.Count;
        public int ActiveDoorHouseIndex => _activeDoorHouseIndex;
        public int DoorStopCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _route.Count; i++)
                {
                    if (_route[i].IsDoor)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        private void Awake()
        {
            BuildRig();
        }

        private void Update()
        {
            if (_state == NpcState.WaitingForWorld)
            {
                TryStartRoute();
                ApplyAnimation(Time.deltaTime);
                return;
            }

            float dt = Time.deltaTime;
            switch (_state)
            {
                case NpcState.Walking:
                    UpdateWalking(dt);
                    break;
                case NpcState.Knocking:
                    UpdateKnocking(dt);
                    break;
                case NpcState.Greeting:
                    UpdateGreeting(dt);
                    break;
            }

            SnapToGround(dt);
            ApplyAnimation(dt);
        }

        private void TryStartRoute()
        {
            VoxelWorld world = Object.FindFirstObjectByType<VoxelWorld>();
            if (world == null || !world.IsInitialized)
            {
                return;
            }

            TestSceneBuilder.BuildNpcDoorPatrolRoute(_route);
            if (_route.Count < 2)
            {
                return;
            }

            transform.position = _route[0].PositionWorld;
            SnapToGroundImmediate();

            Vector3 toFirstWalkTarget = _route[1].PositionWorld - transform.position;
            toFirstWalkTarget.y = 0f;
            if (toFirstWalkTarget.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(toFirstWalkTarget.normalized, Vector3.up);
            }

            _routeIndex = 1;
            _state = NpcState.Walking;
        }

        private void UpdateWalking(float dt)
        {
            if (_route.Count == 0)
            {
                _moveBlend = 0f;
                return;
            }

            NpcPatrolStop stop = _route[_routeIndex];
            Vector3 target = stop.PositionWorld;
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;

            float distance = toTarget.magnitude;
            if (distance <= waypointReachDistance)
            {
                _moveBlend = 0f;
                if (stop.IsDoor)
                {
                    BeginDoorInteraction(stop);
                }
                else
                {
                    AdvanceRouteIndex();
                }

                return;
            }

            Vector3 dir = toTarget / Mathf.Max(distance, 0.0001f);
            Quaternion desired = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeedDegrees * dt);

            float step = Mathf.Min(distance, walkSpeed * dt);
            transform.position += dir * step;
            _moveBlend = Mathf.Clamp01(step / Mathf.Max(walkSpeed * dt, 0.0001f));
        }

        private void BeginDoorInteraction(NpcPatrolStop stop)
        {
            _state = NpcState.Knocking;
            _knockTimer = 0f;
            _knockPhase = 0f;
            _residentWaitTimer = 0f;

            _activeDoorHouseIndex = stop.HouseIndex;
            _activeDoorLookTarget = stop.LookTargetWorld;
            FaceTarget(_activeDoorLookTarget, 1f);

            _activeResident = null;
            if (_activeDoorHouseIndex >= 0)
            {
                HouseResidentNpcController resident = HouseResidentNpcController.FindByHouseIndex(_activeDoorHouseIndex);
                if (resident != null && resident.BeginDoorAnswer(transform, greetingPauseSeconds))
                {
                    _activeResident = resident;
                }
            }
        }

        private void UpdateKnocking(float dt)
        {
            _moveBlend = 0f;
            FaceTarget(_activeDoorLookTarget, dt);

            _knockTimer += dt;
            _knockPhase += dt * knockCadence;

            if (_activeResident != null)
            {
                _residentWaitTimer += dt;
                if (_activeResident.IsGreeting)
                {
                    _state = NpcState.Greeting;
                    _greetingTimer = greetingPauseSeconds;
                    return;
                }

                if (_residentWaitTimer >= residentArrivalTimeoutSeconds)
                {
                    FinishDoorInteractionAndAdvance();
                }

                return;
            }

            if (_knockTimer >= knockDurationSeconds)
            {
                FinishDoorInteractionAndAdvance();
            }
        }

        private void UpdateGreeting(float dt)
        {
            _moveBlend = 0f;
            if (_activeResident != null)
            {
                FaceTarget(_activeResident.transform.position, dt);
            }
            else
            {
                FaceTarget(_activeDoorLookTarget, dt);
            }

            _greetingTimer -= dt;
            if (_greetingTimer <= 0f)
            {
                if (_activeResident != null)
                {
                    _activeResident.EndGreetingAndReturn();
                }

                FinishDoorInteractionAndAdvance();
            }
        }

        private void FinishDoorInteractionAndAdvance()
        {
            _state = NpcState.Walking;
            _activeResident = null;
            _activeDoorHouseIndex = -1;
            _residentWaitTimer = 0f;
            _greetingTimer = 0f;
            AdvanceRouteIndex();
        }

        private void AdvanceRouteIndex()
        {
            if (_route.Count == 0)
            {
                _routeIndex = 0;
                return;
            }

            _routeIndex++;
            if (_routeIndex >= _route.Count)
            {
                _routeIndex = 0;
            }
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

        private void SnapToGround(float dt)
        {
            Vector3 rayOrigin = transform.position + Vector3.up * 2.4f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                float targetY = hit.point.y + 0.01f;
                Vector3 pos = transform.position;
                pos.y = Mathf.Lerp(pos.y, targetY, Mathf.Clamp01(dt * 12f));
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

            Transform hip = new GameObject("Hip").transform;
            hip.SetParent(_rigRoot, false);
            hip.localPosition = new Vector3(0f, 0.95f, 0f);

            _torso = CreateCubePart("Torso", hip, new Vector3(0f, 0.18f, 0f), new Vector3(0.44f, 0.75f, 0.22f), new Color32(68, 84, 112, 255));
            CreateCubePart("Pelvis", hip, new Vector3(0f, -0.2f, 0f), new Vector3(0.42f, 0.26f, 0.22f), new Color32(42, 48, 60, 255));

            Transform neck = new GameObject("Neck").transform;
            neck.SetParent(hip, false);
            neck.localPosition = new Vector3(0f, 0.67f, 0f);
            _head = CreateCubePart("Head", neck, new Vector3(0f, 0.18f, 0f), new Vector3(0.30f, 0.36f, 0.28f), new Color32(225, 193, 162, 255));
            CreateCubePart("Hair", _head, new Vector3(0f, 0.18f, 0f), new Vector3(0.31f, 0.12f, 0.29f), new Color32(52, 35, 28, 255));

            _leftArmPivot = CreateLimbPivot("LeftArmPivot", hip, new Vector3(-0.29f, 0.44f, 0f));
            CreateCubePart("LeftUpperArm", _leftArmPivot, new Vector3(0f, -0.24f, 0f), new Vector3(0.14f, 0.48f, 0.14f), new Color32(70, 88, 116, 255));
            _leftForearmPivot = CreateLimbPivot("LeftForearmPivot", _leftArmPivot, new Vector3(0f, -0.46f, 0f));
            CreateCubePart("LeftForearm", _leftForearmPivot, new Vector3(0f, -0.18f, 0f), new Vector3(0.12f, 0.36f, 0.12f), new Color32(225, 193, 162, 255));

            _rightArmPivot = CreateLimbPivot("RightArmPivot", hip, new Vector3(0.29f, 0.44f, 0f));
            CreateCubePart("RightUpperArm", _rightArmPivot, new Vector3(0f, -0.24f, 0f), new Vector3(0.14f, 0.48f, 0.14f), new Color32(70, 88, 116, 255));
            _rightForearmPivot = CreateLimbPivot("RightForearmPivot", _rightArmPivot, new Vector3(0f, -0.46f, 0f));
            CreateCubePart("RightForearm", _rightForearmPivot, new Vector3(0f, -0.18f, 0f), new Vector3(0.12f, 0.36f, 0.12f), new Color32(225, 193, 162, 255));

            _leftLegPivot = CreateLimbPivot("LeftLegPivot", hip, new Vector3(-0.12f, -0.34f, 0f));
            CreateCubePart("LeftLeg", _leftLegPivot, new Vector3(0f, -0.34f, 0f), new Vector3(0.16f, 0.68f, 0.16f), new Color32(44, 54, 74, 255));
            CreateCubePart("LeftFoot", _leftLegPivot, new Vector3(0f, -0.72f, 0.09f), new Vector3(0.18f, 0.10f, 0.30f), new Color32(32, 36, 44, 255));

            _rightLegPivot = CreateLimbPivot("RightLegPivot", hip, new Vector3(0.12f, -0.34f, 0f));
            CreateCubePart("RightLeg", _rightLegPivot, new Vector3(0f, -0.34f, 0f), new Vector3(0.16f, 0.68f, 0.16f), new Color32(44, 54, 74, 255));
            CreateCubePart("RightFoot", _rightLegPivot, new Vector3(0f, -0.72f, 0.09f), new Vector3(0.18f, 0.10f, 0.30f), new Color32(32, 36, 44, 255));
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
                name = $"NpcMat_{color.r}_{color.g}_{color.b}"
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
                material.SetFloat("_Smoothness", 0.32f);
            }

            MaterialCache[color] = material;
            return material;
        }

        private void ApplyAnimation(float dt)
        {
            float locomotion = Mathf.Clamp01(_moveBlend);
            _walkPhase += dt * Mathf.Lerp(0.9f, 2.2f, locomotion);

            float walkSin = Mathf.Sin(_walkPhase * Mathf.PI * 2f);
            float legSwing = walkSin * (20f * locomotion);
            float armSwing = -walkSin * (16f * locomotion);

            if (_leftLegPivot != null)
            {
                _leftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            }

            if (_rightLegPivot != null)
            {
                _rightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
            }

            if (_leftArmPivot != null)
            {
                _leftArmPivot.localRotation = Quaternion.Euler(armSwing, 0f, -3f);
            }

            if (_leftForearmPivot != null)
            {
                _leftForearmPivot.localRotation = Quaternion.Euler(-10f + (4f * locomotion), 0f, 0f);
            }

            if (_state == NpcState.Knocking)
            {
                float knockWave = Mathf.Sin(_knockPhase * Mathf.PI * 2f);
                if (_rightArmPivot != null)
                {
                    _rightArmPivot.localRotation = Quaternion.Euler(-44f + (10f * knockWave), 0f, 8f);
                }

                if (_rightForearmPivot != null)
                {
                    float forearm = -22f + (Mathf.Max(0f, knockWave) * 44f);
                    _rightForearmPivot.localRotation = Quaternion.Euler(forearm, 0f, 0f);
                }
            }
            else
            {
                if (_rightArmPivot != null)
                {
                    _rightArmPivot.localRotation = Quaternion.Euler(-armSwing, 0f, 3f);
                }

                if (_rightForearmPivot != null)
                {
                    _rightForearmPivot.localRotation = Quaternion.Euler(-10f + (4f * locomotion), 0f, 0f);
                }
            }

            if (_head != null)
            {
                float headBob = (0.012f * locomotion) * Mathf.Sin(_walkPhase * Mathf.PI * 2f);
                Vector3 lp = _head.localPosition;
                lp.y = 0.18f + headBob;
                _head.localPosition = lp;
            }

            if (_torso != null)
            {
                float torsoLean = locomotion * 2.5f;
                _torso.localRotation = Quaternion.Euler(torsoLean, 0f, 0f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (_route == null || _route.Count < 2)
            {
                return;
            }

            Gizmos.color = new Color(0.35f, 0.9f, 0.95f, 0.9f);
            for (int i = 0; i < _route.Count; i++)
            {
                Vector3 a = _route[i].PositionWorld;
                Vector3 b = _route[(i + 1) % _route.Count].PositionWorld;
                Gizmos.DrawLine(a, b);
                Gizmos.DrawSphere(a, _route[i].IsDoor ? 0.09f : 0.05f);
            }
        }
    }
}
