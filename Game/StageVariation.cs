using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum StageGimmick
{
    Classic,
    CrateRush,
    ConveyorCross,
    RingFlow,
    ChaosGrid
}

public sealed class StageVariationProfile
{
    public int Stage { get; }
    public string DisplayName { get; }
    public StageGimmick Gimmick { get; }
    public int BrokenBlockRandomRange { get; }
    public float ConveyorSpeed { get; }
    public Color AccentColor { get; }

    public StageVariationProfile(int stage, string displayName, StageGimmick gimmick,
        int brokenBlockRandomRange, float conveyorSpeed, Color accentColor)
    {
        Stage = stage;
        DisplayName = displayName;
        Gimmick = gimmick;
        BrokenBlockRandomRange = brokenBlockRandomRange;
        ConveyorSpeed = conveyorSpeed;
        AccentColor = accentColor;
    }
}

public struct StageConveyorSpec
{
    public Vector3 Position { get; }
    public Library_Base.Direction Direction { get; }

    public StageConveyorSpec(int x, int z, Library_Base.Direction direction)
    {
        // Ground tiles are unit cubes centered at y = 0.
        Position = new Vector3(x, 0.5f, z);
        Direction = direction;
    }
}

public static class StageVariationRules
{
    public const int SafeInset = 4;

    public static StageVariationProfile GetProfile(int stage)
    {
        int normalized = Mathf.Clamp(stage, 1, 5);
        switch (normalized)
        {
            case 2:
                return new StageVariationProfile(2, "CRATE RUSH", StageGimmick.CrateRush,
                    3, 0f, new Color(1f, 0.58f, 0.12f, 1f));
            case 3:
                return new StageVariationProfile(3, "CONVEYOR CROSS", StageGimmick.ConveyorCross,
                    6, 1.35f, new Color(0.05f, 0.78f, 1f, 1f));
            case 4:
                return new StageVariationProfile(4, "RING FLOW", StageGimmick.RingFlow,
                    4, 1.65f, new Color(0.72f, 0.25f, 1f, 1f));
            case 5:
                return new StageVariationProfile(5, "CHAOS GRID", StageGimmick.ChaosGrid,
                    3, 2f, new Color(1f, 0.18f, 0.34f, 1f));
            default:
                return new StageVariationProfile(1, "CLASSIC", StageGimmick.Classic,
                    5, 0f, new Color(0.2f, 0.84f, 0.42f, 1f));
        }
    }

    public static List<StageConveyorSpec> GetConveyors(
        StageVariationProfile profile, int xMax, int zMax)
    {
        List<StageConveyorSpec> result = new List<StageConveyorSpec>();
        if (profile == null || xMax <= SafeInset * 2 || zMax <= SafeInset * 2)
            return result;

        HashSet<int> occupied = new HashSet<int>();
        int centerX = xMax / 2;
        int centerZ = zMax / 2;
        int maxX = xMax - SafeInset - 1;
        int maxZ = zMax - SafeInset - 1;

        if (profile.Gimmick == StageGimmick.ConveyorCross)
        {
            for (int x = SafeInset; x <= maxX; x++)
                Add(result, occupied, x, centerZ, Library_Base.Direction.Right);
            for (int z = SafeInset; z <= maxZ; z++)
                Add(result, occupied, centerX, z, Library_Base.Direction.Up);
        }
        else if (profile.Gimmick == StageGimmick.RingFlow)
        {
            for (int x = SafeInset; x <= maxX; x++)
            {
                Add(result, occupied, x, SafeInset, x == maxX
                    ? Library_Base.Direction.Up : Library_Base.Direction.Right);
                Add(result, occupied, x, maxZ, x == SafeInset
                    ? Library_Base.Direction.Down : Library_Base.Direction.Left);
            }
            for (int z = SafeInset + 1; z < maxZ; z++)
            {
                Add(result, occupied, maxX, z, Library_Base.Direction.Up);
                Add(result, occupied, SafeInset, z, Library_Base.Direction.Down);
            }
        }
        else if (profile.Gimmick == StageGimmick.ChaosGrid)
        {
            for (int x = SafeInset; x <= maxX; x += 3)
            {
                int offset = ((x - SafeInset) / 3) % 2;
                for (int z = SafeInset + offset; z <= maxZ; z += 4)
                {
                    Library_Base.Direction direction = ((x + z) / 2) % 2 == 0
                        ? Library_Base.Direction.Right
                        : Library_Base.Direction.Up;
                    Add(result, occupied, x, z, direction);
                    if (direction == Library_Base.Direction.Right && x < maxX)
                        Add(result, occupied, x + 1, z, direction);
                    else if (direction == Library_Base.Direction.Up && z < maxZ)
                        Add(result, occupied, x, z + 1, direction);
                }
            }
        }

        return result;
    }

