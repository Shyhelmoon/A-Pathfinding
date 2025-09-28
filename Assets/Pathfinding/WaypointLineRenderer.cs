using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class WaypointLineRenderer : MonoBehaviour
{
    [Tooltip("Offset so the line doesnÅft z-fight with ground")]
    public float yOffset = 0.05f;

    [Tooltip("Width of the path line")]
    public float lineWidth = 0.2f;

    LineRenderer lr;

    void Awake()
    {
        lr = GetComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.alignment = LineAlignment.View;
        lr.widthMultiplier = lineWidth;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 2;

        // Make sure we have a material; create a simple one if not set
        if (lr.sharedMaterial == null)
        {
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = new Color(0.1f, 0.8f, 1f, 0.9f);
            lr.sharedMaterial = mat;
        }

        lr.positionCount = 0;
    }

    public void Show(IList<Vector3> pts)
    {
        if (pts == null || pts.Count == 0)
        {
            Clear();
            return;
        }

        lr.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            p.y += yOffset;
            lr.SetPosition(i, p);
        }
    }

    public void Clear()
    {
        if (lr) lr.positionCount = 0;
    }
}
