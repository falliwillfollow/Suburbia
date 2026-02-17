using UnityEngine;
using UnityEngine.InputSystem;

namespace Suburbia.Voxel
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float sprintMultiplier = 1.8f;
        [SerializeField] private float jumpVelocity = 5f;
        [SerializeField] private float lookSensitivity = 0.14f;
        [SerializeField] private float groundedProbeDistance = 0.15f;
        [SerializeField] private float eyeHeight = 1.6f;
        [SerializeField] private LayerMask groundMask = ~0;

        private Rigidbody _rigidbody;
        private CapsuleCollider _capsule;
        private Camera _camera;

        private float _yaw;
        private float _pitch;
        private Vector2 _moveInput;
        private bool _jumpQueued;
        private bool _cursorLocked = true;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            _camera = GetComponentInChildren<Camera>();

            if (_camera == null)
            {
                var cameraObject = new GameObject("PlayerCamera");
                cameraObject.transform.SetParent(transform, false);
                _camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }

            Vector3 cameraLocal = _camera.transform.localPosition;
            cameraLocal.y = eyeHeight;
            _camera.transform.localPosition = cameraLocal;

            _rigidbody.freezeRotation = true;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            _capsule.height = 1.8f;
            _capsule.radius = 0.35f;
            _capsule.center = new Vector3(0f, 0.9f, 0f);

            SetCursorLock(true);
            SyncLookFromTransform();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                SetCursorLock(false);
            }

            if (mouse != null && mouse.middleButton.wasPressedThisFrame)
            {
                SetCursorLock(true);
            }

            _moveInput = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) _moveInput.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) _moveInput.y -= 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) _moveInput.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) _moveInput.x += 1f;
            if (_moveInput.sqrMagnitude > 1f)
            {
                _moveInput.Normalize();
            }

            if ((keyboard.spaceKey.wasPressedThisFrame || keyboard.pageUpKey.wasPressedThisFrame) && IsGrounded())
            {
                _jumpQueued = true;
            }

            if (_cursorLocked && mouse != null)
            {
                Vector2 mouseDelta = mouse.delta.ReadValue();
                _yaw += mouseDelta.x * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - (mouseDelta.y * lookSensitivity), -89f, 89f);
            }

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _camera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void FixedUpdate()
        {
            Keyboard keyboard = Keyboard.current;
            bool sprint = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            float speed = moveSpeed * (sprint ? sprintMultiplier : 1f);

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 desired = (right * _moveInput.x + forward * _moveInput.y) * speed;

            Vector3 velocity = _rigidbody.linearVelocity;
            velocity.x = desired.x;
            velocity.z = desired.z;

            if (_jumpQueued)
            {
                velocity.y = jumpVelocity;
                _jumpQueued = false;
            }

            _rigidbody.linearVelocity = velocity;
        }

        public void TeleportToWorldPose(Vector3 worldPosition, Vector3 lookTarget)
        {
            _rigidbody.position = worldPosition;
            _rigidbody.linearVelocity = Vector3.zero;

            Vector3 forward = lookTarget - worldPosition;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
            {
                _yaw = Quaternion.LookRotation(forward.normalized, Vector3.up).eulerAngles.y;
            }

            Vector3 toTarget = (lookTarget - worldPosition).normalized;
            _pitch = Mathf.Clamp(-Mathf.Asin(toTarget.y) * Mathf.Rad2Deg, -89f, 89f);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _camera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private bool IsGrounded()
        {
            float rayLength = Mathf.Max(0.05f, groundedProbeDistance + 0.05f);
            float spread = _capsule.radius * 0.65f;
            Vector3 baseOrigin = transform.position + Vector3.up * 0.05f;

            if (Physics.Raycast(baseOrigin, Vector3.down, rayLength, groundMask, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            Vector3 right = transform.right * spread;
            Vector3 forward = transform.forward * spread;

            if (Physics.Raycast(baseOrigin + right, Vector3.down, rayLength, groundMask, QueryTriggerInteraction.Ignore)) return true;
            if (Physics.Raycast(baseOrigin - right, Vector3.down, rayLength, groundMask, QueryTriggerInteraction.Ignore)) return true;
            if (Physics.Raycast(baseOrigin + forward, Vector3.down, rayLength, groundMask, QueryTriggerInteraction.Ignore)) return true;
            if (Physics.Raycast(baseOrigin - forward, Vector3.down, rayLength, groundMask, QueryTriggerInteraction.Ignore)) return true;

            return false;
        }

        private void SyncLookFromTransform()
        {
            _yaw = transform.eulerAngles.y;
            _pitch = 0f;
        }

        private void SetCursorLock(bool shouldLock)
        {
            _cursorLocked = shouldLock;
            Cursor.lockState = shouldLock ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !shouldLock;
        }
    }
}
