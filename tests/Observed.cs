using System;
using System.Collections.Generic;
using System.Linq;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;
using ShorelandsMods.Core.Ui;

// What the host observes for mods: wallet changes, offering rounds, item gains, weather, activity.
static partial class Program
{
    static void WalletChanges()
    {
        var w = new WalletChange();
        w.Baseline(0, 0);
        Check(w.Next(54380, 3, false) == (0, 0), "an update before the player is in the world moves the baseline only");
        Check(w.Next(48380, 3, true) == (-6000, 0), "a purchase: the currency change");
        Check(w.Next(48380, 4, true) == (0, 1), "CITB on its own");
        w.Reset();
        Check(w.Next(70000, 4, true) == (0, 0), "after a relogin without a baseline, the first value is not a gain");
        w.Baseline(70000, 4);
        Check(w.Next(70500, 4, true) == (500, 0), "a gain after the baseline");
    }

    static void OfferingRoundStarts()
    {
        var r = new OfferingRounds();
        Check(!r.Next(0, true, 250), "the round running on arrival is not new");
        bool any = false;
        for (double t = 0.1; t < 250; t += 0.1)
            any |= r.Next(t, true, 250 - t + Math.Sin(t) * 0.4);
        Check(!any, "one round read every tick with jitter: no start");
        Check(!r.Next(250.1, true, null) && !r.Next(250.4, true, null), "between rounds: nothing");
        Check(r.Next(250.5, true, 599.9), "the countdown jumps up: a new round");
        Check(!r.Next(250.6, true, 599.8), "and only once");
        Check(!r.Next(300, false, null), "leaving the world");
        Check(!r.Next(900, true, 400), "a round that started while away is not reported on arrival");
    }

    static void ItemGainCounting()
    {
        var g = new ItemGains();
        var items = new Dictionary<(int Id, int Meta), int> { [(1, 0)] = 5, [(9999, 69)] = 1 };
        Dictionary<(int Id, int Meta), int> Count() => new Dictionary<(int, int), int>(items);
        Check(g.Update(1, true, Count) == null, "what the player has on arrival is the baseline");

        items[(9999, 160)] = 1;
        g.Changed(2);
        Check(g.Update(2.1, true, Count) == null, "nothing before the items settled");
        var got = g.Update(2.5, true, Count);
        Check(
            got != null && got.Single() == (9999, 160, 1),
            "a bought koi is a gain",
            got == null ? "null" : got.Count.ToString()
        );

        items.Remove((9999, 69));
        g.Changed(3);
        items[(9999, 69)] = 1;
        g.Changed(3.07);
        Check(
            g.Update(3.3, true, Count) == null && g.Update(3.6, true, Count) == null,
            "a koi out of the statue into a bag is no gain"
        );

        items[(1, 0)] = 8;
        items[(2, 0)] = 1;
        items.Remove((9999, 160));
        g.Changed(4);
        got = g.Update(4.5, true, Count);
        Check(
            got != null && got.Count == 2 && got[0] == (1, 0, 3) && got[1] == (2, 0, 1),
            "a stack that grew counts the difference; a loss is no gain",
            got == null ? "null" : string.Join(",", got)
        );
        Check(g.Update(5, true, Count) == null, "each gain once");

        g.Update(6, false, Count);
        items[(3, 0)] = 2;
        Check(g.Update(7, true, Count) == null, "after a relogin the items are the baseline again");
    }

    // The server's rain shown as rain or snow (WorldArea feeds WeatherWatch every frame): the look's own sounds and
    // loop, OnWeatherChanged for every change, OnRainChanged only when it starts or stops falling.
    static void WeatherChanges()
    {
        var audio = new FakeAudio();
        var spy = new SpyArea();
        using var rig = new Rig(new SoundArea(audio), spy);
        rig.Mod("snd", null);
        foreach (var n in new[] { "rain_start", "rain_stop", "rain_loop", "snow_start", "snow_stop", "snow_loop" })
            rig.WriteBytes("snd", "sounds/" + n + ".wav", Files.Wav(0.2));
        rig.Mod(
            "w",
            "function OnWeatherChanged(w) Out('weather', w) end\nfunction OnRainChanged(r) Out('rain', r) end"
        );
        rig.Start();
        audio.ReadyAll();
        rig.Host.Area<SoundArea>().SetZone("town");
        var watch = new WeatherWatch();
        // raining null: not in the world.
        string Frame(bool? raining, bool snow)
        {
            spy.Out.Clear();
            audio.Plays.Clear();
            audio.LoopLog.Clear();
            watch.Next(rig.Host, raining.HasValue ? Weather.Of(raining.Value, snow) : null);
            rig.Run(0.05);
            return string.Join("|", spy.Out)
                + " / "
                + string.Join("|", audio.Plays.Select(p => p.Split('@')[0]))
                + " / "
                + string.Join("|", audio.LoopLog);
        }
        var cases = new (string What, string Got, string Want)[]
        {
            ("arriving while it snows: no event, the snow loop", Frame(true, true), " /  / start snow_loop.wav 1.5"),
            ("snow goes on", Frame(true, true), " /  / "),
            (
                "the look turns to rain while it keeps falling",
                Frame(true, false),
                "weather\train / snow_stop.wav|rain_start.wav / stop snow_loop.wav 1.5|start rain_loop.wav 1.5"
            ),
            (
                "and back to snow",
                Frame(true, true),
                "weather\tsnow / rain_stop.wav|snow_start.wav / stop rain_loop.wav 1.5|start snow_loop.wav 1.5"
            ),
            ("it stops", Frame(false, true), "rain\tfalse|weather\tclear / snow_stop.wav / stop snow_loop.wav 1.5"),
            ("the snow look without rain is clear", Frame(false, true), " /  / "),
            (
                "it starts to rain",
                Frame(true, false),
                "rain\ttrue|weather\train / rain_start.wav / start rain_loop.wav 1.5"
            ),
            ("leaving the world", Frame(null, false), " /  / stop rain_loop.wav 1.5"),
            ("arriving while it is clear", Frame(false, false), " /  / "),
            (
                "it starts to snow",
                Frame(true, true),
                "rain\ttrue|weather\tsnow / snow_start.wav / start snow_loop.wav 1.5"
            ),
        };
        CheckEach("weather changes", cases, cases.Length, c => c.Got == c.Want ? null : c.What + " gave " + c.Got);
    }

