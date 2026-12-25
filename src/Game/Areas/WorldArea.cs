using System;
using System.Runtime.CompilerServices;
using Lua;
using ReworkedCopium;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;

namespace ShorelandsMods.Game.Areas
{
    // Ambience everyone sees: light and weather.
    internal sealed class WorldArea : Area
    {
        // Below this light level it counts as night; the world clock ramps the light from 1 to 0.4.
        const double NightBelow = 0.7;
        const double RampSeconds = 2;

        static WorldArea instance;
        GameHook dayNight,
            snowLook,
            fireflies,
            lightEvents;
        readonly WeatherWatch weather = new WeatherWatch();
        readonly FireflyWatch fireflyWatch = new FireflyWatch();
        double lastLevel = double.NaN,
            lastChange = double.NegativeInfinity;
        int direction;

        public WorldArea()
        {
            instance = this;
        }

        public override string Name => "World";

        protected internal override void Register(AreaSetup s)
        {
            dayNight = s.Hook("NetworkDayNight.Instance, currentIntensity, isRaining", "light and rain", TouchDayNight);
            snowLook = s.Hook("NetworkDayNight.snow, snowObject", "snow", TouchSnow);
            fireflies = s.Hook("NetworkDayNight.fireflies", "the fireflies", TouchFireflies);
            lightEvents = s.Hook("NetworkDayNight.OnIntensityUpdated", "light change events", SubscribeLight);
            s.Function(
                    "WeatherGet() -> weather:string|nil",
                    "\"clear\", \"rain\" or \"snow\": the weather as it looks where you are; nil when you are not in "
                        + "the world",
                    c => c.Return(HasDayNight() ? (LuaValue)WeatherNow() : LuaValue.Nil)
                )
                .Needs(dayNight, LuaValue.Nil);
            s.Function(
                    "WeatherIsRaining() -> raining:boolean|nil",
                    "whether it rains where you are, also while the rain looks like snow (the server has one weather; "
                        + "WeatherGet tells them apart); nil when you are not in the world",
                    c => c.Return(HasDayNight() ? (LuaValue)Raining() : LuaValue.Nil)
                )
                .Needs(dayNight, LuaValue.Nil);
            s.Function(
                    "LightGetLevel() -> level:number|nil",
                    "the day/night light from 0 to 1 (1 = full day; the night is about 0.4); nil when you are not in "
                        + "the world",
                    c => c.Return(HasDayNight() ? (LuaValue)Level() : LuaValue.Nil)
                )
                .Needs(dayNight, LuaValue.Nil);
            s.Function(
                    "DayStateGet() -> state:string|nil",
                    "\"day\", \"to_night\" (dusk), \"night\" or \"to_day\" (dawn), from the light level (night below 0.7) "
                        + "and its direction while it changes; nil when you are not in the world",
                    c => c.Return(HasDayNight() ? (LuaValue)DayState(Level(), Host.Env.Now) : LuaValue.Nil)
                )
                .Needs(dayNight, LuaValue.Nil);
            s.Function(
                    "FirefliesAreOut() -> out:boolean|nil",
                    "whether the coloured fireflies are out (the server switches them for everyone, by day too); nil "
                        + "when you are not in the world",
                    c => c.Return(HasDayNight() ? (LuaValue)Fireflies() : LuaValue.Nil)
                )
                .Needs(fireflies, LuaValue.Nil);
            s.Callback(
                "OnLightChanged( level:number )",
                "the server sent a new light level (see LightGetLevel): in steps during dusk and dawn, and once at login"
            );
            s.Callback(
                "OnRainChanged( raining:boolean )",
                "rain started (true) or stopped (false) where you are, also when it looks like snow; not when it only "
                    + "changes between rain and snow, not at login (read WeatherIsRaining)"
            );
            s.Callback(
                "OnWeatherChanged( weather:string )",
                "the weather changed (weather as WeatherGet gives it), also between rain and snow while it keeps "
                    + "falling; not at login (read WeatherGet)"
            );
            s.Callback(
                "OnFirefliesChanged( out:boolean )",
                "the coloured fireflies came out (true) or went away (false); not at login (read FirefliesAreOut)"
            );
        }

        protected internal override void Update(double now)
        {
            if (!dayNight.Available)
                return;
            bool inWorld = HasDayNight();
            fireflyWatch.Next(Host, inWorld && fireflies.Available ? Fireflies() : (bool?)null);
            weather.Next(Host, inWorld ? WeatherNow() : null);
            if (inWorld)
                Host.Area<SoundArea>()?.SetNight(Level() < NightBelow);
        }

        // Without the snow hook (a game before snow) every rain looks like rain.
        string WeatherNow() => Weather.Of(Raining(), snowLook.Available && SnowShown());

        // The light level from the game's event; also tracks its direction for DayStateGet.
        public void Light(double level)
        {
            double now = Host.Env.Now;
            if (!double.IsNaN(lastLevel) && level != lastLevel)
            {
                direction = Math.Sign(level - lastLevel);
                lastChange = now;
            }
            lastLevel = level;
            Host.Post(() => Host.Fire("OnLightChanged", level));
        }

        string DayState(double level, double now)
        {
            if (now - lastChange < RampSeconds && direction != 0)
                return direction < 0 ? "to_night" : "to_day";
            return level < NightBelow ? "night" : "day";
        }

        // ---- game access ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool TouchDayNight()
        {
            var d = NetworkDayNight.Instance;
            if (d != null)
                _ = d.currentIntensity + (d.isRaining ? 1 : 0);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool TouchSnow()
        {
            if (NetworkDayNight.Instance != null)
                _ = SnowShown();
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool TouchFireflies()
        {
            if (NetworkDayNight.Instance != null)
                _ = Fireflies();
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Fireflies() => NetworkDayNight.Instance.fireflies;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool SubscribeLight()
        {
            NetworkDayNight.OnIntensityUpdated += level => instance.InGameEvent(() => instance.Light(level));
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool HasDayNight() => NetworkDayNight.Instance != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Raining() => NetworkDayNight.Instance.isRaining;

        // NetworkDayNight.UsesSnow (private): the snow SyncVar, and the scene has snow to show.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool SnowShown()
        {
            var d = NetworkDayNight.Instance;
            return d.snow && d.snowObject != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static double Level() => NetworkDayNight.Instance.currentIntensity;
    }
}
