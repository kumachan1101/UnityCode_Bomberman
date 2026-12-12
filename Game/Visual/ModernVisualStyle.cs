using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public enum ModernBlockKind
{
    Ground,
    Fixed,
    Destructible
}

public static class ModernTeamIdentity
{
    private static readonly Color PlayerOne = new Color(0.92f, 0.1f, 0.24f, 1f);
    private static readonly Color PlayerTwo = new Color(0.05f, 0.36f, 1f, 1f);
    private static readonly Color PlayerThree = new Color(0.1f, 0.9f, 0.22f, 1f);
    private static readonly Color PlayerFour = new Color(1f, 0.86f, 0.04f, 1f);

    public static Color ResolvePlayer(GameObject target)
    {
        if (target == null) return Color.white;
        string materialType = MaterialResolver.GetBomMaterialByPlayerName(target.name);
        return FromMaterialType(materialType, Color.white);
    }

    public static Color ResolveBomb(GameObject target, Renderer sourceRenderer = null)
    {
        if (target != null)
        {
            Bom_Base_MaterialHandler handler = target.GetComponent<Bom_Base_MaterialHandler>();
            if (handler != null && !string.IsNullOrEmpty(handler.sMaterialKind))
                return FromMaterialType(handler.sMaterialKind, Color.white);
        }
        return ResolveRendererOrObject(target, sourceRenderer, Color.white);
    }

    public static Color ResolveExplosion(GameObject target, Renderer sourceRenderer = null)
    {
        return ResolveRendererOrObject(target, sourceRenderer, new Color(1f, 0.32f, 0.04f, 1f));
    }

    public static Color FromMaterialType(string materialType, Color fallback)
    {
        if (string.IsNullOrEmpty(materialType)) return fallback;
        if (materialType.Contains(MaterialTypes.BomMaterial1) || materialType.Contains(ExplosionTypes.Explosion1))
            return PlayerOne;
        if (materialType.Contains(MaterialTypes.BomMaterial2) || materialType.Contains(ExplosionTypes.Explosion2))
            return PlayerTwo;
        if (materialType.Contains(MaterialTypes.BomMaterial3) || materialType.Contains(ExplosionTypes.Explosion3))
            return PlayerThree;
        if (materialType.Contains(MaterialTypes.BomMaterial4) || materialType.Contains(ExplosionTypes.Explosion4))
            return PlayerFour;
        return fallback;
    }

    private static Color ResolveRendererOrObject(GameObject target, Renderer sourceRenderer, Color fallback)
    {
        if (sourceRenderer == null && target != null) sourceRenderer = target.GetComponent<Renderer>();
        if (sourceRenderer != null && sourceRenderer.sharedMaterial != null)
        {
            string materialName = sourceRenderer.sharedMaterial.name.Replace(" (Instance)", "");
            Color fromName = FromMaterialType(materialName, Color.clear);
            if (fromName.a > 0f) return fromName;
        }

        if (target != null)
        {
            Color fromObject = FromMaterialType(target.name.Replace("(Clone)", ""), Color.clear);
            if (fromObject.a > 0f) return fromObject;
        }
        return fallback;
    }
}

public static class ModernVisualStyle
{
    private static Mesh beveledCubeMesh;
    private static Mesh crateTrimMesh;
    private static Material crateTrimMaterial;
    private static int configuredSceneHandle = int.MinValue;

    public static void ApplyBlock(GameObject target, ModernBlockKind kind)
    {
        if (target == null) return;

        ConfigureSceneLighting();
        MeshRenderer renderer = target.GetComponentInChildren<MeshRenderer>();
        MeshFilter meshFilter = target.GetComponentInChildren<MeshFilter>();
        if (renderer == null || meshFilter == null) return;

        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.receiveShadows = true;
        renderer.lightProbeUsage = LightProbeUsage.BlendProbes;

        if (kind != ModernBlockKind.Ground)
        {
            meshFilter.sharedMesh = GetBeveledCubeMesh();
        }

        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        float variation = DeterministicVariation(target.transform.position);
        Color tint;
        float smoothness;
        if (kind == ModernBlockKind.Ground)
        {
            tint = Color.Lerp(new Color(0.82f, 0.92f, 0.78f),
                new Color(0.96f, 1f, 0.91f), variation);
            smoothness = 0.12f;
        }
        else if (kind == ModernBlockKind.Fixed)
        {
            tint = Color.Lerp(new Color(0.74f, 0.78f, 0.82f),
                new Color(0.96f, 0.91f, 0.82f), variation);
            smoothness = 0.2f;
        }
        else
        {
            tint = Color.Lerp(new Color(0.8f, 0.62f, 0.4f),
                new Color(1f, 0.86f, 0.62f), variation);
            smoothness = 0.16f;
        }

        properties.SetColor("_Color", tint);
        properties.SetFloat("_Glossiness", smoothness);
        properties.SetFloat("_Metallic", kind == ModernBlockKind.Fixed ? 0.04f : 0f);
        renderer.SetPropertyBlock(properties);

        if (kind == ModernBlockKind.Destructible)
        {
            EnsureCrateTrim(target.transform);
        }
    }

    public static ModernBombVisual ApplyBomb(GameObject target)
    {
        if (target == null) return null;
        ConfigureSceneLighting();
        ModernBombVisual visual = target.GetComponent<ModernBombVisual>();
        if (visual == null) visual = target.AddComponent<ModernBombVisual>();
        visual.RefreshNow();
        return visual;
    }

    public static ModernCharacterVisual ApplyPlayer(GameObject target)
    {
        if (target == null) return null;
        ConfigureSceneLighting();
        ModernCharacterVisual visual = target.GetComponent<ModernCharacterVisual>();
        if (visual == null) visual = target.AddComponent<ModernCharacterVisual>();
        visual.EnsureInitialized();
        return visual;
    }

    public static ModernItemVisual ApplyItem(GameObject target)
    {
        if (target == null) return null;
        ConfigureSceneLighting();
        ModernItemVisual visual = target.GetComponent<ModernItemVisual>();
        if (visual == null) visual = target.AddComponent<ModernItemVisual>();
        visual.EnsureInitialized();
        return visual;
    }

    public static ModernExplosionBody ApplyExplosion(GameObject target)
    {
        if (target == null) return null;
        ConfigureSceneLighting();
        ModernExplosionBody visual = target.GetComponent<ModernExplosionBody>();
        if (visual == null) visual = target.AddComponent<ModernExplosionBody>();
        visual.Play();
        return visual;
    }

    public static ModernGroundInlayVisual ApplyGroundInlay(GameObject target)
    {
        if (target == null) return null;
        if (target.TryGetComponent(out ModernExplosionBody blast)) blast.Stop();
        ModernGroundInlayVisual visual = target.GetComponent<ModernGroundInlayVisual>();
        if (visual == null) visual = target.AddComponent<ModernGroundInlayVisual>();
        visual.Show();
        return visual;
    }