    public static bool IsOutsideSpawnSafetyZone(Vector3 position, int xMax, int zMax)
    {
        return position.x >= SafeInset && position.z >= SafeInset &&
            position.x < xMax - SafeInset && position.z < zMax - SafeInset;
    }

    public static string DescribeLocalStage(StageGimmick gimmick)
    {
        switch (gimmick)
        {
            case StageGimmick.CrateRush: return "MOVING BLOCKS";
            case StageGimmick.ConveyorCross: return "CROSSING CONVEYORS";
            case StageGimmick.RingFlow: return "PERIMETER CONVEYOR LOOP";
            case StageGimmick.ChaosGrid: return "ALTERNATING CONVEYOR LANES";
            default: return "STANDARD ARENA";
        }
    }

    private static void Add(List<StageConveyorSpec> result, HashSet<int> occupied,
        int x, int z, Library_Base.Direction direction)
    {
        int key = x * 10000 + z;
        if (!occupied.Add(key)) return;
        result.Add(new StageConveyorSpec(x, z, direction));
    }
}

[DisallowMultipleComponent]
public sealed class StageVariationDirector : MonoBehaviour
{
    private static readonly Dictionary<string, Material> materialCache =
        new Dictionary<string, Material>();
    private readonly HashSet<Vector2Int> crateFreeCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> slidingRailCells = new HashSet<Vector2Int>();
    private readonly List<StageSlidingBlock> slidingBlocks = new List<StageSlidingBlock>();

    public StageVariationProfile ActiveProfile { get; private set; }
    public int ConveyorCount { get; private set; }
    public int SlidingBlockCount => slidingBlocks.Count;
    public Vector3? LocalSpawn { get; private set; }

    public void Apply(StageVariationProfile profile, int xMax, int zMax,
        bool localBattle = false)
    {
        ActiveProfile = profile ?? StageVariationRules.GetProfile(1);
        List<StageConveyorSpec> conveyors = StageVariationRules.GetConveyors(
            ActiveProfile, xMax, zMax);
        foreach (StageConveyorSpec conveyor in conveyors)
        {
            CreateConveyor(conveyor, ActiveProfile);
            crateFreeCells.Add(ToGridCell(conveyor.Position));
        }
        ConveyorCount = conveyors.Count;

        if (localBattle && xMax >= 16 && zMax >= 16 && ActiveProfile.Stage > 1)
            PrepareLocalGimmicks(xMax / 2, zMax / 2);

        Color ambient = Color.Lerp(new Color(0.42f, 0.5f, 0.61f),
            ActiveProfile.AccentColor, 0.12f);
        RenderSettings.ambientSkyColor = ambient;
    }

    public bool ReservesCrateCell(int x, int z) => crateFreeCells.Contains(new Vector2Int(x, z));

    public void ReserveSpawnExit(Vector3 position, int width, int depth)
    {
        Vector2Int cell = ToGridCell(position);
        int inwardX = cell.x < width * 0.5f ? 1 : -1;
        int inwardZ = cell.y < depth * 0.5f ? 1 : -1;
        crateFreeCells.Add(cell);
        crateFreeCells.Add(cell + new Vector2Int(inwardX, 0));
        crateFreeCells.Add(cell + new Vector2Int(0, inwardZ));
    }

