using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;

// The game side of the ground in memory: a map of cells, the player's position and walk set by the test.
sealed class FakeGround : IGroundSource
{
    public bool Resolves = true,
        InWorld = true,
        Walking;
    public double X,
        Y,
        Phase = double.NaN;
    public Func<int, int, CellTiles> Map = (x, y) => default;
    public int Reads;

    public bool Resolve() => Resolves;

    public bool Read(out double x, out double y, out bool walking, out double phase)
    {
        x = X;
        y = Y;
        walking = Walking;
        phase = Phase;
        return InWorld;
    }

    public CellTiles Cell(int x, int y)
    {
        Reads++;
        return Map(x, y);
    }
}

// Ground and footsteps: the tile table, cells, footfalls and the area through a fake world.
static partial class Program
{
    const double Frame = 1 / 60.0;

    static CellTiles Tile(string walkable, string overlay = null, bool tilled = false, bool ice = false) =>
        new CellTiles
        {
            Walkable = walkable,
            Overlay = overlay,
            Tilled = tilled,
            Ice = ice,
        };

    static void GroundTable()
    {
        CheckEach(
            "every tile reads as a ground a tile shows (tilled, ice and other never come from a tile)",
            Grounds.Tiles,
            1,
            t =>
                Grounds.IsGround(t.Value) && t.Value != "tilled" && t.Value != "ice" && t.Value != Grounds.Other
                    ? null
                    : t.Key + " reads " + t.Value
        );
        var unknown = new List<string>();
        Check(
            Grounds.Of(Tile("lava_floor"), unknown.Add) == "other" && unknown.SequenceEqual(new[] { "lava_floor" }),
            "an unknown walkable tile reads other and is named"
        );
        unknown.Clear();
        Check(
            Grounds.Of(Tile("light_snow", "flowers"), unknown.Add) == "snow" && unknown.Single() == "flowers",
            "an unknown overlay leaves the ground below"
        );
        Check(Grounds.Of(Tile("light_snow", "path_winter"), null) == "stone", "the overlay beats the walkable tile");
        Check(
            Grounds.Of(Tile("grass_noblue", "path", tilled: true), null) == "tilled"
                && Grounds.Of(Tile("dirt_light_snow"), null) == "dirt",
            "tilled comes from the game's tilled soil, over any tile; soil not tilled is dirt"
        );
        Check(
            Grounds.Of(Tile(null, ice: true), null) == "ice"
                && Grounds.Of(Tile("light_snow", ice: true), null) == "snow",
            "ice only where no walkable tile is"
        );
        Check(Grounds.Of(Tile(null), null) == null, "nothing carries the player: no ground");
        Func<string, bool> has = n => n == "step_wood";
        Check(
            Grounds.StepSound("wood", has) == "step_wood"
                && Grounds.StepSound("grass", has) == "step"
                && Grounds.StepSound(null, has) == "step",
            "step_<ground>, else step"
        );
    }

    static void GroundCells()
    {
        var c = new CellTracker();
        Check(c.Move(-0.5, 3.5) && c.X == -1 && c.Y == 3, "the first position gives its cell");
        bool flipped = false;
        for (int i = 0; i < 20; i++)
            flipped |= c.Move(i % 2 == 0 ? 1 / 32.0 : -1 / 32.0, 3.5);
        Check(!flipped && c.X == -1, "a pixel either side of a border: no change");
        Check(c.Move(3 / 32.0, 3.5) && c.X == 0, "clearly in the next cell: one change");
        Check(!c.Move(-1 / 32.0, 3.5) && c.X == 0, "a pixel back over the border: still the new cell");
        Check(c.Move(-3 / 32.0, 3.5) && c.X == -1, "clearly back: a change");
        Check(c.Move(150, -80) && c.X == 150 && c.Y == -80, "a teleport");
    }

    // Footfall times of `seconds` walking at 60 fps: with the animation's progress, or without (NaN) at 3 units/s.
    static List<double> FootfallTimes(double seconds, bool animated, Func<double, double> phase = null)
    {
        var f = new ShorelandsMods.Core.Footfalls();
        var at = new List<double>();
        for (int i = 0; i * Frame < seconds; i++)
        {
            double t = i * Frame;
            double p = animated ? (phase ?? (x => x / ShorelandsMods.Core.Footfalls.CycleSeconds))(t) : double.NaN;
            if (f.Next(t, true, p, 3 * t, 0))
                at.Add(t);
        }
        return at;
    }

    static string Times(IEnumerable<double> t) => string.Join(" ", t.Select(x => x.ToString("0.000")));