    private static void ConfigureSceneLighting()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (configuredSceneHandle == scene.handle) return;
        configuredSceneHandle = scene.handle;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.5f, 0.61f);
        RenderSettings.ambientEquatorColor = new Color(0.31f, 0.34f, 0.35f);
        RenderSettings.ambientGroundColor = new Color(0.13f, 0.11f, 0.09f);
        RenderSettings.ambientIntensity = 0.92f;
        RenderSettings.reflectionIntensity = 0.65f;

        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;
        QualitySettings.shadowDistance = 45f;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.antiAliasing = Application.isMobilePlatform ? 2 : 4;

        Light[] lights = Object.FindObjectsOfType<Light>();
        foreach (Light light in lights)
        {
            if (light == null || light.type != LightType.Directional) continue;
            light.color = new Color(1f, 0.91f, 0.78f);
            light.intensity = 1.08f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.72f;
            light.shadowBias = 0.045f;
            light.shadowNormalBias = 0.34f;
            light.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }
    }

    private static void EnsureCrateTrim(Transform target)
    {
        if (target.Find("ModernCrateTrim") != null) return;

        GameObject trim = new GameObject("ModernCrateTrim");
        trim.transform.SetParent(target, false);
        MeshFilter filter = trim.AddComponent<MeshFilter>();
        MeshRenderer renderer = trim.AddComponent<MeshRenderer>();
        filter.sharedMesh = GetCrateTrimMesh();
        renderer.sharedMaterial = GetCrateTrimMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.receiveShadows = true;
    }

    private static float DeterministicVariation(Vector3 position)
    {
        float value = Mathf.Sin(position.x * 12.9898f + position.z * 78.233f) * 43758.5453f;
        return Mathf.Abs(value - Mathf.Floor(value));
    }

    private static Mesh GetBeveledCubeMesh()
    {
        if (beveledCubeMesh != null) return beveledCubeMesh;
        beveledCubeMesh = BuildBeveledCube(0.105f);
        beveledCubeMesh.name = "Runtime Beveled Cube";
        return beveledCubeMesh;
    }

    private static Mesh BuildBeveledCube(float bevel)
    {
        float half = 0.5f;
        float inset = half - bevel;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        AddQuad(vertices, normals, uvs, triangles,
            new Vector3(-inset, -inset, half), new Vector3(inset, -inset, half),
            new Vector3(inset, inset, half), new Vector3(-inset, inset, half), Vector3.forward);
        AddQuad(vertices, normals, uvs, triangles,
            new Vector3(inset, -inset, -half), new Vector3(-inset, -inset, -half),
            new Vector3(-inset, inset, -half), new Vector3(inset, inset, -half), Vector3.back);
        AddQuad(vertices, normals, uvs, triangles,
            new Vector3(half, -inset, inset), new Vector3(half, -inset, -inset),
            new Vector3(half, inset, -inset), new Vector3(half, inset, inset), Vector3.right);
        AddQuad(vertices, normals, uvs, triangles,
            new Vector3(-half, -inset, -inset), new Vector3(-half, -inset, inset),
            new Vector3(-half, inset, inset), new Vector3(-half, inset, -inset), Vector3.left);
        AddQuad(vertices, normals, uvs, triangles,
            new Vector3(-inset, half, inset), new Vector3(inset, half, inset),
            new Vector3(inset, half, -inset), new Vector3(-inset, half, -inset), Vector3.up);
        AddQuad(vertices, normals, uvs, triangles,
            new Vector3(-inset, -half, -inset), new Vector3(inset, -half, -inset),
            new Vector3(inset, -half, inset), new Vector3(-inset, -half, inset), Vector3.down);

        int[] signs = { -1, 1 };
        foreach (int sx in signs)
        {
            foreach (int sy in signs)
            {
                Vector3 normal = new Vector3(sx, sy, 0f).normalized;
                AddQuadAuto(vertices, normals, uvs, triangles,
                    new Vector3(sx * half, sy * inset, -inset),
                    new Vector3(sx * half, sy * inset, inset),
                    new Vector3(sx * inset, sy * half, inset),
                    new Vector3(sx * inset, sy * half, -inset), normal);
            }
        }
        foreach (int sx in signs)
        {
            foreach (int sz in signs)
            {
                Vector3 normal = new Vector3(sx, 0f, sz).normalized;
                AddQuadAuto(vertices, normals, uvs, triangles,
                    new Vector3(sx * half, -inset, sz * inset),
                    new Vector3(sx * half, inset, sz * inset),
                    new Vector3(sx * inset, inset, sz * half),
                    new Vector3(sx * inset, -inset, sz * half), normal);
            }
        }
        foreach (int sy in signs)
        {
            foreach (int sz in signs)
            {
                Vector3 normal = new Vector3(0f, sy, sz).normalized;
                AddQuadAuto(vertices, normals, uvs, triangles,
                    new Vector3(-inset, sy * half, sz * inset),
                    new Vector3(inset, sy * half, sz * inset),
                    new Vector3(inset, sy * inset, sz * half),
                    new Vector3(-inset, sy * inset, sz * half), normal);
            }
        }
        foreach (int sx in signs)
        {
            foreach (int sy in signs)
            {
                foreach (int sz in signs)
                {
                    Vector3 normal = new Vector3(sx, sy, sz).normalized;
                    AddTriangleAuto(vertices, normals, uvs, triangles,
                        new Vector3(sx * half, sy * inset, sz * inset),
                        new Vector3(sx * inset, sy * half, sz * inset),
                        new Vector3(sx * inset, sy * inset, sz * half), normal);
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static void AddQuad(List<Vector3> vertices, List<Vector3> normals,
        List<Vector2> uvs, List<int> triangles, Vector3 a, Vector3 b, Vector3 c,
        Vector3 d, Vector3 normal)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        for (int i = 0; i < 4; i++) normals.Add(normal);
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f));
        uvs.Add(new Vector2(0f, 1f));
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 3);
    }

    private static void AddQuadAuto(List<Vector3> vertices, List<Vector3> normals,
        List<Vector2> uvs, List<int> triangles, Vector3 a, Vector3 b, Vector3 c,
        Vector3 d, Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
        {
            Vector3 swap = b;
            b = d;
            d = swap;
        }
        AddQuad(vertices, normals, uvs, triangles, a, b, c, d, normal);
    }

    private static void AddTriangleAuto(List<Vector3> vertices, List<Vector3> normals,
        List<Vector2> uvs, List<int> triangles, Vector3 a, Vector3 b, Vector3 c,
        Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
        {
            Vector3 swap = b;
            b = c;
            c = swap;
        }
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        normals.Add(normal);
        normals.Add(normal);
        normals.Add(normal);
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(0.5f, 1f));
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
    }

    private static Mesh GetCrateTrimMesh()
    {
        if (crateTrimMesh != null) return crateTrimMesh;

        CombineInstance[] parts = new CombineInstance[6];
        Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        parts[0] = BoxPart(cube, new Vector3(0f, 0.525f, 0.42f), new Vector3(0.92f, 0.055f, 0.075f), 0f);
        parts[1] = BoxPart(cube, new Vector3(0f, 0.525f, -0.42f), new Vector3(0.92f, 0.055f, 0.075f), 0f);
        parts[2] = BoxPart(cube, new Vector3(0.42f, 0.525f, 0f), new Vector3(0.075f, 0.055f, 0.92f), 0f);
        parts[3] = BoxPart(cube, new Vector3(-0.42f, 0.525f, 0f), new Vector3(0.075f, 0.055f, 0.92f), 0f);
        parts[4] = BoxPart(cube, new Vector3(0f, 0.54f, 0f), new Vector3(0.075f, 0.065f, 1.02f), 45f);
        parts[5] = BoxPart(cube, new Vector3(0f, 0.54f, 0f), new Vector3(0.075f, 0.065f, 1.02f), -45f);

        crateTrimMesh = new Mesh();
        crateTrimMesh.name = "Runtime Crate Trim";
        crateTrimMesh.CombineMeshes(parts, true, true, false);
        crateTrimMesh.RecalculateBounds();
        return crateTrimMesh;
    }

    private static CombineInstance BoxPart(Mesh cube, Vector3 position, Vector3 scale, float yRotation)
    {
        CombineInstance part = new CombineInstance();
        part.mesh = cube;
        part.transform = Matrix4x4.TRS(position, Quaternion.Euler(0f, yRotation, 0f), scale);
        return part;
    }

    private static Material GetCrateTrimMaterial()
    {
        if (crateTrimMaterial != null) return crateTrimMaterial;
        crateTrimMaterial = VisualMaterialFactory.CreateStandard(
            "Runtime Crate Reinforcement", new Color(0.24f, 0.105f, 0.035f), 0.02f, 0.18f);
        return crateTrimMaterial;
    }
}