    public bool IsSlidingRailCell(Vector3 position) => slidingRailCells.Contains(ToGridCell(position));

    public bool SlidingBlockOccupies(Vector3 cell)
    {
        foreach (StageSlidingBlock block in slidingBlocks)
            if (block != null && block.BlocksCell(cell)) return true;
        return false;
    }

    public void StartSlidingBlocks()
    {
        foreach (StageSlidingBlock block in slidingBlocks)
            block.enabled = true;
    }

    private void PrepareLocalGimmicks(int centerX, int centerZ)
    {
        int spawnX = centerX;
        int spawnZ = centerZ;
        if (ActiveProfile.Gimmick == StageGimmick.CrateRush)
        {
            CreateSlidingRail(new Vector2Int(centerX - 3, centerZ + 2),
                new Vector2Int(centerX + 3, centerZ + 2));
            CreateSlidingRail(new Vector2Int(centerX + 3, centerZ - 2),
                new Vector2Int(centerX - 3, centerZ - 2));
            CreateSlidingRail(new Vector2Int(centerX + 5, centerZ - 2),
                new Vector2Int(centerX + 5, centerZ + 2));
        }
        else if (ActiveProfile.Gimmick == StageGimmick.ConveyorCross)
        {
            spawnX -= 2;
            spawnZ -= 2;
        }
        else if (ActiveProfile.Gimmick == StageGimmick.RingFlow)
        {
            spawnZ = StageVariationRules.SafeInset + 2;
        }

        LocalSpawn = new Vector3(spawnX, 0.5f, spawnZ);
        for (int x = spawnX - 1; x <= spawnX + 1; x++)
        for (int z = spawnZ - 1; z <= spawnZ + 1; z++)
            crateFreeCells.Add(new Vector2Int(x, z));
    }

    private void CreateSlidingRail(Vector2Int start, Vector2Int end)
    {
        Vector2Int delta = end - start;
        int count = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
        Vector2Int step = new Vector2Int(delta.x / count, delta.y / count);
        for (int i = 0; i <= count; i++)
        {
            Vector2Int cell = start + step * i;
            crateFreeCells.Add(cell);
            slidingRailCells.Add(cell);
        }

        Vector3 from = new Vector3(start.x, 0.92f, start.y);
        Vector3 to = new Vector3(end.x, 0.92f, end.y);
        GameObject rail = new GameObject("AmberSlidingRail");
        rail.transform.SetParent(transform, false);
        rail.transform.position = (from + to) * 0.5f;
        rail.transform.rotation = Quaternion.LookRotation(to - from, Vector3.up);
        Material railMaterial = GetMaterial(ActiveProfile.AccentColor, false);
        Material stripeMaterial = GetMaterial(ActiveProfile.AccentColor, true);
        for (int side = -1; side <= 1; side += 2)
            CreatePiece(rail.transform, "Rail", new Vector3(side * 0.33f, -0.405f, 0f),
                new Vector3(0.09f, 0.02f, count + 0.8f), railMaterial);
        for (int i = 0; i <= count; i++)
            CreatePiece(rail.transform, "Sleeper", new Vector3(0f, -0.407f, i - count * 0.5f),
                new Vector3(0.69f, 0.015f, 0.095f), railMaterial);

        GameObject shuttle = new GameObject("StageSlidingBlock");
        shuttle.transform.SetParent(transform, false);
        StageSlidingBlock block = shuttle.AddComponent<StageSlidingBlock>();
        block.Configure(from, to);
        CreatePiece(shuttle.transform, "AmberBlock", Vector3.zero,
            Vector3.one * 0.84f, railMaterial);
        for (int side = -1; side <= 1; side += 2)
            CreatePiece(shuttle.transform, "BrightStripe", new Vector3(side * 0.24f, 0.433f, 0f),
                new Vector3(0.13f, 0.045f, 0.73f), stripeMaterial);
        slidingBlocks.Add(block);
    }

    private static Vector2Int ToGridCell(Vector3 position)
    {
        return new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
    }

