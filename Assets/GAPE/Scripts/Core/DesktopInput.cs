using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Gape
{
    /// Keyboard and mouse for the no-headset test mode, on whichever input backend the project has active.
    public static class DesktopInput
    {
#if ENABLE_INPUT_SYSTEM
        public static bool Look => Mouse.current != null && Mouse.current.rightButton.isPressed;
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.1f : Vector2.zero;
        public static bool Click => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static Vector2 MousePos => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        static bool K(Key k) => Keyboard.current != null && Keyboard.current[k].isPressed;
        public static bool TorchPressed => Keyboard.current != null && Keyboard.current[Key.F].wasPressedThisFrame;
        public static Vector2 Move => new Vector2((K(Key.D) ? 1 : 0) - (K(Key.A) ? 1 : 0), (K(Key.W) ? 1 : 0) - (K(Key.S) ? 1 : 0));
        public static bool Run => K(Key.LeftShift);
#elif ENABLE_LEGACY_INPUT_MANAGER
        public static bool Look => Input.GetMouseButton(1);
        public static Vector2 MouseDelta => new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        public static bool Click => Input.GetMouseButtonDown(0);
        public static Vector2 MousePos => Input.mousePosition;
        public static bool TorchPressed => Input.GetKeyDown(KeyCode.F);
        public static Vector2 Move => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        public static bool Run => Input.GetKey(KeyCode.LeftShift);
#else
        public static bool Look => false;
        public static Vector2 MouseDelta => Vector2.zero;
        public static bool Click => false;
        public static Vector2 MousePos => Vector2.zero;
        public static bool TorchPressed => false;
        public static Vector2 Move => Vector2.zero;
        public static bool Run => false;
#endif
    }
}
