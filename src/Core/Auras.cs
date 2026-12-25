using System.Collections.Generic;
using Lua;

namespace ShorelandsMods.Core
{
    // The aura: one strength (0 to 255) per effect at the start of the bytes the server sends; colours follow them.
    internal static class Auras
    {
        // In the game's order (PlayerAuraLooks.EffectFor); AuraArea checks it against the game.
        public static readonly string[] Effects =
        {
            "heat_haze",
            "bubble_rain",
            "rising_rocks",
            "wind_spiral",
            "cold",
            "static_field",
            "wisp",
            "arrow_strike",
            "glow_dust",
            "acid_blisters",
            "footprints",
            "eye_color",
            "light_beams",
            "afterimage",
            "void_holes",
            "power_aura",
            "floating_crystal",
            "reverb_pulse",
            "pendulum_orb",
            "infinity_loop",
        };

        public static readonly byte[] None = new byte[Effects.Length];

        // "HeatHazeFX" -> "heat_haze".
        public static string NameOf(string effectType)
        {
            string s = effectType.EndsWith("FX") ? effectType.Substring(0, effectType.Length - 2) : effectType;
            var name = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                if (char.IsUpper(c) && name.Length > 0)
                    name.Append('_');
                name.Append(char.ToLowerInvariant(c));
            }
            return name.ToString();
        }

        public static LuaTable Table(byte[] looks)
        {
            var t = new LuaTable(0, Effects.Length);
            for (int i = 0; i < Effects.Length; i++)
                t[Effects[i]] = (double)looks[i];
            return t;
        }

        public sealed class SameStrengths : IEqualityComparer<byte[]>
        {
            public bool Equals(byte[] a, byte[] b)
            {
                if (ReferenceEquals(a, b))
                    return true;
                for (int i = 0; i < Effects.Length; i++)
                    if (a[i] != b[i])
                        return false;
                return true;
            }

            public int GetHashCode(byte[] looks) => looks[0];
        }
    }
}
