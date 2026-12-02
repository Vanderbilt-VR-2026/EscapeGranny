using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Blood when the Prisoner is hit, kept cheap for Quest:
///   - Spray: a burst of round drops that stretch into short streaks as they fly and fall, plus a small
///     fading mist puff.
///   - Splats: a flat blood stain on the floor under the hit, and one on a nearby wall it sprayed at.
///   - Drips: small spots on the floor (PrisonerHealth leaves these while the Prisoner is injured).
/// The drop and splat textures are made in code (once), so there are no image files to set up.
/// Stains stay until the round ends; at most MaxStains exist at once (the oldest is removed).
/// PrisonerHealth calls this on both headsets.
/// Setup: the material passed in (BloodDrops) uses Universal Render Pipeline/Particles/Unlit with
/// Surface Type Transparent, so the round edges fade instead of showing a square.
/// </summary>
public static class BloodEffect
{
    private const int Drops = 24;
    private const int MaxStains = 40;
    // Real blood is a deep, dark red (it looks almost black once it pools). The material is unlit, so
    // these show as-is even in the dark house: kept low so the blood doesn't glow bright red.
    private static readonly Color DarkBlood = new Color(0.16f, 0.005f, 0.005f);
    private static readonly Color BrightBlood = new Color(0.3f, 0.01f, 0.01f);

    private static Material dropMaterial, stainMaterial;
    private static Mesh quad;
    private static readonly Queue<GameObject> stains = new Queue<GameObject>();

    /// <summary>The spray at the hit, plus stains on the floor below and on a wall behind it.</summary>
    public static void Spawn(Vector3 position, Vector3 direction, Material material)
    {
        if (!Prepare(material)) return;
        Vector3 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.up;

        SpawnDrops(position, dir);
        SpawnMist(position, dir);

        // Floor stain under the hit (a bit ahead, where the drops land).
        Vector3 ahead = position + new Vector3(dir.x, 0f, dir.z) * 0.3f;
        if (Physics.Raycast(ahead + Vector3.up * 0.2f, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore))
            Stain(floor.point, floor.normal, Random.Range(0.35f, 0.55f));

        // Wall stain if they were standing near a wall in the direction of the spray.
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude > 0.01f &&
            Physics.Raycast(position, flat.normalized, out var wall, 1.5f, ~0, QueryTriggerInteraction.Ignore) &&
            Mathf.Abs(wall.normal.y) < 0.5f)
            Stain(wall.point, wall.normal, Random.Range(0.25f, 0.4f));
    }

    /// <summary>A small drip spot on the floor below this point (an injured Prisoner walking).</summary>
    public static void Drip(Vector3 abovePoint, Material material)
    {
        if (!Prepare(material)) return;
        if (Physics.Raycast(abovePoint, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore))
            Stain(floor.point, floor.normal, Random.Range(0.08f, 0.15f));
    }

    private static void SpawnDrops(Vector3 position, Vector3 dir)
    {
        var ps = NewParticles("Blood Drops", position, dir, out var main, out var renderer);
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f);
        main.gravityModifier = 1.2f;

        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Drops) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 30f;
        shape.radius = 0.02f;

        // Streaks: each drop is stretched along the way it's flying.
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.04f;
        renderer.lengthScale = 1.5f;
        ps.Play();
    }

    private static void SpawnMist(Vector3 position, Vector3 dir)
    {
        var ps = NewParticles("Blood Mist", position, dir, out var main, out _);
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.gravityModifier = 0.1f;

        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 45f;
        shape.radius = 0.03f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f)); // puffs out
        ps.Play();
    }

    // Shared setup: a one-shot burst that fades out and deletes itself.
    private static ParticleSystem NewParticles(string name, Vector3 position, Vector3 dir,
                                               out ParticleSystem.MainModule main, out ParticleSystemRenderer renderer)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir));
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // settings can only change while stopped

        main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.startColor = new ParticleSystem.MinMaxGradient(DarkBlood, BrightBlood);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        // Fade out at the end instead of popping away.
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = dropMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    // A flat stain lying on a surface, turned randomly so stains don't all look the same.
    private static void Stain(Vector3 point, Vector3 normal, float size)
    {
        var go = new GameObject("Blood Stain");
        go.transform.position = point + normal * 0.006f; // just above the surface, so it doesn't flicker into it
        go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        go.transform.localScale = Vector3.one * size;
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = stainMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        stains.Enqueue(go);
        while (stains.Count > MaxStains)
        {
            var oldest = stains.Dequeue();
            if (oldest != null) Object.Destroy(oldest);
        }
    }

    // Builds the textures, materials and quad once. False if there's no material to build from.
    private static bool Prepare(Material material)
    {
        if (material == null) return false;
        if (dropMaterial != null && stainMaterial != null && quad != null) return true;

        dropMaterial = new Material(material) { name = "Blood Drop (runtime)" };
        dropMaterial.SetTexture("_BaseMap", MakeDropTexture());
        dropMaterial.SetColor("_BaseColor", Color.white);

        stainMaterial = new Material(material) { name = "Blood Stain (runtime)" };
        stainMaterial.SetTexture("_BaseMap", MakeStainTexture());
        stainMaterial.SetColor("_BaseColor", DarkBlood);

        quad = MakeQuad();
        return true;
    }

    // A soft round drop: solid in the middle, fading to clear at the edge.
    private static Texture2D MakeDropTexture()
    {
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 2.5f)));
            }
        tex.Apply();
        return tex;
    }

    // An irregular splat: a main blob, smaller blobs around it and a few flecks, with soft edges.
    private static Texture2D MakeStainTexture()
    {
        const int n = 128;
        var blobs = new List<Vector3>(); // x, y = centre (0..1), z = radius
        blobs.Add(new Vector3(0.5f, 0.5f, 0.22f));
        for (int i = 0; i < 7; i++)
        {
            float angle = Random.value * Mathf.PI * 2f, dist = Random.Range(0.12f, 0.28f);
            blobs.Add(new Vector3(0.5f + Mathf.Cos(angle) * dist, 0.5f + Mathf.Sin(angle) * dist, Random.Range(0.06f, 0.13f)));
        }
        for (int i = 0; i < 10; i++)
        {
            float angle = Random.value * Mathf.PI * 2f, dist = Random.Range(0.3f, 0.45f);
            blobs.Add(new Vector3(0.5f + Mathf.Cos(angle) * dist, 0.5f + Mathf.Sin(angle) * dist, Random.Range(0.015f, 0.035f)));
        }

        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                float alpha = 0f;
                foreach (var b in blobs)
                {
                    float d = Vector2.Distance(p, new Vector2(b.x, b.y)) / b.z;
                    alpha = Mathf.Max(alpha, Mathf.Clamp01((1f - d) * 4f));
                }
                // Darker in the middle where it pooled, a little lighter at the edges.
                float shade = Mathf.Lerp(0.7f, 1f, Vector2.Distance(p, new Vector2(0.5f, 0.5f)) * 2f);
                tex.SetPixel(x, y, new Color(shade, shade, shade, alpha * 0.9f));
            }
        tex.Apply();
        return tex;
    }

    // A 1 x 1 m square facing +z, with white vertex colours (the particle shader multiplies by them).
    private static Mesh MakeQuad()
    {
        var mesh = new Mesh { name = "Blood Stain Quad" };
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateNormals();
        return mesh;
    }
}
