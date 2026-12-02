using UnityEngine;
#if ENABLE_INPUT_SYSTEM && MOMENTUM_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
#endif

namespace SleepyE5.MomentumKit
{
    public enum PadButton
    {
        None,
        South,
        East,
        West,
        North
    }

    /// <summary>
    /// Keyboard, mouse and gamepad input for the motors. Uses the old Input Manager when it is on and
    /// the Input System package otherwise.
    /// </summary>
    public static class MotorInput
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        // Input Manager mouse axes report 0.05 per pixel at their default sensitivity.
        const float MousePixelsPerAxisUnit = 20f;

        public static Vector2 Move => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        public static Vector2 Look =>
            new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * MousePixelsPerAxisUnit;

        public static bool Held(KeyCode key, PadButton pad) =>
            Input.GetKey(key) || (pad != PadButton.None && Input.GetKey(JoystickKey(pad)));

        public static bool Pressed(KeyCode key, PadButton pad) =>
            Input.GetKeyDown(key) || (pad != PadButton.None && Input.GetKeyDown(JoystickKey(pad)));

        static KeyCode JoystickKey(PadButton pad) => KeyCode.JoystickButton0 + ((int)pad - 1);

#elif ENABLE_INPUT_SYSTEM && MOMENTUM_INPUT_SYSTEM
        // Pixels per second of mouse movement that a fully tilted stick stands for.
        const float StickLookSpeed = 900f;

        static readonly Dictionary<KeyCode, Key> Keys = new Dictionary<KeyCode, Key>();

        public static Vector2 Move
        {
            get
            {
                Vector2 move = Vector2.zero;
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    move.x = Axis(keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed,
                        keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed);
                    move.y = Axis(keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed,
                        keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed);
                }

                if (move == Vector2.zero && Gamepad.current != null)
                {
                    move = Gamepad.current.leftStick.ReadValue();
                }

                return move;
            }
        }

        public static Vector2 Look
        {
            get
            {
                Vector2 look = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
                if (Gamepad.current != null)
                {
                    look += Gamepad.current.rightStick.ReadValue() * (StickLookSpeed * Time.deltaTime);
                }

                return look;
            }
        }

        public static bool Held(KeyCode key, PadButton pad)
        {
            return (TryGetKey(key, out Key mapped) && Keyboard.current[mapped].isPressed)
                || (TryGetButton(pad, out var button) && button.isPressed);
        }

        public static bool Pressed(KeyCode key, PadButton pad)
        {
            return (TryGetKey(key, out Key mapped) && Keyboard.current[mapped].wasPressedThisFrame)
                || (TryGetButton(pad, out var button) && button.wasPressedThisFrame);
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);

        static bool TryGetKey(KeyCode code, out Key key)
        {
            if (!Keys.TryGetValue(code, out key))
            {
                string name = code.ToString().Replace("Control", "Ctrl").Replace("Alpha", "Digit").Replace("Return", "Enter");
                Enum.TryParse(name, out key);
                Keys[code] = key;
            }

            return key != Key.None && Keyboard.current != null;
        }

        static bool TryGetButton(PadButton pad, out UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            Gamepad gamepad = Gamepad.current;
            button = null;
            if (gamepad != null)
            {
                switch (pad)
                {
                    case PadButton.South: button = gamepad.buttonSouth; break;
                    case PadButton.East: button = gamepad.buttonEast; break;
                    case PadButton.West: button = gamepad.buttonWest; break;
                    case PadButton.North: button = gamepad.buttonNorth; break;
                }
            }

            return button != null;
        }

#else
        public static Vector2 Move => Vector2.zero;
        public static Vector2 Look => Vector2.zero;
        public static bool Held(KeyCode key, PadButton pad) => false;
        public static bool Pressed(KeyCode key, PadButton pad) => false;
#endif
    }
}
