using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Lua;
using ReworkedCopium;
using ReworkedCopium.Farming;
using ReworkedCopium.Messages;
using ShorelandsMods.Core;
using UnityEngine;

namespace ShorelandsMods.Game.Areas
{
    // The crops on the player's own island. Another player's island is never read, also while visiting it.
    internal sealed class CropArea : Area
    {
        GameHook field;
        object followed,
            onChange;
        bool changed;
        readonly CropWatch watch = new CropWatch();

        public override string Name => "Crops";

        protected internal override void Register(AreaSetup s)
        {
            field = s.Hook(
                "FieldController.LocalPlayerField, Cells; Database.GetCrop, CropSO fields",
                "the crops on your island",
                Touch
            );
            s.Function(
                    "CropGetPlanted() -> crops:table|nil",
                    "the crops on your own island as a list of { crop (the id CropGetInfo takes), item (the item id it "
                        + "gives), name, stage (1 = just planted), stages, ready (stage == stages: you can harvest it), "
                        + "watered (it only grows while it is) }, in no useful order and without their place; nil while "
                        + "you are not on your island (the game does not know its crops then)",
                    c => c.Return(Read() is List<Planted> crops ? Planted.List(crops) : LuaValue.Nil)
                )
                .Needs(field, LuaValue.Nil);
            s.Function(
                    "CropCountReady() -> ready:number|nil, planted:number|nil",
                    "how many crops on your own island you can harvest, and how many stand there in all; nil while you "
                        + "are not on your island",
                    c =>
                    {
                        var crops = Read();
                        if (crops == null)
                            return c.Return(LuaValue.Nil, LuaValue.Nil);
                        return c.Return(crops.Count(p => p.Ready), crops.Count);
                    }
                )
                .Needs(field, LuaValue.Nil);
            s.Callback(
                "OnCropsChanged()",
                "something on your own island's field changed: planted, watered, grown or harvested (at most once a "
                    + "frame; read CropGetPlanted), also when you come to your island and when you leave it "
                    + "(CropGetPlanted gives nil then)"
            );
            s.Callback(
                "OnCropsRipened( crops:table )",
                "crops on your own island became ready to harvest while you are there: a list as CropGetPlanted gives; "
                    + "what ripens together is one call. Not for crops that were ready when you came (read "
                    + "CropCountReady in OnCropsChanged)"
            );
        }

        protected internal override void Update(double now)
        {
            if (!field.Available)
                return;
            Follow();
            if (changed)
            {
                changed = false;
                watch.Changed(Host, now, Read());
            }
            watch.Update(Host, now);
        }

        bool Ready() => Host.Area<PlayerArea>()?.Ready == true;

        // ---- game access ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool Touch()
        {
            onChange = new Action<
                Mirror.SyncIDictionary<Vector3Int, WorldCellData>.Operation,
                Vector3Int,
                WorldCellData
            >((op, cell, data) => changed = true);
            var f = FieldController.LocalPlayerField;
            if (f != null)
                _ = f.Cells.Count;
            var cell = default(WorldCellData);
            _ = cell.watered ? cell.crop.stage : cell.crop.cropId;
            var c = Database.Instance != null && Database.IsValidCrop(1) ? Database.GetCrop(1) : null;
            if (c != null)
                _ = c.growthStages.Length + (c.produce != null ? c.produce.id : 0);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Follow()
        {
            var now = Ready() ? FieldController.LocalPlayerField : null;
            if (ReferenceEquals(now, followed))
                return;
            var handler =
                (Action<Mirror.SyncIDictionary<Vector3Int, WorldCellData>.Operation, Vector3Int, WorldCellData>)
                    onChange;
            if (followed is FieldController old)
                old.Cells.OnChange -= handler;
            if (now != null)
                now.Cells.OnChange += handler;
            followed = now;
            changed = true;
        }

        // null while the own field is not loaded.
        [MethodImpl(MethodImplOptions.NoInlining)]
        List<Planted> Read()
        {
            var own = Ready() ? FieldController.LocalPlayerField : null;
            if (own == null)
                return null;
            var crops = new List<Planted>();
            foreach (var kv in own.Cells)
            {
                var crop = kv.Value.crop;
                if (crop.cropId == NetworkCrop.Empty.cropId || !(Of(crop.cropId) is Planted p))
                    continue;
                p.Cell = (kv.Key.x, kv.Key.y);
                p.Stage = crop.stage + 1;
                p.Watered = kv.Value.watered;
                crops.Add(p);
            }
            return crops;
        }

        // A crop of the game's tables, ready to harvest; null for an unknown id.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Planted? Of(int id)
        {
            if (Database.Instance == null || !Database.IsValidCrop(id))
                return null;
            var so = Database.GetCrop(id);
            int stages = so.growthStages != null ? so.growthStages.Length : 0;
            return new Planted
            {
                Crop = id,
                Item = so.produce != null ? so.produce.id : 0,
                Name = so.produce != null ? so.produce.displayName : "",
                Stage = stages,
                Stages = stages,
            };
        }
    }
}