public static class VisualMaterialFactory
{
    private static Material additiveMaterial;
    private static Material teamColorMaterial;
    private static Material teamColorOpaqueMaterial;
    private static Material smokeMaterial;
    private static Material contactShadowMaterial;
    private static Texture2D softSmokeTexture;

    public static Material Additive
    {
        get
        {
            if (additiveMaterial == null)
            {
                additiveMaterial = CreateWithFallback("Legacy Shaders/Particles/Additive",
                    "Particles/Standard Unlit", "Sprites/Default");
                additiveMaterial.name = "Runtime Modern Fire";
            }
            return additiveMaterial;
        }
    }

    public static Material TeamColorTransparent
    {
        get
        {
            if (teamColorMaterial == null)
            {
                teamColorMaterial = CreateWithFallback("Unlit/Transparent", "Sprites/Default");
                teamColorMaterial.name = "Runtime Readable Team Color";
                teamColorMaterial.color = Color.white;
            }
            return teamColorMaterial;
        }
    }

    public static Material TeamColorOpaque
    {
        get
        {
            if (teamColorOpaqueMaterial == null)
            {
                teamColorOpaqueMaterial = CreateStandard("Runtime Solid Team Color",
                    Color.white, 0.02f, 0.24f);
            }
            return teamColorOpaqueMaterial;
        }
    }

    public static Material Smoke
    {
        get
        {
            if (smokeMaterial == null)
            {
                smokeMaterial = CreateWithFallback("Legacy Shaders/Particles/Alpha Blended",
                    "Particles/Standard Unlit", "Sprites/Default");
                smokeMaterial.name = "Runtime Modern Smoke";
                if (smokeMaterial.HasProperty("_MainTex"))
                    smokeMaterial.SetTexture("_MainTex", GetSoftSmokeTexture());
            }
            return smokeMaterial;
        }
    }

    public static Material ContactShadow
    {
        get
        {
            if (contactShadowMaterial == null)
            {
                contactShadowMaterial = CreateWithFallback("Unlit/Transparent", "Sprites/Default");
                contactShadowMaterial.name = "Runtime Contact Shadow";
                contactShadowMaterial.color = new Color(0.02f, 0.025f, 0.03f, 0.28f);
            }
            return contactShadowMaterial;
        }
    }

    public static Material CreateStandard(string name, Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");
        Material material = new Material(shader);
        material.name = name;
        material.color = color;
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        return material;
    }

    public static void SetParticleColor(MaterialPropertyBlock properties, Color color)
    {
        properties.SetColor("_Color", color);
        properties.SetColor("_TintColor", color);
    }

    private static Texture2D GetSoftSmokeTexture()
    {
        if (softSmokeTexture != null) return softSmokeTexture;
        const int size = 64;
        softSmokeTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        softSmokeTexture.name = "Runtime Soft Smoke";
        softSmokeTexture.wrapMode = TextureWrapMode.Clamp;
        softSmokeTexture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float radius = Mathf.Sqrt(nx * nx + ny * ny);
                float edge = 1f - Mathf.SmoothStep(0.18f, 1f, radius);
                float cloud = Mathf.PerlinNoise(x * 0.105f + 1.7f, y * 0.105f + 3.1f);
                float alpha = Mathf.Clamp01(edge * Mathf.Lerp(0.58f, 1f, cloud));
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        softSmokeTexture.SetPixels(pixels);
        softSmokeTexture.Apply(false, true);
        return softSmokeTexture;
    }

    private static Material CreateWithFallback(params string[] shaderNames)
    {
        foreach (string shaderName in shaderNames)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null) return new Material(shader);
        }
        return CreateStandard("Runtime Fallback", Color.white, 0f, 0f);
    }
}

public sealed class ModernBombVisual : MonoBehaviour
{
    private static Material shellMaterial;
    private static Material collarMaterial;
    private static Material fuseMaterial;
    private static Material teamBandMaterial;

    private Transform visualRoot;
    private Transform ember;
    private Light fuseLight;
    private ParticleSystem fuseSmoke;
    private Renderer shellRenderer;
    private Renderer teamBandRenderer;
    private MaterialPropertyBlock shellProperties;
    private MaterialPropertyBlock teamBandProperties;
    private bool initialized;

    private float fuseStartedAt;

    public bool HasFuseLight => fuseLight != null;
    public bool HasFuseSmoke => fuseSmoke != null;
    public bool HasTeamBand => teamBandRenderer != null;
    public Color TeamColor { get; private set; } = Color.white;

    private void Awake()
    {
        EnsureInitialized();
    }

    private IEnumerator Start()
    {
        yield return null;
        RefreshNow();
    }

    public void BeginFuse()
    {
        fuseStartedAt = Time.time;
    }

    private void Update()
    {
        if (!initialized) return;
        float elapsed = Mathf.Clamp(Time.time - fuseStartedAt, 0f, Bom_Base.FuseSeconds);
        float urgency = Mathf.InverseLerp(Bom_Base.FuseSeconds - 0.8f, Bom_Base.FuseSeconds, elapsed);
        float phase = elapsed * 12f + urgency * urgency * 10f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(phase);
        ember.localScale = Vector3.one * (Mathf.Lerp(0.075f, 0.115f, pulse) + 0.035f * urgency);
        fuseLight.intensity = Mathf.Lerp(0.65f, 1.8f, pulse) + 0.6f * urgency;
        fuseLight.range = Mathf.Lerp(1.1f, 1.65f, pulse);
    }

    private void OnEnable()
    {
        if (fuseSmoke != null) fuseSmoke.Play(true);
    }

