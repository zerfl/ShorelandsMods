using System.Runtime.CompilerServices;
using Lua;
using ReworkedCopium;
using ReworkedCopium.Player;
using ShorelandsMods.Core;

namespace ShorelandsMods.Game.Areas
{
    // The pet that follows the player; other players' pets are never read.
    internal sealed class PetArea : Area
    {
        const int NoPet = 0;

        GameHook pet;
        readonly Settled<int> watch = new Settled<int>();

        public override string Name => "Pet";

        protected internal override void Register(AreaSetup s)
        {
            pet = s.Hook("PlayerModel.NetworkfollowPetId, Database.GetItem", "your pet", Touch);
            s.Function(
                    "PetGetFollowing() -> pet:table|nil",
                    "the pet that follows you: { id (its item id), name }; nil when none does and when you are not in "
                        + "the world",
                    c => c.Return(Ready() ? Table(Id()) : LuaValue.Nil)
                )
                .Needs(pet, LuaValue.Nil);
            s.Callback(
                "OnPetChanged( pet:table|nil )",
                "another pet follows you now (pet as PetGetFollowing gives it), or none does any more (nil); not at "
                    + "login"
            );
        }

        bool Ready() => Host.Area<PlayerArea>()?.Ready == true;

        protected internal override void Update(double now)
        {
            if (!pet.Available)
                return;
            bool ready = Ready();
            int id = ready ? Id() : NoPet;
            if (watch.Next(now, ready, id, out _))
                Host.Fire("OnPetChanged", () => Table(id));
        }

        // ---- game access ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Touch()
        {
            if (PlayerModel.LocalPlayer != null)
                _ = Id();
            _ = Database.Instance;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Id() => PlayerModel.LocalPlayer != null ? PlayerModel.LocalPlayer.NetworkfollowPetId : NoPet;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static LuaValue Table(int id)
        {
            if (id == NoPet)
                return LuaValue.Nil;
            var def = Database.Instance != null ? Database.GetItem(id) : null;
            var t = new LuaTable(0, 2);
            t["id"] = id;
            t["name"] = def != null ? def.displayName ?? "" : "";
            return t;
        }
    }
}
