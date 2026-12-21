namespace ShorelandsMods.Core
{
    internal static class Activities
    {
        // The game's PLAYERSTATE name -> the coarse activity a mod may see. Every fishing step is "fishing", so no
        // event or read can reveal a bite. DEAD is falling through melting ice: the player has already fallen and
        // only waits to wash up at home. Unknown states give null:
        // the caller keeps the previous value rather than guess, since a new fishing step must not look like "idle".
        public static string Fold(string state)
        {
            switch (state)
            {
                case "IDLE":
                case "IDLE_BLOCKING":
                    return "idle";
                case "WALKING":
                    return "walking";
                case "ACTION_HOEING":
                    return "farming";
                case "ACTION_DIALOGUE":
                    return "talking";
                case "DEAD":
                    return "melting";
                case "FISHING":
                    return "fishing";
                default:
                    return state != null && state.StartsWith("ACTION_FISHING") ? "fishing" : null;
            }
        }
    }

    // The local player's activity: OnActivityChanged when the folded value changes.
    internal sealed class ActivityWatch
    {
        public string Now { get; private set; }

        // Arriving in the world (state) or leaving it (null): the baseline, no event.
        public void Reset(string state) => Now = state == null ? null : Activities.Fold(state) ?? "idle";

        public void Next(ModHost host, string state)
        {
            string a = Activities.Fold(state);
            if (a == null || a == Now)
                return;
            Now = a;
            host.Fire("OnActivityChanged", a);
        }
    }
}
