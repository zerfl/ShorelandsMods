using System.Collections.Generic;

namespace ShorelandsMods.Core
{
    // A value the server sends in several steps (at login the aura first arrives empty): a change counts once it has
    // held for SettleSeconds. The first settled value in the world is the baseline.
    internal sealed class Settled<T>
    {
        public const double SettleSeconds = 0.5;

        readonly IEqualityComparer<T> same;
        T reported,
            seen;
        double since;
        bool hasReported,
            hasSeen;

        public Settled(IEqualityComparer<T> same = null)
        {
            this.same = same ?? EqualityComparer<T>.Default;
        }

        // True when now's value is a change to report; before is the value reported last.
        public bool Next(double now, bool inWorld, T value, out T before)
        {
            before = reported;
            if (!inWorld)
            {
                hasReported = hasSeen = false;
                return false;
            }
            if (!hasSeen || !same.Equals(value, seen))
            {
                seen = value;
                since = now;
                hasSeen = true;
            }
            if (now - since < SettleSeconds || hasReported && same.Equals(value, reported))
                return false;
            bool change = hasReported;
            reported = value;
            hasReported = true;
            return change;
        }
    }
}
