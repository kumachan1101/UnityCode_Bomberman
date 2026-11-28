using UnityEngine;

public class ExplosionImpactFeedback : MonoBehaviour
{
    public const float EffectLifetimeSeconds = 0.46f;
    private const int ShockwaveSegments = 36;
    private const float GlobalImpulseCooldown = 0.075f;

    private static Material additiveMaterial;
    private static Material smokeMaterial;
    private static Material shockwaveMaterial;
    private static float nextGlobalImpulseTime;

    private Transform effectRoot;
    private Transform coreTransform;
    private MeshRenderer coreRenderer;
    private LineRenderer shockwave;
    private ParticleSystem sparks;
    private ParticleSystem smoke;
    private Light impactLight;
    private MaterialPropertyBlock propertyBlock;
    private float elapsed;
    private bool initialized;

    public bool IsPlaying { get; private set; }
    public Vector3 LastWorldPosition { get; private set; }
    public int ParticleSystemCount => initialized ? 2 : 0;
    public bool HasShockwave => shockwave != null;
    public bool HasImpactLight => impactLight != null;

    public void Play(Vector3 worldPosition)
    {
        EnsureInitialized();
        LastWorldPosition = worldPosition;
        elapsed = 0f;
        IsPlaying = true;

        effectRoot.gameObject.SetActive(true);
        coreRenderer.enabled = true;
        coreTransform.localScale = Vector3.one * 0.18f;
        shockwave.enabled = true;
        impactLight.enabled = true;
        impactLight.intensity = 4.5f;
        impactLight.range = 3.4f;
        SetCoreColor(new Color(1f, 0.82f, 0.28f, 1f));
        UpdateShockwave(0.28f, 0.92f);

        sparks.Clear(true);
        smoke.Clear(true);
        sparks.Play(true);
        smoke.Play(true);
        sparks.Emit(20);
        smoke.Emit(10);

        if (Time.unscaledTime >= nextGlobalImpulseTime)
        {
            nextGlobalImpulseTime = Time.unscaledTime + GlobalImpulseCooldown;
            MainCameraController.AddExplosionImpulse(worldPosition);
        }
    }

    private void Update()
    {
        Advance(Time.unscaledDeltaTime);
    }

    public void Advance(float unscaledDeltaTime)
    {
        if (!IsPlaying) return;
        elapsed += Mathf.Max(0f, unscaledDeltaTime);
        float normalized = Mathf.Clamp01(elapsed / EffectLifetimeSeconds);
        float fade = 1f - normalized;
        float coreScale = Mathf.Lerp(0.18f, 1.75f, Mathf.Sin(normalized * Mathf.PI * 0.5f));
        coreTransform.localScale = Vector3.one * coreScale;
        SetCoreColor(new Color(1f, Mathf.Lerp(0.9f, 0.18f, normalized),
            0.05f, fade * fade));

        UpdateShockwave(Mathf.Lerp(0.28f, 2.45f, normalized), fade * 0.92f);
        impactLight.intensity = 4.5f * fade * fade;
        impactLight.range = Mathf.Lerp(3.4f, 1.2f, normalized);

        if (normalized < 1f) return;
        IsPlaying = false;
        coreRenderer.enabled = false;
        shockwave.enabled = false;
        impactLight.enabled = false;
    }

    private void OnDisable()
    {
        IsPlaying = false;
        if (!initialized) return;
        coreRenderer.enabled = false;
        shockwave.enabled = false;
        impactLight.enabled = false;
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        propertyBlock = new MaterialPropertyBlock();
        EnsureMaterials();

        GameObject root = new GameObject("ImpactFx");
        root.transform.SetParent(transform, false);
        effectRoot = root.transform;

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "FlashCore";
        core.transform.SetParent(effectRoot, false);
        Collider coreCollider = core.GetComponent<Collider>();
        if (coreCollider != null)
        {
            coreCollider.enabled = false;
        }
        coreTransform = core.transform;
        coreRenderer = core.GetComponent<MeshRenderer>();
        coreRenderer.sharedMaterial = additiveMaterial;
        coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        coreRenderer.receiveShadows = false;

        GameObject ring = new GameObject("ShockwaveRing");
        ring.transform.SetParent(effectRoot, false);
        ring.transform.localPosition = Vector3.up * 0.08f;
        shockwave = ring.AddComponent<LineRenderer>();
        shockwave.useWorldSpace = false;
        shockwave.loop = true;
        shockwave.positionCount = ShockwaveSegments;
        shockwave.widthMultiplier = 0.12f;
        shockwave.numCornerVertices = 2;
        shockwave.sharedMaterial = shockwaveMaterial;
        shockwave.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shockwave.receiveShadows = false;

        sparks = CreateParticleSystem("ImpactSparks", true);
        smoke = CreateParticleSystem("ImpactSmoke", false);

        GameObject lightObject = new GameObject("ImpactLight");
        lightObject.transform.SetParent(effectRoot, false);
        lightObject.transform.localPosition = Vector3.up * 0.45f;
        impactLight = lightObject.AddComponent<Light>();
        impactLight.type = LightType.Point;
        impactLight.color = new Color(1f, 0.36f, 0.08f);
        impactLight.shadows = LightShadows.None;
        impactLight.renderMode = LightRenderMode.ForcePixel;
    }