    private void OnDisable()
    {
        if (fuseSmoke != null) fuseSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void RefreshNow()
    {
        EnsureInitialized();
        if (shellRenderer != null) shellRenderer.sharedMaterial = GetShellMaterial();
        RefreshTeamColor();
        if (fuseSmoke != null && isActiveAndEnabled && !fuseSmoke.isPlaying) fuseSmoke.Play(true);
    }

    public void RefreshTeamColor(string materialType = null)
    {
        EnsureInitialized();
        TeamColor = string.IsNullOrEmpty(materialType)
            ? ModernTeamIdentity.ResolveBomb(gameObject, shellRenderer)
            : ModernTeamIdentity.FromMaterialType(materialType, TeamColor);

        Color metalTint = Color.Lerp(TeamColor, new Color(0.025f, 0.03f, 0.04f, 1f), 0.24f);
        shellProperties.SetColor("_Color", metalTint);
        shellProperties.SetColor("_EmissionColor", TeamColor * 0.12f);
        shellProperties.SetFloat("_Metallic", 0.72f);
        shellProperties.SetFloat("_Glossiness", 0.58f);
        if (shellRenderer != null) shellRenderer.SetPropertyBlock(shellProperties);

        Color bandColor = TeamColor;
        bandColor.a = 0.94f;
        teamBandProperties.SetColor("_Color", bandColor);
        teamBandProperties.SetColor("_EmissionColor", TeamColor * 0.75f);
        if (teamBandRenderer != null) teamBandRenderer.SetPropertyBlock(teamBandProperties);

        if (fuseLight != null) fuseLight.color = Color.Lerp(TeamColor, new Color(1f, 0.18f, 0.02f), 0.28f);
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        shellProperties = new MaterialPropertyBlock();
        teamBandProperties = new MaterialPropertyBlock();

        shellRenderer = GetComponent<MeshRenderer>();
        if (shellRenderer == null) shellRenderer = GetComponentInChildren<MeshRenderer>();
        TeamColor = ModernTeamIdentity.ResolveBomb(gameObject, shellRenderer);
        if (shellRenderer != null)
        {
            shellRenderer.sharedMaterial = GetShellMaterial();
            shellRenderer.shadowCastingMode = ShadowCastingMode.On;
            shellRenderer.receiveShadows = true;
        }

        Transform legacyFuse = transform.Find("Cylinder");
        if (legacyFuse != null)
        {
            Renderer legacyRenderer = legacyFuse.GetComponent<Renderer>();
            if (legacyRenderer != null) legacyRenderer.enabled = false;
        }

        GameObject root = new GameObject("ModernBombVisual");
        root.transform.SetParent(transform, false);
        visualRoot = root.transform;

        // The readable shell is deliberately a child visual. Enlarging the bomb's
        // root would also enlarge its collider and change gameplay.
        GameObject readableShell = CreatePrimitive("ReadableBombShell", PrimitiveType.Sphere,
            new Vector3(0f, 0.08f, 0f), Vector3.one * 1.18f,
            Quaternion.identity, GetShellMaterial());
        shellRenderer = readableShell.GetComponent<Renderer>();

        GameObject teamBand = CreatePrimitive("TeamColorBand", PrimitiveType.Cylinder,
            new Vector3(0f, 0.08f, 0f), new Vector3(0.68f, 0.045f, 0.68f),
            Quaternion.identity, GetTeamBandMaterial());
        teamBandRenderer = teamBand.GetComponent<Renderer>();
        CreatePrimitive("MetalCollar", PrimitiveType.Cylinder, new Vector3(0f, 0.48f, 0f),
            new Vector3(0.24f, 0.055f, 0.24f), Quaternion.identity, GetCollarMaterial());
        CreatePrimitive("Fuse", PrimitiveType.Cylinder, new Vector3(0.075f, 0.69f, 0f),
            new Vector3(0.045f, 0.16f, 0.045f), Quaternion.Euler(0f, 0f, -18f), GetFuseMaterial());
        GameObject emberObject = CreatePrimitive("FuseEmber", PrimitiveType.Sphere,
            new Vector3(0.135f, 0.87f, 0f), Vector3.one * 0.095f,
            Quaternion.identity, VisualMaterialFactory.Additive);
        ember = emberObject.transform;

        GameObject lightObject = new GameObject("FuseLight");
        lightObject.transform.SetParent(ember, false);
        fuseLight = lightObject.AddComponent<Light>();
        fuseLight.type = LightType.Point;
        fuseLight.color = new Color(1f, 0.28f, 0.035f);
        fuseLight.shadows = LightShadows.None;
        fuseLight.renderMode = LightRenderMode.ForcePixel;

        GameObject smokeObject = new GameObject("FuseSmoke");
        smokeObject.transform.SetParent(ember, false);
        fuseSmoke = smokeObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = fuseSmoke.main;
        main.playOnAwake = true;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 18;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.72f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.32f, 0.3f, 0.28f, 0.52f), new Color(0.09f, 0.085f, 0.08f, 0.18f));
        main.gravityModifier = -0.04f;

        ParticleSystem.EmissionModule emission = fuseSmoke.emission;
        emission.rateOverTime = 5f;
        ParticleSystem.ShapeModule shape = fuseSmoke.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9f;
        shape.radius = 0.015f;
        ParticleSystemRenderer smokeRenderer = smokeObject.GetComponent<ParticleSystemRenderer>();
        smokeRenderer.sharedMaterial = VisualMaterialFactory.Smoke;
        smokeRenderer.shadowCastingMode = ShadowCastingMode.Off;
        smokeRenderer.receiveShadows = false;
        RefreshTeamColor();
    }

    private GameObject CreatePrimitive(string objectName, PrimitiveType primitiveType,
        Vector3 position, Vector3 scale, Quaternion rotation, Material material)
    {
        GameObject created = GameObject.CreatePrimitive(primitiveType);
        created.name = objectName;
        created.transform.SetParent(visualRoot, false);
        created.transform.localPosition = position;
        created.transform.localRotation = rotation;
        created.transform.localScale = scale;
        Collider collider = created.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        Renderer renderer = created.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = primitiveType == PrimitiveType.Sphere
            ? ShadowCastingMode.Off : ShadowCastingMode.On;
        renderer.receiveShadows = primitiveType != PrimitiveType.Sphere;
        return created;
    }

    private static Material GetShellMaterial()
    {
        if (shellMaterial == null)
        {
            shellMaterial = VisualMaterialFactory.CreateStandard("Runtime Bomb Shell",
                new Color(0.035f, 0.045f, 0.055f), 0.82f, 0.62f);
        }
        return shellMaterial;
    }

    private static Material GetCollarMaterial()
    {
        if (collarMaterial == null)
        {
            collarMaterial = VisualMaterialFactory.CreateStandard("Runtime Bomb Collar",
                new Color(0.2f, 0.22f, 0.23f), 0.9f, 0.72f);
        }
        return collarMaterial;
    }

    private static Material GetFuseMaterial()
    {
        if (fuseMaterial == null)
        {
            fuseMaterial = VisualMaterialFactory.CreateStandard("Runtime Bomb Fuse",
                new Color(0.16f, 0.075f, 0.025f), 0f, 0.08f);
        }
        return fuseMaterial;
    }

    private static Material GetTeamBandMaterial()
    {
        if (teamBandMaterial == null)
        {
            teamBandMaterial = VisualMaterialFactory.CreateStandard("Runtime Bomb Team Band",
                Color.white, 0.18f, 0.52f);
            if (teamBandMaterial.HasProperty("_EmissionColor"))
                teamBandMaterial.EnableKeyword("_EMISSION");
        }
        return teamBandMaterial;
    }
}

