using System;
using System.Collections.Generic;
using System.Linq;

namespace ShorelandsMods.Core
{
    // What lies at one cell of the world's grid, as the game's tilemaps hold it.
    internal struct CellTiles
    {
        // The tile of the layer drawn over the walkable ground (paths), or null.
        public string Overlay;

        // The tile that lets the player walk there (TerrainManager.WalkableTilemap), or null.
        public string Walkable;

        // The player's tilled soil (TerrainManager.IsTilled).
        public bool Tilled;

        // A walkable ice block where no walkable tile is (IceWalk.IsIce, as TerrainManager.CanWalkIn reads it).
        public bool Ice;
    }

    // The ground the local player stands on, for PlayerGetGround and the step sounds. The game has no ground types:
    // these come from the names of the tiles its tilemaps place.
    internal static class Grounds
    {
        public const string Other = "other";

        public static readonly string[] All =
        {
            "grass",
            "snow",
            "sand",
            "dirt",
            "tilled",
            "wood",
            "stone",
            "ice",
            Other,
        };

        // Every tile name the game places on its walkable layer and on the layer drawn over it (paths), by what it
        // shows. A border tile ("sand_grass": sand with a grass border) reads as its first material.
        public static readonly IReadOnlyDictionary<string, string> Tiles = new Dictionary<string, string>
        {
            ["grass_noblue"] = "grass",
            ["lightgrass"] = "grass",
            ["light_snow"] = "snow",
            ["light_snow_grass"] = "snow",
            ["snow_blue_accent"] = "snow",
            ["sand_ocean_noblue"] = "sand",
            ["sand_grass"] = "sand",
            ["dirt_grass"] = "dirt",
            ["dirt_light_snow"] = "dirt",
            ["dirt_ocean_noblue"] = "dirt",
            ["pier_0"] = "wood",
            ["pier_2"] = "wood",
            ["pier_down_2"] = "wood",
            ["pier_down_3"] = "wood",
            ["pier_up_0"] = "wood",
            ["pier_up_1"] = "wood",
            ["pier_winter_1"] = "wood",
            ["pier_winter_3"] = "wood",
            ["pier_down_winter_0"] = "wood",
            ["pier_down_winter_1"] = "wood",
            ["pier_up_winter_2"] = "wood",
            ["pier_up_winter_3"] = "wood",
            ["pier_snow_1"] = "wood",
            ["pier_snow_3"] = "wood",
            ["treehouse_room"] = "wood",
            ["treehouse_window_top"] = "wood",
            ["treehouse_window_bottom"] = "wood",
            ["path"] = "stone",
            ["path_winter"] = "stone",
            ["pond_tiles_noblue_winter"] = "stone",
            ["volcanic_ocean_noblue"] = "stone",
            ["volcanic_hot_ocean_noblue"] = "stone",
            ["volcanic_grass"] = "stone",
        };

        public static bool IsGround(string name) => Array.IndexOf(All, name) >= 0;

        public static int TileCount(string ground) => Tiles.Values.Count(g => g == ground);

        // Null where nothing carries the player: the last ground stays.
        public static string Of(CellTiles c, Action<string> unknown)
        {
            if (c.Tilled)
                return "tilled";
            if (c.Overlay != null)
            {
                if (Tiles.TryGetValue(c.Overlay, out var o))
                    return o;
                unknown?.Invoke(c.Overlay);
            }
            if (c.Walkable != null)
            {
                if (Tiles.TryGetValue(c.Walkable, out var w))
                    return w;
                unknown?.Invoke(c.Walkable);
                return Other;
            }
            return c.Ice ? "ice" : null;
        }

        public static readonly string[] StepSounds = new[] { "step" }.Concat(All.Select(g => "step_" + g)).ToArray();

        // The sound a footfall plays: step_<ground> when the pack has it, else step.
        public static string StepSound(string ground, Func<string, bool> has) =>
            ground != null && has("step_" + ground) ? "step_" + ground : "step";
    }

    // The grid cell the player stands in, from its position (the game's grid: one unit per cell, cell = floor).
    // A new cell counts only once the position is Margin inside it, so walking along a border does not flip
    // between two cells.
    internal sealed class CellTracker
    {
        public const double Margin = 2 / 32.0;

        public int X { get; private set; }
        public int Y { get; private set; }
        public bool Known { get; private set; }

        public void Reset() => Known = false;

        public bool Move(double x, double y)
        {
            int nx = (int)Math.Floor(x),
                ny = (int)Math.Floor(y);
            if (Known && nx == X && ny == Y)
                return false;
            if (Known && x >= X - Margin && x < X + 1 + Margin && y >= Y - Margin && y < Y + 1 + Margin)
                return false;
            X = nx;
            Y = ny;
            Known = true;
            return true;
        }
    }

    // Footfalls of the local player while walking. With the walk animation's progress (normalised time: loops count
    // up from 0) a footfall is each contact frame: the player's walk is 8 frames at 14 fps with the feet planted on
    // frames 0 and 4, so at every half cycle, and at the start of a clip (starting to walk, a new direction). Without
    // it (an avatar without a walk animation) one per StepUnits walked, the same cadence at the game's speed.
    internal sealed class Footfalls
    {
        public const int ContactsPerCycle = 2;
        public const double CycleSeconds = 8 / 14.0;

        // The player's walking speed (3 units a second) times the time between two contacts.
        public const double StepUnits = 3.0 * CycleSeconds / ContactsPerCycle;

        // Two footfalls closer than this are one (a direction change right after a contact).
        public const double MinGapSeconds = 0.15;

        // A move longer than this in one frame is a teleport, not walking.
        public const double JumpUnits = 1;

        bool walking;
        double lastPhase = double.NaN,
            lastX,
            lastY,
            walked,
            lastStep = double.NegativeInfinity;

        // One frame: whether the player walks, the walk animation's progress (NaN when it cannot be read) and the
        // position. True on a footfall.
        public bool Next(double now, bool isWalking, double phase, double x, double y)
        {
            if (!isWalking)
            {
                walking = false;
                lastPhase = double.NaN;
                return false;
            }
            bool due;
            if (!walking)
            {
                walking = true;
                walked = 0;
                due = true;
            }
            else
            {
                double d = Math.Sqrt((x - lastX) * (x - lastX) + (y - lastY) * (y - lastY));
                if (d <= JumpUnits)
                    walked += d;
                if (!double.IsNaN(phase) && !double.IsNaN(lastPhase))
                    due =
                        phase < lastPhase
                        || Math.Floor(phase * ContactsPerCycle) > Math.Floor(lastPhase * ContactsPerCycle);
                else if (double.IsNaN(phase))
                    due = walked >= StepUnits;
                else
                    due = false;
            }
            // A frame the animator is between two clips keeps the last progress, so the new clip's start counts.
            if (!double.IsNaN(phase))
                lastPhase = phase;
            lastX = x;
            lastY = y;
            if (!due || now - lastStep < MinGapSeconds)
                return false;
            walked = double.IsNaN(phase) ? Math.Max(0, walked - StepUnits) : 0;
            lastStep = now;
            return true;
        }
    }
}
