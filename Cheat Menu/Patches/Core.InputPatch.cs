/*
 * Modern Cheat Menu
 * Core.InputPatch.cs
 */

namespace Modern_Cheat_Menu
{
    public partial class Core
    {
        // Masks GameInput queries while the menu is open. Input messages still reach GameInput,
        // so its button state stays in sync and the held item stays equipped.
        private static bool _blockGameInput;
        private bool _wasTypingBeforeMenu;

        private void InitializeInputPatch()
        {
            try
            {
                var gameInput = typeof(Il2CppScheduleOne.GameInput);
                var blockButton = new HarmonyMethod(typeof(Core).GetMethod(nameof(BlockButtonPrefix), BindingFlags.Static | BindingFlags.NonPublic));

                foreach (var name in new[] { "GetButton", "GetButtonDown", "GetButtonUp" })
                {
                    _harmony.Patch(gameInput.GetMethod(name, BindingFlags.Static | BindingFlags.Public), prefix: blockButton);
                }

                _harmony.Patch(gameInput.GetProperty("MouseScrollDelta").GetMethod,
                    prefix: new HarmonyMethod(typeof(Core).GetMethod(nameof(BlockScrollPrefix), BindingFlags.Static | BindingFlags.NonPublic)));
                _harmony.Patch(gameInput.GetProperty("MotionAxis").GetMethod,
                    prefix: new HarmonyMethod(typeof(Core).GetMethod(nameof(BlockMotionPrefix), BindingFlags.Static | BindingFlags.NonPublic)));

                LoggerInstance.Msg("Input patch integrated successfully");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Failed to initialize input patch: {ex.Message}");
            }
        }

        // Called on menu open/close.
        private void SetGameInputBlocked(bool blocked)
        {
            if (blocked == _blockGameInput)
                return;

            _blockGameInput = blocked;

            try
            {
                // IsTyping is the game's own flag for suppressing hotkeys (hotbar digits, etc.) while typing.
                if (blocked)
                {
                    _wasTypingBeforeMenu = Il2CppScheduleOne.GameInput.IsTyping;
                    Il2CppScheduleOne.GameInput.IsTyping = true;
                }
                else
                {
                    Il2CppScheduleOne.GameInput.IsTyping = _wasTypingBeforeMenu;
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error toggling GameInput.IsTyping: {ex.Message}");
            }
        }

        private static bool BlockButtonPrefix(ref bool __result)
        {
            if (!_blockGameInput)
                return true;

            __result = false;
            return false;
        }

        private static bool BlockScrollPrefix(ref float __result)
        {
            if (!_blockGameInput)
                return true;

            __result = 0f;
            return false;
        }

        private static bool BlockMotionPrefix(ref Vector2 __result)
        {
            if (!_blockGameInput)
                return true;

            __result = Vector2.zero;
            return false;
        }
    }
}
