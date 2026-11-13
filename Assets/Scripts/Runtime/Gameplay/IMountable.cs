using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Something the player can board with a click and ride (balloon now; animals and vehicles later).
    /// While riding, the player follows <see cref="SeatPosition"/> and passes its input to <see cref="Drive"/>.
    /// A click on it or Space gets off at <see cref="ExitPosition"/>.
    /// </summary>
    public interface IMountable
    {
        /// <summary>HUD prompt actions, with the right article ("subir no balão", "descer do balão").</summary>
        string GetOnLabel { get; }
        string GetOffLabel { get; }

        /// <summary>Where the rider's feet go, in world space.</summary>
        Vector3 SeatPosition { get; }

        /// <summary>Where the rider's feet go when getting off toward <paramref name="side"/> (-1 or 1).</summary>
        Vector3 ExitPosition(float side);

        void OnMounted(PlayerController rider);
        void OnDismounted(PlayerController rider);

        /// <summary>Player input while riding (x: left/right, y: up/down). Ignored by mounts that move on their own.</summary>
        void Drive(Vector2 input);
    }
}
