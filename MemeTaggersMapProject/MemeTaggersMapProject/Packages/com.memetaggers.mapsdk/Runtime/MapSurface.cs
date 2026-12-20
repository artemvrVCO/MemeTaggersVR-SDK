using UnityEngine;

namespace MemeTaggers.Maps
{
    /// <summary>
    /// Put on any object with a collider to change how it feels to climb on with Gorilla
    /// arm movement. 0 = grippy (default for every collider), 1 = ice.
    /// </summary>
    [AddComponentMenu("MemeTaggers Map SDK/Surface")]
    public class MapSurface : MonoBehaviour
    {
        [Range(0f, 1f)] public float slipperiness = 0.5f;
    }
}
