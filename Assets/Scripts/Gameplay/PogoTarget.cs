using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Backwards-compatible PogoTarget component that inherits full PogoShard behavior
    /// (breaks/disappears on Pogo hit + deals 1 damage & knockback on direct body contact).
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class PogoTarget : PogoShard
    {
    }
}
