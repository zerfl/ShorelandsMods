using ShorelandsMods.Core.Areas;

namespace ShorelandsMods.Core
{
    // The weather as it looks: the server has one weather (rain), which the game may show as snow.
    internal static class Weather
    {
        public const string Clear = "clear",
            Rain = "rain",
            Snow = "snow";

        public static string Of(bool raining, bool snowLook) =>
            !raining ? Clear
            : snowLook ? Snow
            : Rain;
    }

    // The first weather seen is the baseline, so nothing fires at login.
    internal sealed class WeatherWatch
    {
        string last;

        // now: the weather this frame, null outside the world.
        public void Next(ModHost host, string now)
        {
            var sound = host.Area<SoundArea>();
            if (last != null && now != null && now != last)
            {
                bool fell = last != Weather.Clear,
                    falls = now != Weather.Clear;
                if (fell)
                    sound?.Event(last + "_stop");
                if (falls)
                    sound?.Event(now + "_start");
                if (fell != falls)
                    host.Fire("OnRainChanged", falls);
                host.Fire("OnWeatherChanged", now);
            }
            last = now;
            sound?.SetWeather(now);
        }
    }
}