    static void GroundFootfalls()
    {
        double half = ShorelandsMods.Core.Footfalls.CycleSeconds / 2;
        var anim = FootfallTimes(2, true);
        CheckEach(
            "animated: a footfall at the start and at every contact frame (frames 0 and 4)",
            anim.Select((t, i) => (t, i)),
            7,
            x => Math.Abs(x.t - x.i * half) <= Frame ? null : "expected " + (x.i * half).ToString("0.000")
        );
        Check(anim.Count == 7, "3.5 a second", Times(anim));
        var dist = FootfallTimes(2, false);
        Check(
            dist.Count == 7 && dist.Zip(anim, (a, b) => Math.Abs(a - b)).All(d => d <= 2 * Frame),
            "without the animation: the same cadence from the distance walked",
            Times(dist)
        );

        // A new direction starts a new clip at its contact frame.
        var turn = FootfallTimes(1, true, t => t < 0.5 ? t / 0.5714 : (t - 0.5) / 0.5714);
        Check(
            turn.Count == 4 && Math.Abs(turn[1] - half) <= Frame && Math.Abs(turn[2] - 0.5) <= Frame,
            "a new clip's first frame is a footfall",
            Times(turn)
        );
        var soon = FootfallTimes(0.5, true, t => t < 0.3 ? t / 0.5714 : (t - 0.3) / 0.5714);
        Check(soon.Count == 2, "a new clip right after a contact: one footfall, not two", Times(soon));
        var gap = FootfallTimes(1, true, t =>
            t < 0.5 ? t / 0.5714
            : t < 0.5 + 2 * Frame ? double.NaN
            : (t - 0.5) / 0.5714
        );
        Check(
            gap.Count == 4 && Math.Abs(gap[2] - 0.5 - 2 * Frame) <= Frame,
            "frames between two clips without progress: the new clip still counts",
            Times(gap)
        );

        var f = new ShorelandsMods.Core.Footfalls();
        Check(f.Next(0, true, double.NaN, 0, 0), "the first footfall when the walk starts");
        Check(!f.Next(0.2, true, double.NaN, 40, 0), "a teleport is not walked");
        Check(!f.Next(0.3, false, double.NaN, 40, 0), "standing: none");
        Check(f.Next(0.4, true, double.NaN, 40, 0), "walking again: a footfall");
    }

    static Rig GroundRig(FakeGround world, FakeAudio audio, params Area[] more) =>
        new Rig(
            new Area[] { new SpyArea(), new SoundArea(audio), new GroundArea(world) }
                .Concat(more)
                .ToArray()
        );

    const string GroundSpyLua =
        @"
function OnGroundChanged(g) Out('ground', g) end
function OnStep(g) Out('step', g) end
function Now() Out('now', PlayerGetGround()) end
";

    static List<string> SpyOut(Rig rig) => rig.Host.Area<SpyArea>().Out;

    static string GroundNow(Rig rig, string mod = "m")
    {
        var lua = rig[mod].Lua;
        lua.Call(lua.Global("Now"), Limits.Callback);
        return SpyOut(rig).Last();
    }

    // Walks right at 3 units a second for that long, the walk animation playing; per frame: time, x, plays so far.
    static List<(double T, double X, int Plays)> WalkRight(Rig rig, FakeGround world, FakeAudio audio, double seconds)
    {
        var frames = new List<(double, double, int)>();
        world.Walking = true;
        double start = rig.Env.Clock;
        for (int i = 0; i * Frame < seconds; i++)
        {
            double t = i * Frame;
            world.Phase = t / ShorelandsMods.Core.Footfalls.CycleSeconds;
            world.X += i == 0 ? 0 : 3 * Frame;
            rig.Run(Frame, Frame);
            frames.Add((rig.Env.Clock - start, world.X, audio.Plays.Count));
        }
        world.Walking = false;
        world.Phase = double.NaN;
        return frames;
    }

