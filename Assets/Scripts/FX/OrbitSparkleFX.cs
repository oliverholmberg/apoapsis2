using UnityEngine;

// Shower of twinkling sparkles thrown off a moon when the player completes an orbit around it.
public class OrbitSparkleFX : MonoBehaviour
{
    const float EmitDuration = 0.9f;  // sparkles keep streaming off the moon this long after the burst
    const float MaxLifetime = 1.5f;

    static Texture2D sparkleTexture;

    public static void Spawn(Vector3 position, float bodyRadius, Color color)
    {
        var obj = new GameObject("OrbitSparkles");
        obj.transform.position = position;
        var fx = obj.AddComponent<OrbitSparkleFX>();
        fx.CreateParticles(bodyRadius, color);
    }

    void CreateParticles(float bodyRadius, Color color)
    {
        var ps = gameObject.AddComponent<ParticleSystem>();
        // Duration can only be changed while the system is stopped
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = EmitDuration;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, MaxLifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 120;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);

        var emission = ps.emission;
        emission.rateOverTime = 35f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 45) });

        // Emit from the moon's edge, flying outward
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = bodyRadius;
        shape.radiusThickness = 0f;

        // Slow down as they spread so they hang in the sphere of influence
        var limitVelocity = ps.limitVelocityOverLifetime;
        limitVelocity.enabled = true;
        limitVelocity.limit = 0.6f;
        limitVelocity.dampen = 0.06f;

        // Twinkle: pulse in size a few times, then shrink away
        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.2f),
            new Keyframe(0.12f, 1f),
            new Keyframe(0.3f, 0.45f),
            new Keyframe(0.48f, 0.95f),
            new Keyframe(0.66f, 0.4f),
            new Keyframe(0.82f, 0.7f),
            new Keyframe(1f, 0f)
        ));

        var rotationOverLifetime = ps.rotationOverLifetime;
        rotationOverLifetime.enabled = true;
        rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var alphaGrad = new Gradient();
        alphaGrad.SetKeys(
            new GradientColorKey[] { new(Color.white, 0f), new(Color.white, 1f) },
            new GradientAlphaKey[] { new(1f, 0f), new(1f, 0.6f), new(0f, 1f) }
        );
        colorOverLifetime.color = alphaGrad;

        var renderer = GetComponent<ParticleSystemRenderer>();
        var mat = new Material(Shader.Find("Sprites/Default"));
        mat.mainTexture = GetSparkleTexture();
        renderer.material = mat;
        renderer.sortingOrder = 15;

        ps.Play();
        Destroy(gameObject, EmitDuration + MaxLifetime + 0.2f);
    }

    // Four-point star with a soft bright core
    static Texture2D GetSparkleTexture()
    {
        if (sparkleTexture != null) return sparkleTexture;

        const int size = 48;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = Mathf.Abs((x - half) / half);
                float ny = Mathf.Abs((y - half) / half);

                // Astroid shape gives the thin pointed arms
                float arms = Mathf.Clamp01(1f - (Mathf.Sqrt(nx) + Mathf.Sqrt(ny)));
                float core = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny) * 3f);
                float alpha = Mathf.Clamp01(arms * 2.5f + core);

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        sparkleTexture = tex;
        return sparkleTexture;
    }
}