    private ParticleSystem CreateParticleSystem(string objectName, bool sparkSystem)
    {
        GameObject particleObject = new GameObject(objectName);
        particleObject.transform.SetParent(effectRoot, false);
        ParticleSystem system = particleObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = sparkSystem ? 32 : 20;
        main.startLifetime = sparkSystem
            ? new ParticleSystem.MinMaxCurve(0.22f, 0.48f)
            : new ParticleSystem.MinMaxCurve(0.48f, 0.86f);
        main.startSpeed = sparkSystem
            ? new ParticleSystem.MinMaxCurve(3.2f, 6.8f)
            : new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
        main.startSize = sparkSystem
            ? new ParticleSystem.MinMaxCurve(0.045f, 0.12f)
            : new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
        main.gravityModifier = sparkSystem ? 1.35f : -0.08f;
        main.startColor = sparkSystem
            ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.15f),
                new Color(1f, 0.24f, 0.04f))
            : new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.18f, 0.05f, 0.72f),
                new Color(0.13f, 0.11f, 0.1f, 0.5f));

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = sparkSystem ? 0.18f : 0.3f;

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(sparkSystem ? Color.white : new Color(0.55f, 0.2f, 0.07f), 0f),
                new GradientColorKey(sparkSystem ? new Color(1f, 0.18f, 0.01f) : new Color(0.12f, 0.1f, 0.09f), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        ParticleSystemRenderer renderer = particleObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sparkSystem ? additiveMaterial : smokeMaterial;
        renderer.renderMode = sparkSystem
            ? ParticleSystemRenderMode.Stretch
            : ParticleSystemRenderMode.Billboard;
        if (sparkSystem)
        {
            renderer.lengthScale = 2.8f;
            renderer.velocityScale = 0.18f;
        }
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return system;
    }

    private void SetCoreColor(Color color)
    {
        propertyBlock.SetColor("_Color", color);
        coreRenderer.SetPropertyBlock(propertyBlock);
    }

    private void UpdateShockwave(float radius, float alpha)
    {
        for (int i = 0; i < ShockwaveSegments; i++)
        {
            float angle = i * Mathf.PI * 2f / ShockwaveSegments;
            shockwave.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius,
                0f, Mathf.Sin(angle) * radius));
        }
        Color color = new Color(1f, 0.5f, 0.08f, alpha);
        shockwave.startColor = color;
        shockwave.endColor = color;
        shockwave.widthMultiplier = Mathf.Lerp(0.18f, 0.035f,
            Mathf.InverseLerp(0.28f, 2.45f, radius));
    }

    private static void EnsureMaterials()
    {
        if (additiveMaterial == null)
        {
            additiveMaterial = CreateMaterial(
                "Legacy Shaders/Particles/Additive", "Particles/Standard Unlit", "Sprites/Default");
            additiveMaterial.name = "Runtime Explosion Additive";
        }
        if (smokeMaterial == null)
        {
            smokeMaterial = CreateMaterial(
                "Legacy Shaders/Particles/Alpha Blended", "Particles/Standard Unlit", "Sprites/Default");
            smokeMaterial.name = "Runtime Explosion Smoke";
        }
        if (shockwaveMaterial == null)
        {
            shockwaveMaterial = CreateMaterial("Unlit/Color", "Sprites/Default");
            shockwaveMaterial.name = "Runtime Explosion Shockwave";
        }
    }

    private static Material CreateMaterial(params string[] shaderNames)
    {
        foreach (string shaderName in shaderNames)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader);
        }
        return new Material(Shader.Find("Standard"));
    }
}