public sealed class ModernCharacterVisual : MonoBehaviour
{
    private static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
    private Transform contactShadow;
    private Transform teamMarker;
    private MeshRenderer teamMarkerRenderer;
    private MaterialPropertyBlock teamMarkerProperties;
    private Transform teamAccent;
    private MeshRenderer teamAccentRenderer;
    private MaterialPropertyBlock teamAccentProperties;
    private Transform teamBeacon;
    private MeshRenderer teamBeaconRenderer;
    private MaterialPropertyBlock teamBeaconProperties;
    private Transform localFocusIndicator;
    private MeshRenderer localFocusRenderer;
    private MaterialPropertyBlock localFocusProperties;
    private bool localFocus;
    private bool initialized;

    public bool HasContactShadow => contactShadow != null;
    public bool HasTeamMarker => teamMarker != null;
    public bool HasTeamAccent => teamAccent != null;
    public bool HasTeamBeacon => teamBeacon != null;
    public bool HasLocalFocusIndicator => localFocusIndicator != null &&
        localFocusIndicator.gameObject.activeSelf;
    public Color TeamColor { get; private set; } = Color.white;

    private void Awake()
    {
        EnsureInitialized();
    }

    private IEnumerator Start()
    {
        yield return null;
        RefreshNow();
    }

    private void Update()
    {
        if (!localFocus || localFocusIndicator == null || teamMarker == null) return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
        teamMarker.localScale = Vector3.one * Mathf.Lerp(0.68f, 0.82f, pulse);
        localFocusIndicator.localScale = Vector3.one * Mathf.Lerp(0.86f, 1.08f, pulse);
        localFocusIndicator.localRotation = Quaternion.Euler(0f,
            45f + Time.unscaledTime * 70f, 0f);
    }

    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        teamMarkerProperties = new MaterialPropertyBlock();
        teamAccentProperties = new MaterialPropertyBlock();
        teamBeaconProperties = new MaterialPropertyBlock();
        localFocusProperties = new MaterialPropertyBlock();

        GameObject shadowObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shadowObject.name = "ModernContactShadow";
        shadowObject.transform.SetParent(transform, false);
        shadowObject.transform.localPosition = new Vector3(0f, 0.018f, 0f);
        shadowObject.transform.localScale = new Vector3(0.43f, 0.006f, 0.31f);
        Collider collider = shadowObject.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        MeshRenderer shadowRenderer = shadowObject.GetComponent<MeshRenderer>();
        shadowRenderer.sharedMaterial = VisualMaterialFactory.ContactShadow;
        shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        shadowRenderer.receiveShadows = false;
        contactShadow = shadowObject.transform;

        GameObject markerObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        markerObject.name = "ModernTeamMarker";
        markerObject.transform.SetParent(transform, false);
        markerObject.transform.localPosition = new Vector3(0f, 0.035f, 0f);
        markerObject.transform.localScale = new Vector3(0.54f, 0.008f, 0.54f);
        Collider markerCollider = markerObject.GetComponent<Collider>();
        if (markerCollider != null) markerCollider.enabled = false;
        teamMarkerRenderer = markerObject.GetComponent<MeshRenderer>();
        teamMarkerRenderer.sharedMaterial = VisualMaterialFactory.Additive;
        teamMarkerRenderer.shadowCastingMode = ShadowCastingMode.Off;
        teamMarkerRenderer.receiveShadows = false;
        teamMarker = markerObject.transform;

        GameObject accentObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        accentObject.name = "ModernTeamAccent";
        accentObject.transform.SetParent(transform, false);
        accentObject.transform.localPosition = new Vector3(0f, 0.72f, 0f);
        accentObject.transform.localScale = new Vector3(0.31f, 0.46f, 0.25f);
        Collider accentCollider = accentObject.GetComponent<Collider>();
        if (accentCollider != null) accentCollider.enabled = false;
        teamAccentRenderer = accentObject.GetComponent<MeshRenderer>();
        teamAccentRenderer.sharedMaterial = VisualMaterialFactory.Additive;
        teamAccentRenderer.shadowCastingMode = ShadowCastingMode.Off;
        teamAccentRenderer.receiveShadows = false;
        teamAccent = accentObject.transform;

        GameObject beaconObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        beaconObject.name = "ModernTeamBeacon";
        beaconObject.transform.SetParent(transform, false);
        beaconObject.transform.localPosition = new Vector3(0f, 1.58f, 0f);
        beaconObject.transform.localScale = Vector3.one * 0.18f;
        Collider beaconCollider = beaconObject.GetComponent<Collider>();
        if (beaconCollider != null) beaconCollider.enabled = false;
        teamBeaconRenderer = beaconObject.GetComponent<MeshRenderer>();
        teamBeaconRenderer.sharedMaterial = VisualMaterialFactory.Additive;
        teamBeaconRenderer.shadowCastingMode = ShadowCastingMode.Off;
        teamBeaconRenderer.receiveShadows = false;
        teamBeacon = beaconObject.transform;

