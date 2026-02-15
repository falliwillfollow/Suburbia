using UnityEngine;
using UnityEngine.InputSystem;

namespace Suburbia.Voxel
{
    public sealed class QuickFlyController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 8f;
        [SerializeField] private float sprintMultiplier = 2.5f;
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private bool lockCursorOnStart = true;

        private float _yaw;
        private float _pitch;
        private bool _cursorLocked;

        private void OnEnable()
        {
            SnapLookToCurrentRotation();
            SetCursorLock(lockCursorOnStart);
        }

        private void OnDisable()
        {
            SetCursorLock(false);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                SetCursorLock(false);
            }

            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                SetCursorLock(true);
            }

            if (_cursorLocked && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - (delta.y * lookSensitivity), -89f, 89f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            Vector3 localMove = Vector3.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) localMove.z += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) localMove.z -= 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) localMove.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) localMove.x += 1f;
            if (keyboard.spaceKey.isPressed || keyboard.pageUpKey.isPressed) localMove.y += 1f;
            if (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed || keyboard.pageDownKey.isPressed) localMove.y -= 1f;

            bool sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            float speed = moveSpeed * (sprint ? sprintMultiplier : 1f);

            Vector3 planar = new Vector3(localMove.x, 0f, localMove.z);
            if (planar.sqrMagnitude > 1f)
            {
                planar.Normalize();
            }

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward.Normalize();
            }

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 move = (right * planar.x) + (forward * planar.z) + (Vector3.up * localMove.y);
            transform.position += move * speed * Time.unscaledDeltaTime;
        }

        public void SnapLookToCurrentRotation()
        {
            Vector3 euler = transform.rotation.eulerAngles;
            _yaw = euler.y;
            _pitch = NormalizeAngle(euler.x);
        }

        public void SetCursorLock(bool shouldLock)
        {
            _cursorLocked = shouldLock;
            Cursor.lockState = shouldLock ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !shouldLock;
        }

        private static float NormalizeAngle(float angle)
        {
            while (angle > 180f)
            {
                angle -= 360f;
            }

            return angle;
        }
    }
}