    // Scenario: from the town's grass onto a wooden pier.
    static void GroundGrassToPier()
    {
        var world = new FakeGround
        {
            X = -2.5,
            Y = 0.5,
            Map = (x, y) => Tile(x < 0 ? "grass_noblue" : "pier_0"),
        };
        var audio = new FakeAudio();
        using var rig = GroundRig(world, audio);
        rig.Mod("m", GroundSpyLua);
        rig.Mod("pack", null);
        rig.WriteBytes("pack", "sounds/step_grass.wav", Files.Wav(0.1));
        rig.WriteBytes("pack", "sounds/step_wood.wav", Files.Wav(0.1));
        rig.Start();
        audio.ReadyAll();
        rig.Run(0.5, Frame);
        Check(
            SpyOut(rig).SequenceEqual(new[] { "ground\tgrass" }) && audio.Plays.Count == 0,
            "arriving: the first ground; standing plays nothing",
            string.Join("|", SpyOut(rig))
        );
        SpyOut(rig).Clear();
        var frames = WalkRight(rig, world, audio, 1.5);
        var changes = SpyOut(rig).Where(o => o.StartsWith("ground")).ToList();
        Check(
            changes.SequenceEqual(new[] { "ground\twood" }),
            "OnGroundChanged(\"wood\") once",
            string.Join("|", changes)
        );
        Check(GroundNow(rig) == "now\twood", "PlayerGetGround reads wood");
        var steps = frames.Where((f, i) => f.Plays > (i == 0 ? 0 : frames[i - 1].Plays)).ToList();
        Check(steps.Count == 6, "six footfalls in 1.5 s of walking", steps.Count.ToString());
        CheckEach(
            "each footfall plays the ground under it",
            steps.Select((s, i) => (s.X, Play: audio.Plays[i])),
            6,
            s =>
                s.Play.StartsWith(s.X < CellTracker.Margin ? "step_grass.wav" : "step_wood.wav")
                    ? null
                    : "at x " + s.X.ToString("0.00") + ": " + s.Play
        );
        Check(
            audio.Plays.Count(p => p.StartsWith("step_grass")) == 3
                && audio.Plays.Skip(3).All(p => p.StartsWith("step_wood")),
            "grass steps, then wood from the next footfall on",
            string.Join("|", audio.Plays)
        );
        Check(
            SpyOut(rig).Count(o => o.StartsWith("step")) == 6
                && SpyOut(rig).Last(o => o.StartsWith("step")) == "step\twood",
            "OnStep with each footfall and its ground"
        );
        int before = audio.Plays.Count;
        rig.Run(1, Frame);
        Check(audio.Plays.Count == before, "standing still: no steps");
    }

    // Scenario: snow, ice, tilled soil, an interior, a path; each by teleport.
    static void GroundKinds()
    {
        var cells = new Dictionary<(int, int), CellTiles>
        {
            [(13, 5)] = Tile("light_snow"),
            [(116, -66)] = Tile(null, ice: true),
            [(5, 2)] = Tile("dirt_light_snow", tilled: true),
            [(140, 80)] = Tile("treehouse_room"),
            [(11, 2)] = Tile("light_snow", "path_winter"),
            [(150, -81)] = Tile("pier_snow_1"),
            [(200, 0)] = Tile("lava_floor"),
            [(201, 0)] = Tile("lava_floor"),
        };
        var world = new FakeGround { Map = (x, y) => cells.TryGetValue((x, y), out var c) ? c : default };
        var audio = new FakeAudio();
        using var rig = GroundRig(world, audio);
        rig.Mod("m", GroundSpyLua);
        rig.Start();
        string At(double x, double y)
        {
            world.X = x;
            world.Y = y;
            rig.Run(Frame, Frame);
            return GroundNow(rig).Split('\t').Last();
        }
        Check(At(13.5, 5.5) == "snow", "a snowy shore: snow");
        Check(At(116.5, -65.5) == "ice", "an ice block: ice");
        Check(At(5.5, 2.5) == "tilled", "tilled soil");
        Check(At(140.5, 80.5) == "wood", "an interior's wooden floor");
        Check(At(11.5, 2.5) == "stone", "a path over snow: stone");
        Check(At(60.5, 60.5) == "stone", "no tile and no ice: the last ground stays");
        Check(At(200.5, 0.5) == "other" && At(201.5, 0.5) == "other", "an unknown tile: other");
        Check(
            rig.Env.LogLines.Count(l => l.Contains("\"lava_floor\"")) == 1,
            "an unknown tile is logged once, by name",
            string.Join("|", rig.Env.LogLines.Where(l => l.Contains("ground")))
        );
        var changes = SpyOut(rig).Where(o => o.StartsWith("ground")).Select(o => o.Split('\t')[1]);
        Check(
            changes.SequenceEqual(new[] { "snow", "ice", "tilled", "wood", "stone", "other" }),
            "OnGroundChanged for each change only",
            string.Join(",", changes)
        );

        At(5.5, 2.5);
        cells[(5, 2)] = Tile("dirt_light_snow");
        rig.Run(0.5, Frame);
        Check(GroundNow(rig) == "now\ttilled", "standing: the cell is not read again");
        world.Walking = true;
        rig.Run(Frame, Frame);
        Check(GroundNow(rig) == "now\tdirt", "a footfall reads its cell again (the soil was untilled)");
        world.Walking = false;
        rig.Run(Frame, Frame);

        SpyOut(rig).Clear();
        world.InWorld = false;
        world.Walking = true;
        rig.Run(0.5, Frame);
        Check(
            GroundNow(rig) == "now\tnil" && SpyOut(rig).Count == 1,
            "outside the world: nil, no steps",
            string.Join("|", SpyOut(rig))
        );
    }

