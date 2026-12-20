using System;
using UnityEngine;

namespace MemeTaggers.Maps
{
    /// <summary>
    /// Sends the player to <see cref="destination"/> when their body enters this object's
    /// collider (any collider shape; tick "Is Trigger" so players don't bump into it).
    /// </summary>
    [AddComponentMenu("MemeTaggers Map SDK/Teleporter")]
    [RequireComponent(typeof(Collider))]
    public class MapTeleporter : MonoBehaviour
    {
        public Transform destination;
        [Tooltip("Seconds before the same teleporter can fire again.")]
        public float cooldown = 1f;

        /// <summary>Set by the game: where the local player's body is.</summary>
        public static Func<Vector3> LocalPlayerPosition;
        /// <summary>Set by the game: moves the local player (feet position, facing).</summary>
        public static Action<Vector3, Quaternion> TeleportLocalPlayer;

        Collider _collider;
        float _readyAt;

        void Awake() => _collider = GetComponent<Collider>();

        void Update()
        {
            if (destination == null || _collider == null || LocalPlayerPosition == null || TeleportLocalPlayer == null) return;
            if (Time.time < _readyAt) return;
            Vector3 p = LocalPlayerPosition();
            if ((_collider.ClosestPoint(p) - p).sqrMagnitude > 1e-6f) return; // outside
            _readyAt = Time.time + cooldown;
            TeleportLocalPlayer(destination.position, destination.rotation);
        }

        void OnDrawGizmos()
        {
            if (destination == null) return;
            Gizmos.color = new Color(0.8f, 0.4f, 1f);
            Gizmos.DrawLine(transform.position, destination.position);
            Gizmos.DrawWireSphere(destination.position, 0.3f);
        }
    }
}
