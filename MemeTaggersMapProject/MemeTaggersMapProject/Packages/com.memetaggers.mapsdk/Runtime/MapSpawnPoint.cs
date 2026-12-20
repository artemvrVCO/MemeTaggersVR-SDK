using UnityEngine;

namespace MemeTaggers.Maps
{
    /// <summary>
    /// Where players appear in your map. Put it on the floor; the blue arrow is the way
    /// players face. Add several and each player gets a random one.
    /// </summary>
    [AddComponentMenu("MemeTaggers Map SDK/Spawn Point")]
    public class MapSpawnPoint : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            Vector3 p = transform.position;
            Gizmos.color = new Color(0.35f, 0.85f, 1f, 0.8f);
            Gizmos.DrawWireSphere(p + Vector3.up * 0.25f, 0.25f);
            Gizmos.DrawWireSphere(p + Vector3.up * 1.45f, 0.18f);
            Gizmos.DrawLine(p + Vector3.up * 0.25f, p + Vector3.up * 1.3f);
            Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(p + Vector3.up * 0.05f, p + Vector3.up * 0.05f + f * 0.8f);
            Gizmos.DrawSphere(p + Vector3.up * 0.05f + f * 0.8f, 0.05f);
        }
    }
}
