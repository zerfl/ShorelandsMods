using System;
using System.Collections.Generic;
using Lua;

namespace ShorelandsMods.Core.Areas
{
    // The local player, as the ground and footsteps need it (Game/Areas/GroundSource.cs; a fake offline). Never
    // another player.
    internal interface IGroundSource
    {
        // Touches the game members it reads; false or a throw marks the hook missing.
        bool Resolve();

        // This frame: false while the player is not in the world. phase: the walk animation's normalised time, NaN
        // when it cannot be read.
        bool Read(out double x, out double y, out bool walking, out double phase);

        // The tiles at a cell; read only when the player's cell changed or a foot lands.
        CellTiles Cell(int x, int y);
    }

    // PlayerGetGround, OnGroundChanged, OnStep and the step_<ground> sounds, for the local player only.
    internal sealed class GroundArea : Area
    {
        readonly IGroundSource source;
        readonly CellTracker cell = new CellTracker();
        readonly Footfalls feet = new Footfalls();
        readonly HashSet<string> unknownTold = new HashSet<string>();
        GameHook hook;
        bool inWorld;
        string ground;

        public GroundArea(IGroundSource source)
        {
            this.source = source;
        }

        public override string Name => "Ground";

        protected internal override void Register(AreaSetup s)
        {
            hook = s.Hook(
                "TerrainManager, IceWalk.IsIce, EntityAvatar.TryGetProgress",
                "the ground under you and footsteps",
                source.Resolve
            );
            s.Function(
                    "PlayerGetGround() -> ground:string|nil",
                    "what you stand on: "
                        + string.Join(", ", Array.ConvertAll(Grounds.All, g => "\"" + g + "\""))
                        + " (\"tilled\": your tilled soil; \"ice\": an ice block; \"other\": a tile the host does not "
                        + "know yet); nil when you are not in the world",
                    c => c.Return(inWorld ? LuaText.OrNil(ground) : LuaValue.Nil)
                )
                .Needs(hook, LuaValue.Nil);
            s.Callback(
                "OnGroundChanged( ground:string )",
                "what you stand on changed (ground as PlayerGetGround gives it), also the first ground after you "
                    + "arrive in the world; once per change, not for every cell"
            );
            s.Callback(
                "OnStep( ground:string )",
                "one of your feet touched the ground while you walk (about 3.5 a second, in time with the walk), with "
                    + "the ground it landed on; never for other players"
            );
        }

        protected internal override void Update(double now)
        {
            if (!hook.Available)
                return;
            if (!source.Read(out double x, out double y, out bool walking, out double phase))
            {
                inWorld = false;
                ground = null;
                cell.Reset();
                feet.Next(now, false, double.NaN, 0, 0);
                return;
            }
            inWorld = true;
            bool moved = cell.Move(x, y);
            bool step = feet.Next(now, walking, phase, x, y);
            // A foot landing reads its cell again: soil tilled or ice formed under the player changes no cell.
            if (moved || step)
                Look();
            if (!step)
                return;
            var sound = Host.Area<SoundArea>();
            sound?.Event(Grounds.StepSound(ground, sound.HasPackSound));
            Host.Fire("OnStep", ground ?? Grounds.Other);
        }

        void Look()
        {
            string g = Grounds.Of(source.Cell(cell.X, cell.Y), Unknown);
            if (g == null || g == ground)
                return;
            ground = g;
            Host.Fire("OnGroundChanged", g);
        }

        void Unknown(string tile)
        {
            if (unknownTold.Add(tile))
                Host.Env.Log(
                    LogLevel.Info,
                    "ground: the game's tile \"" + tile + "\" is not in the host's ground table (said once)"
                );
        }
    }
}