    // Scenario: one step.wav for every ground; /try ground and step.
    static void GroundStepFallbackAndTry()
    {
        var world = new FakeGround
        {
            X = -2.5,
            Y = 0.5,
            Map = (x, y) => Tile(x < 0 ? "light_snow" : "pier_0"),
        };
        var audio = new FakeAudio();
        using var rig = GroundRig(world, audio, new ToolsArea(new FakeTools()));
        rig.Mod("mymod", GroundSpyLua);
        rig.WriteBytes("mymod", "sounds/step.wav", Files.Wav(0.1));
        rig.Start();
        audio.ReadyAll();
        WalkRight(rig, world, audio, 1.5);
        Check(
            audio.Plays.Count == 6 && audio.Plays.All(p => p.StartsWith("step.wav")),
            "step.wav plays for every ground",
            string.Join("|", audio.Plays)
        );
        Check(
            rig.Host.AssetReport(rig["mymod"]).All(l => l.State == AssetState.Applied),
            "step_<ground> and step are sound names"
        );
        SpyOut(rig).Clear();
        audio.Plays.Clear();
        rig.Try("mymod ground snow");
        rig.Try("mymod step wood");
        rig.Try("mymod step");
        Check(
            SpyOut(rig).SequenceEqual(new[] { "ground\tsnow", "step\twood", "step\tgrass" }),
            "/try ground and step call the callbacks (step alone: grass)",
            string.Join("|", SpyOut(rig))
        );
        Check(audio.Plays.Count == 0, "/try plays no step sound");
        string said = rig.Try("mymod ground lava");
        Check(
            said.Contains("ground takes a ground: grass, snow") && SpyOut(rig).Count == 3,
            "an unknown ground calls nothing and names the grounds",
            said
        );
        said = rig.Try("mymod");
        Check(said.Contains("(OnGroundChanged)") && said.Contains("step [ground] (OnStep)"), "/try lists both", said);
    }

    static void GroundCost()
    {
        var world = new FakeGround
        {
            X = 0.5,
            Y = 0.5,
            Map = (x, y) => Tile("grass_noblue"),
        };
        var audio = new FakeAudio();
        using var rig = GroundRig(world, audio);
        rig.Start();
        var area = rig.Host.Area<GroundArea>();
        rig.Run(1, Frame);
        Check(world.Reads == 1, "standing a second: the cell is read once", world.Reads.ToString());
        world.Reads = 0;
        WalkRight(rig, world, audio, 2);
        Check(
            world.Reads >= 7 && world.Reads <= 6 + 7,
            "walking 6 cells in 2 s: at most a read per new cell and per footfall",
            world.Reads.ToString()
        );
        world.Walking = true;
        var t = System.Diagnostics.Stopwatch.StartNew();
        const int n = 20000;
        for (int i = 0; i < n; i++)
        {
            rig.Env.Clock += Frame;
            world.X += 3 * Frame;
            world.Phase = i * Frame / ShorelandsMods.Core.Footfalls.CycleSeconds;
            area.Update(rig.Env.Clock);
        }
        Note("ground: " + (t.Elapsed.TotalMilliseconds * 1000 / n).ToString("0.00") + " us a walking frame, area only");
    }

    static void GroundWithoutHook()
    {
        var world = new FakeGround { Resolves = false, Map = (x, y) => Tile("grass_noblue") };
        var audio = new FakeAudio();
        using var rig = GroundRig(world, audio);
        rig.Mod("m", GroundSpyLua);
        rig.WriteBytes("m", "sounds/step.wav", Files.Wav(0.1));
        rig.Start();
        audio.ReadyAll();
        WalkRight(rig, world, audio, 1);
        Check(
            GroundNow(rig) == "now\tnil" && audio.Plays.Count == 0 && SpyOut(rig).Count == 1 && world.Reads == 0,
            "without the game's terrain: nil, no events, no steps"
        );
    }

    static void GroundNames()
    {
        var text = new NamesCatalog().ToText();
        Check(
            text.Contains("\nstep\n") && text.Contains("\nstep_snow\n") && text.Contains("\nstep_ice\n"),
            "_names.txt lists the step sounds"
        );
        int grounds = text.IndexOf("[grounds]");
        Check(
            grounds > 0
                && Regex.IsMatch(text.Substring(grounds), "\nwood\t\\d+ tiles\n")
                && text.IndexOf("\nice\tthe ice blocks", grounds) > 0,
            "_names.txt lists the grounds and their tiles",
            grounds > 0 ? text.Substring(grounds, Math.Min(400, text.Length - grounds)) : text
        );
    }
}