    // A sound pack with only rain sounds stays quiet while it snows; mods still hear that it rains.
    static void RainPackQuietInSnow()
    {
        var audio = new FakeAudio();
        var spy = new SpyArea();
        using var rig = new Rig(new SoundArea(audio), spy);
        rig.Mod("snd", null);
        foreach (var n in new[] { "rain_start", "rain_stop", "rain_loop" })
            rig.WriteBytes("snd", "sounds/" + n + ".wav", Files.Wav(0.2));
        rig.Mod("w", "function OnRainChanged(r) Out('rain', r) end");
        rig.Start();
        audio.ReadyAll();
        rig.Host.Area<SoundArea>().SetZone("town");
        var watch = new WeatherWatch();
        watch.Next(rig.Host, Weather.Clear);
        rig.Run(0.05);
        watch.Next(rig.Host, Weather.Snow);
        rig.Run(0.05);
        Check(
            audio.Plays.Count == 0 && audio.Playing == "" && spy.Out.SequenceEqual(new[] { "rain\ttrue" }),
            "snow plays no rain sound; OnRainChanged( true )",
            string.Join("|", audio.Plays) + " / " + audio.Playing
        );
        watch.Next(rig.Host, Weather.Rain);
        rig.Run(0.05);
        Check(
            audio.Plays.Select(p => p.Split('@')[0]).SequenceEqual(new[] { "rain_start.wav" })
                && audio.Playing == "rain_loop.wav",
            "when it turns to rain the rain sounds play",
            string.Join("|", audio.Plays) + " / " + audio.Playing
        );
    }

    // Falling through melting ice (the game's DEAD state) is "melting" until the game's state moves on.
    static void MeltingActivity()
    {
        var spy = new SpyArea();
        using var rig = new Rig(spy);
        rig.Mod("a", "function OnActivityChanged(a) Out(a) end");
        rig.Start();
        var w = new ActivityWatch();
        w.Reset("WALKING");
        foreach (var st in new[] { "WALKING", "DEAD", "DEAD" })
            w.Next(rig.Host, st);
        string melting = w.Now;
        foreach (var st in new[] { "IDLE", "WALKING" })
            w.Next(rig.Host, st);
        Check(
            melting == "melting" && string.Join("|", spy.Out) == "melting|idle|walking",
            "melting once, then idle and walking as the game's state moves on",
            string.Join("|", spy.Out)
        );
    }

    static void Fireflies()
    {
        var audio = new FakeAudio();
        var spy = new SpyArea();
        using var rig = new Rig(new SoundArea(audio), spy);
        rig.Mod("snd", null);
        foreach (var n in new[] { "rain_loop", "fireflies_start", "fireflies_stop", "fireflies_loop" })
            rig.WriteBytes("snd", "sounds/" + n + ".wav", Files.Wav(0.2));
        rig.Mod("f", "function OnFirefliesChanged(out) Out(out) end");
        rig.Start();
        audio.ReadyAll();
        rig.Host.Area<SoundArea>().SetZone("town");
        rig.Host.Area<SoundArea>().SetWeather(Weather.Rain);
        var watch = new FireflyWatch();
        string Frame(bool? now)
        {
            spy.Out.Clear();
            audio.Plays.Clear();
            watch.Next(rig.Host, now);
            rig.Run(0.05);
            return string.Join("|", spy.Out)
                + " / "
                + string.Join("|", audio.Plays.Select(p => p.Split('@')[0]))
                + " / "
                + (audio.Playing.Contains("fireflies_loop.wav") ? "loop" : "")
                + (audio.Playing.Contains("rain_loop.wav") ? "+rain" : "");
        }
        var cases = new (string What, string Got, string Want)[]
        {
            ("arriving while they are out: only the loop, beside the rain's", Frame(true), " /  / loop+rain"),
            ("they go", Frame(false), "false / fireflies_stop.wav / +rain"),
            ("they come", Frame(true), "true / fireflies_start.wav / loop+rain"),
            ("leaving the world", Frame(null), " /  / +rain"),
            ("arriving without them", Frame(false), " /  / +rain"),
        };
        CheckEach("fireflies", cases, cases.Length, c => c.Got == c.Want ? null : c.What + " gave " + c.Got);
    }
}
