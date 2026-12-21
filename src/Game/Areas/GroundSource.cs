using System;
using System.Runtime.CompilerServices;
using ReworkedCopium;
using ReworkedCopium.Avatars;
using ReworkedCopium.Farming;
using ReworkedCopium.Player;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ShorelandsMods.Game.Areas
{
    // The local player's position and walk, and the tiles of a cell, for GroundArea. Never another player.
    internal sealed class GroundSource : IGroundSource
    {
        // The tilemap the game draws paths on, over the walkable one, under the same grid.
        const string OverlayName = "OnGround";

        readonly Func<bool> inWorld;
        readonly Action<string> log;

        public GroundSource(Func<bool> inWorld, Action<string> log)
        {
            this.inWorld = inWorld;
            this.log = log;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool Resolve()
        {
            var tm = TerrainManager.Instance;
            if (tm != null)
                _ = tm.Grid.cellSize.x + (tm.WalkableTilemap.HasTile(Vector3Int.zero) ? 1 : 0);
            _ = IceWalk.IsIce(Vector3Int.zero) | (tm != null && tm.IsTilled(Vector3Int.zero));
            var lp = PlayerModel.LocalPlayer;
            var avatar = lp != null ? lp.GetComponent<EntityAvatar>() : null;
            if (avatar != null)
                _ = avatar.Current == AnimId.Walk && avatar.TryGetProgress(AnimId.Walk, out _);
            return true;
        }

        // The position in grid cells (TerrainManager.Grid; WorldToCell is its floor). Walking is the walk animation
        // shown (EntityAvatar.Current), so footfalls follow what is drawn.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool Read(out double x, out double y, out bool walking, out double phase)
        {
            x = y = 0;
            walking = false;
            phase = double.NaN;
            var tm = TerrainManager.Instance;
            var lp = PlayerModel.LocalPlayer;
            if (!inWorld() || tm == null || lp == null)
                return false;
            var grid = tm.Grid;
            Vector3 local = grid.WorldToLocal(lp.transform.position);
            Vector3 size = grid.cellSize + grid.cellGap;
            x = local.x / size.x;
            y = local.y / size.y;
            var avatar = G.AvatarOf(lp);
            if (avatar != null && avatar.Current == AnimId.Walk)
            {
                walking = true;
                if (avatar.TryGetProgress(AnimId.Walk, out float n))
                    phase = n;
            }
            return true;
        }

        // TerrainManager.CanWalkIn's order: the walkable tile, else an ice block.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public CellTiles Cell(int x, int y)
        {
            var c = new CellTiles();
            var tm = TerrainManager.Instance;
            if (tm == null)
                return c;
            var at = new Vector3Int(x, y, 0);
            var walkable = tm.WalkableTilemap.GetTile(at);
            c.Walkable = walkable != null ? walkable.name : null;
            var overlay = G.OverlayOf(tm, log);
            var over = overlay != null ? overlay.GetTile(at) : null;
            c.Overlay = over != null ? over.name : null;
            c.Tilled = tm.IsTilled(at);
            c.Ice = walkable == null && IceWalk.IsIce(at);
            return c;
        }

        static class G
        {
            static PlayerModel player;
            static EntityAvatar avatar;
            static TerrainManager terrain;
            static Tilemap overlay;
            static bool told;

            public static EntityAvatar AvatarOf(PlayerModel lp)
            {
                if (lp != player)
                {
                    player = lp;
                    avatar = lp.GetComponent<EntityAvatar>();
                }
                return avatar;
            }

            public static Tilemap OverlayOf(TerrainManager tm, Action<string> log)
            {
                if (tm == terrain)
                    return overlay;
                terrain = tm;
                overlay = null;
                var parent = tm.WalkableTilemap.transform.parent;
                var found = parent != null ? parent.Find(OverlayName) : null;
                if (found != null)
                    overlay = found.GetComponent<Tilemap>();
                if (overlay == null && !told)
                {
                    told = true;
                    log(
                        "ground: no " + OverlayName + " tilemap beside the walkable one; paths read as the ground below"
                    );
                }
                return overlay;
            }
        }
    }
}