    private void CreateConveyor(StageConveyorSpec spec, StageVariationProfile profile)
    {
        GameObject tile = new GameObject();
        tile.name = "StageConveyor_" + Mathf.RoundToInt(spec.Position.x) + "_" +
            Mathf.RoundToInt(spec.Position.z);
        tile.transform.SetParent(transform, false);
        tile.transform.position = spec.Position;

        BoxCollider collider = tile.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0.55f, 0f);
        collider.size = new Vector3(0.9f, 1.1f, 0.9f);
        ObjMove mover = tile.AddComponent<ObjMove>();
        mover.moveSpeed = profile.ConveyorSpeed;
        mover.SetMoveDirection(GetDirectionVector(spec.Direction));

        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = "ConveyorPlate";
        plate.transform.SetParent(tile.transform, false);
        plate.transform.localPosition = new Vector3(0f, 0.01f, 0f);
        plate.transform.localScale = new Vector3(0.9f, 0.018f, 0.9f);
        Collider plateCollider = plate.GetComponent<Collider>();
        plateCollider.enabled = false;
        if (Application.isPlaying) Destroy(plateCollider); else DestroyImmediate(plateCollider);
        MeshRenderer renderer = plate.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = GetMaterial(profile.AccentColor, false);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        CreateArrow(tile.transform, spec.Direction, profile.AccentColor);
    }

    private static void CreateArrow(Transform parent, Library_Base.Direction direction,
        Color accent)
    {
        GameObject arrow = new GameObject("DirectionArrow");
        arrow.transform.SetParent(parent, false);
        arrow.transform.localPosition = new Vector3(0f, 0.038f, 0f);
        arrow.transform.localRotation = Quaternion.Euler(0f, GetYaw(direction), 0f);

        CreateArrowPiece(arrow.transform, "Shaft", new Vector3(0.035f, 0f, 0f),
            new Vector3(0.62f, 0.025f, 0.12f), 0f, accent);
        CreateArrowPiece(arrow.transform, "HeadA", new Vector3(0.25f, 0f, 0.12f),
            new Vector3(0.34f, 0.025f, 0.11f), 43f, accent);
        CreateArrowPiece(arrow.transform, "HeadB", new Vector3(0.25f, 0f, -0.12f),
            new Vector3(0.34f, 0.025f, 0.11f), -43f, accent);
    }

    private static void CreateArrowPiece(Transform parent, string name, Vector3 position,
        Vector3 scale, float yaw, Color accent)
    {
        Transform piece = CreatePiece(parent, name, position, scale,
            GetMaterial(Color.Lerp(accent, Color.white, 0.72f), true));
        piece.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private static Transform CreatePiece(Transform parent, string name, Vector3 position,
        Vector3 scale, Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = name;
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localScale = scale;
        Collider collider = piece.GetComponent<Collider>();
        collider.enabled = false;
        if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
        MeshRenderer renderer = piece.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return piece.transform;
    }

    private static float GetYaw(Library_Base.Direction direction)
    {
        switch (direction)
        {
            case Library_Base.Direction.Up: return -90f;
            case Library_Base.Direction.Down: return 90f;
            case Library_Base.Direction.Left: return 180f;
            default: return 0f;
        }
    }

    private static Vector3 GetDirectionVector(Library_Base.Direction direction)
    {
        switch (direction)
        {
            case Library_Base.Direction.Up: return Vector3.forward;
            case Library_Base.Direction.Down: return Vector3.back;
            case Library_Base.Direction.Left: return Vector3.left;
            default: return Vector3.right;
        }
    }

    private static Material GetMaterial(Color color, bool bright)
    {
        Color32 keyColor = color;
        string key = keyColor.r + ":" + keyColor.g + ":" + keyColor.b + ":" + bright;
        Material material;
        if (materialCache.TryGetValue(key, out material) && material != null) return material;
        material = VisualMaterialFactory.CreateStandard("Stage Gimmick " + key,
            color, bright ? 0.08f : 0.28f, bright ? 0.68f : 0.42f);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * (bright ? 0.65f : 0.24f));
        }
        materialCache[key] = material;
        return material;
    }
}
