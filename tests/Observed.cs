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

    // A login as recorded: the aura arrives empty and fills in within 0.2 s.
    static void SettledValues()
    {
        var w = new Settled<int>();
        bool Next(double t, bool inWorld, int v) => w.Next(t, inWorld, v, out _);
        Check(
            !Next(0, true, 0) && !Next(0.15, true, 7) && !Next(0.7, true, 7),
            "a value that fills in at login is the baseline"
        );
        Check(
            !Next(1, true, 8) && !Next(1.3, true, 9) && !Next(1.6, true, 9),
            "nothing is reported while it still changes"
        );
        Check(w.Next(1.9, true, 9, out int before) && before == 7, "then one change, with the value before it");
        Check(!Next(2.5, true, 9), "and only once");
        Check(!Next(3, true, 5) && !Next(3.1, true, 9) && !Next(4, true, 9), "a value that goes back is no change");
        Check(
            !Next(5, false, 0) && !Next(6, true, 3) && !Next(7, true, 3),
            "after a relogin the first value is the baseline again"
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

    static void CropChanges()
    {
        var spy = new SpyArea();
        using var rig = new Rig(spy);
        rig.Mod(
            "c",
            "function OnCropsChanged() Out('changed') end\n"
                + "function OnCropsRipened(l) for _, c in ipairs(l) do Out('ripe', #l, c.name, c.stage, c.x, c.y) end end"
        );
        rig.Start();
        var watch = new CropWatch();
        Planted At(int x, int stage, int crop = 6) =>
            new Planted
            {
                Cell = (x, 0),
                Crop = crop,
                Name = "Crop " + crop,
                Stage = stage,
                Stages = 4,
            };
        double now = 0;
        // null: the own field is not loaded.
        string Field(double at, params Planted[] crops)
        {
            spy.Out.Clear();
            now = at;
            watch.Changed(rig.Host, now, crops);
            watch.Update(rig.Host, now);
            return string.Join("|", spy.Out);
        }
        string Wait(double until)
        {
            spy.Out.Clear();
            watch.Update(rig.Host, until);
            return string.Join("|", spy.Out);
        }
        var cases = new (string What, string Got, string Want)[]
        {
            ("no field yet", Field(0, null), ""),
            ("coming to the island: ready crops are no event", Field(1, At(1, 4), At(2, 3), At(3, 3)), "changed"),
            ("nothing ripened", Wait(2), ""),
            ("one ripens", Field(3, At(1, 4), At(2, 4), At(3, 3)), "changed"),
            ("the next one just after", Field(3.2, At(1, 4), At(2, 4), At(3, 4)), "changed"),
            (
                "both in one call, without their place",
                Wait(3.5),
                "ripe\t2\tCrop 6\t4\tnil\tnil|ripe\t2\tCrop 6\t4\tnil\tnil"
            ),
            ("once", Wait(4), ""),
            ("a harvest", Field(5, At(1, 4)), "changed"),
            ("another crop in a cell, already ready", Field(6, At(1, 4, 5)), "changed"),
            ("is not ripening", Wait(7), ""),
            ("a crop at its third stage", Field(8, At(1, 3)), "changed"),
            ("leaving the island", Field(9, null), "changed"),
            ("back when it ripened meanwhile", Field(10, At(1, 4)), "changed"),
            ("is no event", Wait(11), ""),
        };
        CheckEach("crops", cases, cases.Length, c => c.Got == c.Want ? null : c.What + " gave " + c.Got);
    }

    static void AuraNames()
    {
        Check(
            Auras.NameOf("HeatHazeFX") == "heat_haze" && Auras.NameOf("ColdFX") == "cold",
            "an effect's name from the game's class name"
        );
        var looks = new byte[40];
        looks[4] = 255;
        looks[24] = 9;
        var other = (byte[])looks.Clone();
        other[24] = 10;
        var same = new Auras.SameStrengths();
        Check(same.Equals(looks, other), "another colour alone is no change of the aura");
        other[4] = 254;
        Check(!same.Equals(looks, other), "a strength is");
    }
}