        GameObject focusObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        focusObject.name = "ModernLocalPlayerArrow";
        focusObject.transform.SetParent(transform, false);
        focusObject.transform.localPosition = new Vector3(0f, 1.95f, 0f);
        focusObject.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        focusObject.transform.localScale = new Vector3(0.26f, 0.1f, 0.26f);
        Collider focusCollider = focusObject.GetComponent<Collider>();
        if (focusCollider != null) focusCollider.enabled = false;
        localFocusRenderer = focusObject.GetComponent<MeshRenderer>();
        localFocusRenderer.sharedMaterial = VisualMaterialFactory.Additive;
        localFocusRenderer.shadowCastingMode = ShadowCastingMode.Off;
        localFocusRenderer.receiveShadows = false;
        localFocusIndicator = focusObject.transform;
        focusObject.SetActive(false);
    }

    public void SetLocalFocus(bool enabled)
    {
        EnsureInitialized();
        localFocus = enabled;
        if (localFocusIndicator != null) localFocusIndicator.gameObject.SetActive(enabled);
        if (!enabled && teamMarker != null) teamMarker.localScale = Vector3.one * 0.54f;
        RefreshNow();
    }

    public void RefreshNow()
    {
        EnsureInitialized();
        TeamColor = ModernTeamIdentity.ResolvePlayer(gameObject);
        Color markerColor = TeamColor;
        markerColor.a = 0.94f;
        VisualMaterialFactory.SetParticleColor(teamMarkerProperties, markerColor);
        teamMarkerRenderer.SetPropertyBlock(teamMarkerProperties);
        Color accentColor = TeamColor;
        accentColor.a = 0.62f;
        VisualMaterialFactory.SetParticleColor(teamAccentProperties, accentColor);
        teamAccentRenderer.SetPropertyBlock(teamAccentProperties);
        Color beaconColor = Color.Lerp(TeamColor, Color.white, 0.08f);
        beaconColor.a = 0.96f;
        VisualMaterialFactory.SetParticleColor(teamBeaconProperties, beaconColor);
        teamBeaconRenderer.SetPropertyBlock(teamBeaconProperties);
        if (localFocusRenderer != null)
        {
            Color focusColor = Color.Lerp(TeamColor, Color.white, 0.55f);
            focusColor.a = 1f;
            VisualMaterialFactory.SetParticleColor(localFocusProperties, focusColor);
            localFocusRenderer.SetPropertyBlock(localFocusProperties);
        }
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || renderer.transform == contactShadow ||
                renderer.transform == teamMarker || renderer.transform == teamAccent ||
                renderer.transform == teamBeacon ||
                renderer is ParticleSystemRenderer ||
                !IsCharacterMesh(renderer.transform)) continue;

            Material[] source = renderer.sharedMaterials;
            Material[] modern = new Material[source.Length];
            bool identitySurface = renderer.transform.name == "Body";
            for (int i = 0; i < source.Length; i++)
            {
                modern[i] = GetModernCharacterMaterial(source[i], TeamColor, identitySurface);
            }
            renderer.sharedMaterials = modern;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
    }

    private bool IsCharacterMesh(Transform candidate)
    {
        Transform current = candidate;
        while (current != null && current != transform)
        {
            if (current.name == "Mesh") return true;
            current = current.parent;
        }
        return false;
    }

    private static Material GetModernCharacterMaterial(Material source, Color teamColor, bool identitySurface)
    {
        if (source == null)
        {
            return VisualMaterialFactory.CreateStandard("Runtime Character Fallback",
                identitySurface ? teamColor : new Color(0.75f, 0.75f, 0.75f), 0.02f, 0.28f);
        }

        Color32 teamKey = teamColor;
        string key = source.GetInstanceID() + ":" + identitySurface + ":" +
            teamKey.r + ":" + teamKey.g + ":" + teamKey.b;
        Material cached;
        if (materialCache.TryGetValue(key, out cached) && cached != null) return cached;

        Color color = identitySurface
            ? teamColor
            : (source.HasProperty("_Color") ? source.color : Color.white);
        cached = VisualMaterialFactory.CreateStandard("Modern " + source.name,
            color, 0.025f, 0.29f);
        if (source.HasProperty("_MainTex") && cached.HasProperty("_MainTex"))
        {
            cached.mainTexture = source.mainTexture;
            cached.mainTextureScale = source.mainTextureScale;
            cached.mainTextureOffset = source.mainTextureOffset;
        }
        if (source.HasProperty("_BumpMap") && cached.HasProperty("_BumpMap"))
        {
            cached.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
            cached.EnableKeyword("_NORMALMAP");
        }
        if (identitySurface && cached.HasProperty("_EmissionColor"))
        {
            cached.EnableKeyword("_EMISSION");
            cached.SetColor("_EmissionColor", teamColor * 0.22f);
        }
        materialCache[key] = cached;
        return cached;
    }
}

public sealed class ModernItemVisual : MonoBehaviour
{
    private Transform halo;
    private Transform beacon;
    private bool initialized;

    public bool HasReadableHalo => halo != null;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Update()
    {
        if (!initialized) return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f +
            transform.position.x * 0.4f + transform.position.z * 0.25f);
        halo.localScale = new Vector3(Mathf.Lerp(0.68f, 0.82f, pulse), 0.012f,
            Mathf.Lerp(0.68f, 0.82f, pulse));
        beacon.localPosition = new Vector3(0f, Mathf.Lerp(0.78f, 0.94f, pulse), 0f);
        beacon.localScale = Vector3.one * Mathf.Lerp(0.11f, 0.18f, pulse);
    }

    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        GameObject haloObject = CreateMarker("ModernItemHalo", PrimitiveType.Cylinder,
            new Vector3(0f, 0.035f, 0f), new Vector3(0.74f, 0.012f, 0.74f));
        halo = haloObject.transform;
        GameObject beaconObject = CreateMarker("ModernItemBeacon", PrimitiveType.Sphere,
            new Vector3(0f, 0.86f, 0f), Vector3.one * 0.15f);
        beacon = beaconObject.transform;
    }

    private GameObject CreateMarker(string markerName, PrimitiveType type,
        Vector3 position, Vector3 scale)
    {
        GameObject marker = GameObject.CreatePrimitive(type);
        marker.name = markerName;
        marker.transform.SetParent(transform, false);
        marker.transform.localPosition = position;
        marker.transform.localScale = scale;
        Collider markerCollider = marker.GetComponent<Collider>();
        if (markerCollider != null) markerCollider.enabled = false;
        Renderer renderer = marker.GetComponent<Renderer>();
        renderer.sharedMaterial = VisualMaterialFactory.Additive;
        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        VisualMaterialFactory.SetParticleColor(properties,
            new Color(0.18f, 0.92f, 1f, type == PrimitiveType.Cylinder ? 0.58f : 0.92f));
        renderer.SetPropertyBlock(properties);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return marker;
    }
}

public sealed class ModernExplosionBody : MonoBehaviour
{
    public const float VisibleLifetimeSeconds = Explosion_Base.ActiveDurationSeconds;
    public const float MinimumLiveFlameAlpha = 0.30f;

    private Transform fireShell;
    private Transform hotCore;
    private MeshRenderer fireRenderer;
    private MeshRenderer hotRenderer;
    private Renderer sourceRenderer;
    private MaterialPropertyBlock fireProperties;
    private MaterialPropertyBlock hotProperties;
    private float elapsed;
    private bool initialized;

    public bool IsPlaying { get; private set; }
    public bool ReplacedLegacyRenderer => sourceRenderer == null || !sourceRenderer.enabled;
    public Color TeamColor { get; private set; }

    private void Awake()
    {
        EnsureInitialized();
        TeamColor = ModernTeamIdentity.ResolveExplosion(gameObject, sourceRenderer);
    }

    private void Update()
    {
        Advance(Time.deltaTime);
    }

    private void OnDisable()
    {
        Stop();
    }

    public void Stop()
    {
        IsPlaying = false;
        enabled = false;
        if (fireRenderer != null) fireRenderer.enabled = false;
        if (hotRenderer != null) hotRenderer.enabled = false;
    }

    public void Play()
    {
        EnsureInitialized();
        TeamColor = ModernTeamIdentity.ResolveExplosion(gameObject, sourceRenderer);
        ModernGroundInlayVisual inlay = GetComponent<ModernGroundInlayVisual>();
        if (inlay != null) inlay.Hide();
        KeepLegacyRendererHidden();
        elapsed = 0f;
        IsPlaying = true;
        enabled = true;
        fireRenderer.enabled = true;
        hotRenderer.enabled = true;
        fireShell.localScale = new Vector3(0.34f, 0.18f, 0.34f);
        hotCore.localScale = Vector3.one * 0.18f;
        Advance(0f);
    }

    public void Advance(float deltaTime)
    {
        if (!IsPlaying) return;
        elapsed += Mathf.Max(0f, deltaTime);
        float normalized = Mathf.Clamp01(elapsed / VisibleLifetimeSeconds);
        float attack = Mathf.Clamp01(normalized / 0.16f);
        float fade = 1f - Mathf.SmoothStep(0.48f, 1f, normalized);
        float flicker = 0.88f + Mathf.Sin(elapsed * 41f) * 0.08f;

        fireShell.localScale = new Vector3(
            Mathf.Lerp(0.34f, 0.9f, attack) * flicker,
            Mathf.Lerp(0.18f, 0.72f, attack) * (0.9f + normalized * 0.25f),
            Mathf.Lerp(0.34f, 0.9f, attack) * flicker);
        hotCore.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.54f, attack) * fade;

