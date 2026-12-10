using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SecondCatch.Input
{
    public enum StationAction { LowerNet, RaiseNet, LowerSail, RaiseSail }

    /// <summary>Net and sail are exclusive stations. They may share keys, but their opposite actions may not.</summary>
    public static class StationBindings
    {
        private const string Preference = "settings.stationKeys.v1";
        private static readonly Key[] Defaults = { Key.DownArrow, Key.UpArrow, Key.DownArrow, Key.UpArrow };
        private static Key[] _keys;
        private static string _preference = Preference;
        public static event Action Changed;

        internal static void Reload(string preference = Preference)
        {
            _preference = preference;
            _keys = (Key[])Defaults.Clone();
            string[] saved = PlayerPrefs.GetString(preference, "").Split(',');
            if (saved.Length != _keys.Length) return;
            for (int i = 0; i < _keys.Length; i += 2)
            {
                if (!Enum.TryParse(saved[i], out Key lower) || !Allowed(lower)
                    || !Enum.TryParse(saved[i + 1], out Key raise) || !Allowed(raise) || lower == raise) continue;
                _keys[i] = lower;
                _keys[i + 1] = raise;
            }
        }

        public static Key GetKey(StationAction action)
        {
            if (_keys == null) Reload();
            return _keys[(int)action];
        }

        public static string GetLabel(StationAction action)
        {
            Key key = GetKey(action);
            return key switch
            {
                Key.UpArrow => "↑",
                Key.DownArrow => "↓",
                Key.LeftArrow => "←",
                Key.RightArrow => "→",
                _ => Keyboard.current?[key].displayName ?? key.ToString()
            };
        }

        // Restrict rebinds to station-safe keys. E, V, 1 and 2 still dispatch global actions.
        private static bool Allowed(Key key) => (key >= Key.A && key <= Key.Z && key != Key.E && key != Key.V)
            || (key >= Key.Digit3 && key <= Key.Digit9)
            || key == Key.Digit0 || key == Key.LeftArrow || key == Key.RightArrow
            || key == Key.UpArrow || key == Key.DownArrow;

        public static bool TryBind(StationAction action, Key key, out string error)
        {
            error = null;
            if (!Enum.IsDefined(typeof(StationAction), action) || !Allowed(key))
                error = "Выберите свободную букву, цифру или стрелку.";
            else if (GetKey((StationAction)((int)action ^ 1)) == key)
                error = "Эта клавиша уже управляет противоположным действием на станции.";
            if (error != null) return false;
            _keys[(int)action] = key;
            PlayerPrefs.SetString(_preference, string.Join(",", _keys));
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        public static void ResetDefaults()
        {
            _keys = (Key[])Defaults.Clone();
            PlayerPrefs.DeleteKey(_preference);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        internal static float Axis(StationAction positive, StationAction negative)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return 0f;
            return (keyboard[GetKey(positive)].isPressed ? 1f : 0f)
                   - (keyboard[GetKey(negative)].isPressed ? 1f : 0f);
        }
    }
}
