using System;
using System.Collections.Generic;
using System.Linq;

namespace Claudia
{
    sealed partial class Pet
    {
        static bool SettingOn(string key) => !Store.Settings.TryGetValue(key, out var v) || !(v is bool b) || b;
        static bool PortraitIdle => Store.Settings.TryGetValue("portraitIdle", out var value) && value is bool enabled && enabled;
        static double SoundVolume
        {
            get
            {
                if (!Store.Settings.TryGetValue("soundVolume", out var v) || !(v is int || v is double || v is decimal)) return 0.7;
                var n = Convert.ToDouble(v);
                return double.IsNaN(n) || double.IsInfinity(n) ? 0.7 : Math.Max(0.0, Math.Min(1.0, Math.Round(n, 2)));
            }
        }
        static string IdleFrequency => Store.Settings.TryGetValue("idleFrequency", out var v) && v is string s &&
            new[] { "quiet", "normal", "lively" }.Contains(s) ? s : "normal";
        Dictionary<string, object> BehaviorState() => new Dictionary<string, object> {
            ["portraitIdle"] = Store.CodexMode && PortraitIdle,
            ["idleEnabled"] = SettingOn("idleEnabled"), ["idleFrequency"] = IdleFrequency,
            ["clickBounce"] = SettingOn("clickBounce"), ["tumbleActions"] = SettingOn("tumbleActions"),
            ["soundEnabled"] = SettingOn("soundEnabled"), ["soundVolume"] = SoundVolume, ["soundWork"] = SettingOn("soundWork"),
        };
        void SetBehavior(string key, object value)
        {
            if (key == "portraitIdle" || key == "idleEnabled" || key == "clickBounce" || key == "tumbleActions" || key == "soundEnabled" || key == "soundWork")
            {
                if (!(value is bool)) return; Store.Settings[key] = value;
            }
            else if (key == "soundVolume")
            {
                if (!(value is int || value is double || value is decimal)) return;
                var n = Convert.ToDouble(value);
                if (double.IsNaN(n) || double.IsInfinity(n)) return;
                Store.Settings[key] = Math.Max(0.0, Math.Min(1.0, Math.Round(n, 2)));
            }
            else if (key == "idleFrequency") {
                if (!(value is string s) || !new[] { "quiet", "normal", "lively" }.Contains(s)) return;
                Store.Settings[key] = s;
            } else return;
            Store.SaveSettings(); Js($"setBehavior({Store.Json.Serialize(BehaviorState())})");
        }
    }
}