        Color outerColor = Color.Lerp(TeamColor, Color.white, Mathf.Lerp(0.24f, 0.04f, normalized));
        outerColor.a = Mathf.Lerp(MinimumLiveFlameAlpha, 0.96f, fade);
        Color coreColor = Color.Lerp(Color.white, TeamColor, 0.2f);
        coreColor.a = fade;
        VisualMaterialFactory.SetParticleColor(fireProperties, outerColor);
        VisualMaterialFactory.SetParticleColor(hotProperties, coreColor);
        fireRenderer.SetPropertyBlock(fireProperties);
        hotRenderer.SetPropertyBlock(hotProperties);
        // The gameplay transition or pool return stops the live flame.
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        fireProperties = new MaterialPropertyBlock();
        hotProperties = new MaterialPropertyBlock();

        sourceRenderer = GetComponent<Renderer>();
        TeamColor = ModernTeamIdentity.ResolveExplosion(gameObject, sourceRenderer);
        KeepLegacyRendererHidden();

        GameObject root = new GameObject("ModernExplosionBody");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0f, 0.14f, 0f);

        GameObject fireObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        fireObject.name = "FireShell";
        fireObject.transform.SetParent(root.transform, false);
        DisableCollider(fireObject);
        fireShell = fireObject.transform;
        fireRenderer = fireObject.GetComponent<MeshRenderer>();
        fireRenderer.sharedMaterial = VisualMaterialFactory.Additive;
        fireRenderer.shadowCastingMode = ShadowCastingMode.Off;
        fireRenderer.receiveShadows = false;

        GameObject hotObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        hotObject.name = "HotCore";
        hotObject.transform.SetParent(root.transform, false);
        hotObject.transform.localPosition = Vector3.up * 0.06f;
        DisableCollider(hotObject);
        hotCore = hotObject.transform;
        hotRenderer = hotObject.GetComponent<MeshRenderer>();
        hotRenderer.sharedMaterial = VisualMaterialFactory.Additive;
        hotRenderer.shadowCastingMode = ShadowCastingMode.Off;
        hotRenderer.receiveShadows = false;
    }

    private static void DisableCollider(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
    }

    private void KeepLegacyRendererHidden()
    {
        if (sourceRenderer == null) return;
        sourceRenderer.enabled = false;
        sourceRenderer.forceRenderingOff = true;
        sourceRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }
}

public sealed class ExplosionEffects
{
    public const int MaximumImpactEffects = 5;
    public const int MaximumDetailedAfterglows = 12;
    private const float ImpactSpacing = 2.5f;

    private readonly Transform parent;
    private readonly Dictionary<Vector3, ModernBlastAfterglow> activeAfterglows =
        new Dictionary<Vector3, ModernBlastAfterglow>();
    private readonly Stack<ModernBlastAfterglow> simpleAfterglows = new Stack<ModernBlastAfterglow>();
    private readonly Stack<ModernBlastAfterglow> detailedAfterglows = new Stack<ModernBlastAfterglow>();
    private readonly List<ExplosionImpactFeedback> impacts =
        new List<ExplosionImpactFeedback>(MaximumImpactEffects);
    private int activeDetailedAfterglows;

    public ExplosionEffects(Transform parent)
    {
        this.parent = parent;
    }

    public void Play(Vector3 cell, Color teamColor)
    {
        if (!activeAfterglows.TryGetValue(cell, out ModernBlastAfterglow afterglow))
        {
            bool detailed = activeDetailedAfterglows < MaximumDetailedAfterglows;
            Stack<ModernBlastAfterglow> available = detailed ? detailedAfterglows : simpleAfterglows;
            afterglow = available.Count > 0 ? available.Pop() : ModernBlastAfterglow.Create(this, detailed);
            afterglow.transform.SetParent(parent, true);
            afterglow.gameObject.SetActive(true);
            activeAfterglows.Add(cell, afterglow);
            if (detailed) activeDetailedAfterglows++;
        }
        afterglow.Play(cell, teamColor);

        ExplosionImpactFeedback freeImpact = null;
        foreach (ExplosionImpactFeedback impact in impacts)
        {
            if (!impact.IsPlaying)
            {
                freeImpact = impact;
                continue;
            }
            if ((impact.LastWorldPosition - cell).sqrMagnitude < ImpactSpacing * ImpactSpacing)
                return;
        }
        if (freeImpact == null)
        {
            if (impacts.Count >= MaximumImpactEffects) return;
            GameObject impactObject = new GameObject("ExplosionImpact");
            impactObject.transform.SetParent(parent, false);
            freeImpact = impactObject.AddComponent<ExplosionImpactFeedback>();
            impacts.Add(freeImpact);
        }
        freeImpact.transform.position = cell;
        freeImpact.Play(cell, teamColor);
    }

    internal void Recycle(ModernBlastAfterglow afterglow)
    {
        activeAfterglows.Remove(afterglow.Cell);
        afterglow.gameObject.SetActive(false);
        if (afterglow.HasDetail)
        {
            activeDetailedAfterglows--;
            detailedAfterglows.Push(afterglow);
        }
        else
        {
            simpleAfterglows.Push(afterglow);
        }
    }
}

public sealed class ModernBlastAfterglow : MonoBehaviour
{
    public const float LifetimeSeconds = 2.2f;
    public const float StrongHoldSeconds = 0.35f;

    private Transform colorShell;
    private Transform colorRing;
    private Transform smokePlume;
    private MeshRenderer shellRenderer;
    private MeshRenderer ringRenderer;
    private MeshRenderer smokeRenderer;
    private MaterialPropertyBlock shellProperties;
    private MaterialPropertyBlock ringProperties;
    private MaterialPropertyBlock smokeProperties;
    private float elapsed;
    private ExplosionEffects pool;

    public Vector3 Cell { get; private set; }
    public bool HasDetail => shellRenderer != null;

    public Color TeamColor { get; private set; }
    public bool IsVisible { get; private set; }

    public static ModernBlastAfterglow Spawn(Vector3 worldPosition, Color teamColor)
    {
        ModernBlastAfterglow afterglow = Create(null, true);
        afterglow.Play(worldPosition, teamColor);
        return afterglow;
    }

    internal static ModernBlastAfterglow Create(ExplosionEffects pool, bool detailed)
    {
        GameObject afterglowObject = new GameObject("ModernBlastAfterglow");
        ModernBlastAfterglow afterglow = afterglowObject.AddComponent<ModernBlastAfterglow>();
        afterglow.pool = pool;
        afterglow.Initialize(detailed);
        return afterglow;
    }

    internal void Play(Vector3 worldPosition, Color teamColor)
    {
        Cell = worldPosition;
        TeamColor = teamColor;
        transform.position = worldPosition + Vector3.up * 0.04f;
        elapsed = 0f;
        IsVisible = true;
        ringRenderer.enabled = true;
        if (HasDetail)
        {
            shellRenderer.enabled = true;
            smokeRenderer.enabled = true;
        }
        Advance(0f);
    }

