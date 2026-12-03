using Unity.Netcode;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WitchAttackVisual : NetworkBehaviour
{
    [SerializeField] private Color preparationColor = new Color(1f, 0.7f, 1f);
    [SerializeField, Range(0f, 1f)] private float initialBlend = 0.45f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Renderer body;
    private MaterialPropertyBlock original;
    private MaterialPropertyBlock preview;
    private int colorProperty;
    private bool showing;

    // Direction is reserved for directional effects. This cue changes the body color only.
    public void SetPreparationVisual(bool preparing, Vector3 direction, float remainingSeconds, float durationSeconds)
    {
        if (!isActiveAndEnabled || !preparing || !(remainingSeconds > 0f) ||
            !(durationSeconds > 0f) || !float.IsFinite(remainingSeconds) || !float.IsFinite(durationSeconds))
        {
            RestoreAppearance();
            return;
        }

        if (body == null)
            body = GetComponent<MeshRenderer>();
        if (body == null || body.sharedMaterial == null)
            return;

        if (!showing)
        {
            var material = body.sharedMaterial;
            colorProperty = material.HasProperty(BaseColorId) ? BaseColorId : ColorId;
            if (!material.HasProperty(colorProperty))
                return;

            original ??= new MaterialPropertyBlock();
            preview ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(original, 0);
            if (!original.isEmpty)
                body.GetPropertyBlock(preview, 0);
            showing = true;
        }

        // Read the current baseline, including normal synchronized material tint.
        Color baseline;
        if (original.isEmpty)
        {
            body.GetPropertyBlock(preview);
            baseline = preview.HasColor(colorProperty) ? preview.GetColor(colorProperty)
                : body.sharedMaterial.GetColor(colorProperty);
        }
        else
        {
            baseline = original.HasColor(colorProperty) ? original.GetColor(colorProperty)
                : body.sharedMaterial.GetColor(colorProperty);
        }

        float progress = 1f - Mathf.Clamp01(remainingSeconds / durationSeconds);
        Color cue = Color.Lerp(baseline, preparationColor, Mathf.Lerp(initialBlend, 1f, progress));
        cue.a = baseline.a;
        preview.SetColor(colorProperty, cue);
        body.SetPropertyBlock(preview, 0);
    }

    public override void OnNetworkDespawn()
    {
        RestoreAppearance();
        base.OnNetworkDespawn();
    }

    private void OnDisable() => RestoreAppearance();

    private void RestoreAppearance()
    {
        if (!showing)
            return;

        if (body != null)
            body.SetPropertyBlock(original.isEmpty ? null : original, 0);
        showing = false;
    }
}
