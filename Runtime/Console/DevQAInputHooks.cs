using System;
using UnityEngine;

namespace Haru.Diagnostics.Console
{
    /// <summary>
    /// Decoupled runtime input bridge hooks allowing optional input backends (such as <c>Haru.Diagnostics.InputSystem</c>
    /// or custom game input wrappers) to drive the Bug Reporter and Debug Console without requiring a hard
    /// assembly dependency on <c>Unity.InputSystem</c>.
    /// </summary>
    public static class DevQAInputHooks
    {
        /// <summary>
        /// Gets or sets whether the optional New Input System bridge is actively handling input polling.
        /// When <c>true</c>, legacy <see cref="Input"/> fallback polling is suppressed.
        /// </summary>
        public static bool IsInputSystemBridgeActive { get; set; }

        /// <summary>
        /// Optional custom predicate invoked each frame to test whether a <see cref="KeyCode"/> was pressed this frame.
        /// </summary>
        public static Func<KeyCode, bool> CustomKeyDownProvider { get; set; }

        /// <summary>
        /// Resets static hook state on subsystem registration for Enter Play Mode without Domain Reload.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsInputSystemBridgeActive = false;
            CustomKeyDownProvider = null;
        }

        /// <summary>
        /// Checks whether <paramref name="key"/> was pressed this frame via <see cref="CustomKeyDownProvider"/>
        /// or Legacy Input Manager fallback (when enabled and not superseded by the New Input System bridge).
        /// </summary>
        /// <param name="key">The key to query.</param>
        /// <returns><c>true</c> if the key was pressed this frame; otherwise <c>false</c>.</returns>
        public static bool WasKeyPressedThisFrame(KeyCode key)
        {
            if (key == KeyCode.None)
                return false;

            if (CustomKeyDownProvider != null)
                return CustomKeyDownProvider(key);

            if (IsInputSystemBridgeActive)
                return false;

#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#else
            return false;
#endif
        }
    }
}