    public void Advance(float deltaTime)
    {
        if (!IsVisible) return;
        elapsed += Mathf.Max(0f, deltaTime);
        float normalized = Mathf.Clamp01(elapsed / LifetimeSeconds);
        float expansion = Mathf.SmoothStep(0f, 1f, normalized);
        float fadeStart = StrongHoldSeconds / LifetimeSeconds;
        float fade = 1f - Mathf.SmoothStep(fadeStart, 1f, normalized);

        colorRing.localScale = new Vector3(
            Mathf.Lerp(0.42f, 1.24f, expansion),
            0.024f,
            Mathf.Lerp(0.42f, 1.24f, expansion));
        Color ringColor = Color.Lerp(TeamColor, Color.white, 0.08f);
        ringColor.a = fade * 0.64f;
        VisualMaterialFactory.SetParticleColor(ringProperties, ringColor);
        ringRenderer.SetPropertyBlock(ringProperties);

        if (HasDetail)
        {
            colorShell.localScale = new Vector3(
                Mathf.Lerp(0.38f, 1.02f, expansion),
                Mathf.Lerp(0.22f, 0.46f, expansion),
                Mathf.Lerp(0.38f, 1.02f, expansion));
            smokePlume.localPosition = Vector3.up * Mathf.Lerp(0.18f, 0.58f, expansion);
            smokePlume.localScale = Vector3.one * Mathf.Lerp(0.24f, 0.86f, expansion);

            Color shellColor = TeamColor;
            shellColor.a = fade * 0.38f;
            Color smokeColor = Color.Lerp(new Color(0.12f, 0.12f, 0.12f, 1f),
                TeamColor, 0.18f);
            smokeColor.a = fade * 0.34f;
            VisualMaterialFactory.SetParticleColor(shellProperties, shellColor);
            VisualMaterialFactory.SetParticleColor(smokeProperties, smokeColor);
            shellRenderer.SetPropertyBlock(shellProperties);
            smokeRenderer.SetPropertyBlock(smokeProperties);
        }

        if (normalized < 1f) return;
        IsVisible = false;
        ringRenderer.enabled = false;
        if (HasDetail)
        {
            shellRenderer.enabled = false;
            smokeRenderer.enabled = false;
        }
        if (pool != null) pool.Recycle(this);
        else if (Application.isPlaying) Destroy(gameObject);
    }

    private void Update()
    {
        Advance(Time.unscaledDeltaTime);
    }

    private void Initialize(bool detailed)
    {
        ringProperties = new MaterialPropertyBlock();
        ringRenderer = CreateLayer("ColorRing", PrimitiveType.Cylinder, 0.025f);
        colorRing = ringRenderer.transform;

        if (!detailed) return;
        shellProperties = new MaterialPropertyBlock();
        smokeProperties = new MaterialPropertyBlock();
        shellRenderer = CreateLayer("ColorShell", PrimitiveType.Sphere, 0.16f);
        colorShell = shellRenderer.transform;
        smokeRenderer = CreateLayer("SmokePlume", PrimitiveType.Sphere, 0.18f);
        smokePlume = smokeRenderer.transform;
    }

    private MeshRenderer CreateLayer(string layerName, PrimitiveType type, float height)
    {
        GameObject layer = GameObject.CreatePrimitive(type);
        layer.name = layerName;
        layer.transform.SetParent(transform, false);
        layer.transform.localPosition = Vector3.up * height;
        DisableCollider(layer);
        MeshRenderer renderer = layer.GetComponent<MeshRenderer>();
        ConfigureRenderer(renderer);
        return renderer;
    }

    private static void ConfigureRenderer(MeshRenderer target)
    {
        target.sharedMaterial = VisualMaterialFactory.TeamColorTransparent;
        target.shadowCastingMode = ShadowCastingMode.Off;
        target.receiveShadows = false;
    }

    private static void DisableCollider(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
    }
}

public sealed class ModernGroundInlayVisual : MonoBehaviour
{
    public const float ReadableAlpha = 0.68f;

    private static readonly Dictionary<string, Material> materialCache =
        new Dictionary<string, Material>();

    private Renderer sourceRenderer;
    private MeshRenderer inlayRenderer;
    private bool initialized;

    public bool IsVisible => inlayRenderer != null && inlayRenderer.enabled;

    private void OnDisable()
    {
        if (inlayRenderer != null) inlayRenderer.enabled = false;
    }

    public void Show()
    {
        EnsureInitialized();
        KeepSourceRendererHidden();
        Material sourceMaterial = sourceRenderer.sharedMaterial;
        inlayRenderer.sharedMaterial = GetInlayMaterial(sourceMaterial);
        inlayRenderer.enabled = true;
    }

    public void Hide()
    {
        if (inlayRenderer != null) inlayRenderer.enabled = false;
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        sourceRenderer = GetComponent<Renderer>();
        GameObject inlayObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        inlayObject.name = "ModernGroundInlay";
        inlayObject.transform.SetParent(transform, false);
        inlayObject.transform.localPosition = new Vector3(0f, 0.47f, 0f);
        inlayObject.transform.localScale = new Vector3(0.92f, 0.018f, 0.92f);
        Collider collider = inlayObject.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        inlayRenderer = inlayObject.GetComponent<MeshRenderer>();
        inlayRenderer.shadowCastingMode = ShadowCastingMode.Off;
        inlayRenderer.receiveShadows = false;
        inlayRenderer.enabled = false;
    }

    private void KeepSourceRendererHidden()
    {
        if (sourceRenderer == null) return;
        sourceRenderer.enabled = false;
        sourceRenderer.forceRenderingOff = true;
        sourceRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    private static Material GetInlayMaterial(Material source)
    {
        Color color = Color.Lerp(GetSourceColor(source), Color.white, 0.06f);
        string sourceName = source == null ? "Fallback" : source.name.Replace(" (Instance)", "");
        string key = sourceName + color.ToString();
        Material cached;
        if (materialCache.TryGetValue(key, out cached) && cached != null) return cached;

        cached = VisualMaterialFactory.CreateStandard("Modern Inlay " + sourceName,
            new Color(color.r, color.g, color.b, ReadableAlpha), 0.04f, 0.38f);
        cached.SetOverrideTag("RenderType", "Transparent");
        if (cached.HasProperty("_Mode")) cached.SetFloat("_Mode", 3f);
        if (cached.HasProperty("_SrcBlend"))
            cached.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (cached.HasProperty("_DstBlend"))
            cached.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (cached.HasProperty("_ZWrite")) cached.SetInt("_ZWrite", 0);
        cached.DisableKeyword("_ALPHATEST_ON");
        cached.EnableKeyword("_ALPHABLEND_ON");
        cached.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        cached.renderQueue = (int)RenderQueue.Transparent;
        if (cached.HasProperty("_EmissionColor"))
        {
            cached.EnableKeyword("_EMISSION");
            cached.SetColor("_EmissionColor", color * 0.18f);
        }
        materialCache[key] = cached;
        return cached;
    }

    private static Color GetSourceColor(Material source)
    {
        if (source != null && source.HasProperty("_Color"))
        {
            Color color = source.color;
            color.a = 1f;
            return color;
        }
        return new Color(0.14f, 0.72f, 1f, 1f);
    }
}
