using UnityEngine;
using UnityEngine.Rendering;

public sealed class SlamRangeVisual : MonoBehaviour
{
    private const int ArcSegments = 32;
    private const float FloorOffset = 0.025f;
    private const float LineWidth = 0.06f;
    private const float DurationSeconds = 0.25f;
    private static readonly Color OutlineColor = new Color(1f, 0.65f, 0.15f);

    private Material outlineMaterial;
    private double expiresAt;

    // Origin, facing and geometry come from the confirmed attack.
    public static void Show(Vector3 origin, Vector3 direction, float range, float angle)
    {
        direction.y = 0f;
        if (!float.IsFinite(origin.x) || !float.IsFinite(origin.z) ||
            !float.IsFinite(direction.x) || !float.IsFinite(direction.z) ||
            direction.sqrMagnitude < 0.000001f || !(range > 0f) ||
            !float.IsFinite(range) || !(angle > 0f && angle <= 360f))
            return;

        // The current gameplay map has a single planar floor. The attack origin
        // is at player height, so only its horizontal coordinates are used.
        var map = FindFirstObjectByType<FanMapLayout>();
        if (map == null)
            return;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            return;

        origin.y = map.GroundHeight + FloorOffset;
        var effect = new GameObject("Slam Range", typeof(LineRenderer));
        effect.transform.position = origin;

        var visual = effect.AddComponent<SlamRangeVisual>();
        visual.expiresAt = Time.unscaledTimeAsDouble + DurationSeconds;
        visual.outlineMaterial = new Material(shader) { color = OutlineColor };

        var outline = effect.GetComponent<LineRenderer>();
        outline.useWorldSpace = false;
        outline.alignment = LineAlignment.TransformZ;
        // LineRenderer spreads along local XY when aligned with TransformZ.
        effect.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        outline.widthMultiplier = LineWidth;
        outline.loop = true;
        outline.shadowCastingMode = ShadowCastingMode.Off;
        outline.receiveShadows = false;
        outline.generateLightingData = true;
        outline.sharedMaterial = visual.outlineMaterial;
        var points = BuildOutline(direction, range, angle);
        outline.positionCount = points.Length;
        outline.SetPositions(points);
    }

    internal static Vector3[] BuildOutline(Vector3 direction, float range, float angle)
    {
        float heading = Mathf.Atan2(direction.x, direction.z);
        float halfAngle = angle * Mathf.Deg2Rad * 0.5f;
        bool fullCircle = angle == 360f;
        var points = new Vector3[fullCircle ? ArcSegments : ArcSegments + 2];
        // Slot zero stays at the attack origin for the two radial edges.
        int firstArcPoint = fullCircle ? 0 : 1;
        for (int i = firstArcPoint; i < points.Length; i++)
        {
            float angularOffset = Mathf.Lerp(-halfAngle, halfAngle,
                (i - firstArcPoint) / (float)ArcSegments);
            float bearing = heading + angularOffset;
            points[i] = new Vector3(Mathf.Sin(bearing) * range, -Mathf.Cos(bearing) * range, 0f);
        }
        return points;
    }

    private void Update()
    {
        if (Time.unscaledTimeAsDouble >= expiresAt)
            Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (outlineMaterial != null)
            Destroy(outlineMaterial);
    }
}
