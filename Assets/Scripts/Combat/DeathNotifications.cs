using System.Collections.Generic;

namespace Combat
{
    public sealed class DeathNotifications
    {
        private readonly Queue<(Fighter Target, HitResult Hit)> _pending = new();

        internal void Enqueue(Fighter target, HitResult hit) => _pending.Enqueue((target, hit));

        // Squad states publish after traversal so a subscriber may change membership safely.
        public void Publish()
        {
            while (_pending.Count > 0)
            {
                var (target, hit) = _pending.Dequeue();
                target.CompleteDeath(hit);
            }
        }
    }
}
