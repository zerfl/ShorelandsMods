using System.Linq;
using System.Runtime.CompilerServices;
using Lua;
using ReworkedCopium;
using ReworkedCopium.Player;
using ShorelandsMods.Core;

namespace ShorelandsMods.Game.Areas
{
    // The player's own aura; other players' auras are never read.
    internal sealed class AuraArea : Area
    {
        GameHook aura;
        readonly Settled<byte[]> watch = new Settled<byte[]>(new Auras.SameStrengths());
        static object player,
            auras;

        public override string Name => "Aura";

        protected internal override void Register(AreaSetup s)
        {
            aura = s.Hook("PlayerAuras.Networklooks, PlayerAuraLooks.EffectFor", "your aura", Touch);
            s.Function(
                    "AuraGet() -> aura:table|nil",
                    "your aura, from the koi you carry: { [effect] = strength } with all 20 effects, each from 0 (not "
                        + "there) to 255. The effects: "
                        + string.Join(", ", Auras.Effects)
                        + "; nil when you are not in the world",
                    c => c.Return(Ready() ? (LuaValue)Auras.Table(Looks()) : LuaValue.Nil)
                )
                .Needs(aura, LuaValue.Nil);
            s.Callback(
                "OnAuraChanged( aura:table, before:table )",
                "a strength in your aura changed, as when you take or put away a koi: the aura now and the one before, "
                    + "both as AuraGet gives them. Called once it has held for "
                    + LuaText.Num(Settled<int>.SettleSeconds)
                    + " s; not at login"
            );
        }

        bool Ready() => Host.Area<PlayerArea>()?.Ready == true;

        protected internal override void Update(double now)
        {
            if (!aura.Available)
                return;
            bool ready = Ready();
            var looks = ready ? Looks() : Auras.None;
            if (watch.Next(now, ready, looks, out var before))
                Host.Fire("OnAuraChanged", 2, () => new Args(Auras.Table(looks), Auras.Table(before)));
        }

        // ---- game access ----

        // The names are only right while the game keeps the effects in this order.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Touch()
        {
            if (PlayerModel.LocalPlayer != null)
                _ = Looks();
            return PlayerAuraLooks.EffectFor.Select(t => Auras.NameOf(t.Name)).SequenceEqual(Auras.Effects);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static byte[] Looks()
        {
            var lp = PlayerModel.LocalPlayer;
            if (lp == null)
                return Auras.None;
            if (!ReferenceEquals(lp, player))
            {
                player = lp;
                auras = lp.GetComponent<PlayerAuras>();
            }
            var a = (PlayerAuras)auras;
            return a != null && a.HasLooks ? a.Networklooks : Auras.None;
        }
    }
}
