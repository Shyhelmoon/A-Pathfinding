using System.Collections.Generic;
using UnityEngine;

public class PathDebugGizmos : MonoBehaviour
{
    public Color pathColor = new Color(0.1f, 0.8f, 1f, 0.9f);
    public float yOffset = 0.05f;
    public static List<Vector3> lastPath; // set this from ClickToWaypoints when a path is found

    void OnDrawGizmos()
    {
        if (lastPath == null || lastPath.Count < 2) return;
        Gizmos.color = pathColor;
        for (int i = 0; i < lastPath.Count - 1; i++)
        {
            var a = lastPath[i]; a.y += yOffset;
            var b = lastPath[i + 1]; b.y += yOffset;
            Gizmos.DrawLine(a, b);
        }
    }
}
