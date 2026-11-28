using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class ModernVisualStyleTests
{
    [Test]
    public void DestructibleBlockGetsBeveledGeometryAndCrateTrim()
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = "ModernBlockTest";
        BoxCollider gameplayCollider = block.GetComponent<BoxCollider>();

        ModernVisualStyle.ApplyBlock(block, ModernBlockKind.Destructible);

        Assert.That(block.GetComponent<MeshFilter>().sharedMesh.name,
            Is.EqualTo("Runtime Beveled Cube"));
        Assert.That(block.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(24));
        Assert.That(block.transform.Find("ModernCrateTrim"), Is.Not.Null);
        Assert.That(gameplayCollider.enabled, Is.True,
            "Visual styling must not disable the gameplay collider.");

        Object.DestroyImmediate(block);
    }

    [Test]
    public void BombGetsMetalFuseLightAndSmokeWithoutExtraGameplayColliders()
    {
        GameObject bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bomb.name = "ModernBombTest";

        ModernBombVisual visual = ModernVisualStyle.ApplyBomb(bomb);

        Assert.That(visual.HasFuseLight, Is.True);
        Assert.That(visual.HasFuseSmoke, Is.True);
        Assert.That(bomb.transform.Find("ModernBombVisual/FuseEmber"), Is.Not.Null);
        Assert.That(bomb.GetComponentsInChildren<Collider>(true).Count(collider => collider.enabled),
            Is.EqualTo(1), "Only the original gameplay collider may remain enabled.");

        Object.DestroyImmediate(bomb);
    }

    [Test]
    public void CharacterGetsLitMaterialsAndAContactShadow()
    {
        GameObject character = new GameObject("ModernCharacterTest");
        GameObject meshRoot = new GameObject("Mesh");
        meshRoot.transform.SetParent(character.transform, false);
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(meshRoot.transform, false);

        ModernCharacterVisual visual = ModernVisualStyle.ApplyPlayer(character);
        visual.RefreshNow();

        Assert.That(visual.HasContactShadow, Is.True);
        Assert.That(character.transform.Find("ModernContactShadow"), Is.Not.Null);
        Assert.That(body.GetComponent<Renderer>().sharedMaterial.shader.name,
            Does.Contain("Standard").Or.Contain("Diffuse"));

        Object.DestroyImmediate(character);
    }

    [Test]
    public void ExplosionReplacesTheLegacyCubeWithAnimatedFire()
    {
        GameObject explosion = GameObject.CreatePrimitive(PrimitiveType.Cube);
        explosion.name = "ModernExplosionTest";
        Renderer legacyRenderer = explosion.GetComponent<Renderer>();

        ModernExplosionBody body = ModernVisualStyle.ApplyExplosion(explosion);

        Assert.That(legacyRenderer.enabled, Is.False);
        Assert.That(legacyRenderer.shadowCastingMode,
            Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly));
        Assert.That(body.IsPlaying, Is.True);
        Assert.That(body.ReplacedLegacyRenderer, Is.True);
        Assert.That(explosion.transform.Find("ModernExplosionBody/FireShell"), Is.Not.Null);
        Assert.That(explosion.transform.Find("ModernExplosionBody/HotCore"), Is.Not.Null);

        body.Advance(ModernExplosionBody.VisibleLifetimeSeconds + 0.05f);
        Assert.That(body.IsPlaying, Is.False);

        Object.DestroyImmediate(explosion);
    }

    [Test]
    public void PersistentExplosionColorBecomesAThinReadableGroundInlay()
    {
        GameObject territory = GameObject.CreatePrimitive(PrimitiveType.Cube);
        territory.name = "ExplosionTerritoryTest";
        Renderer sourceRenderer = territory.GetComponent<Renderer>();
        string sourceMaterialName = sourceRenderer.sharedMaterial.name;
        Collider gameplayCollider = territory.GetComponent<Collider>();

        ModernGroundInlayVisual inlay = ModernVisualStyle.ApplyGroundInlay(territory);

        Assert.That(inlay.IsVisible, Is.True);
        Assert.That(sourceRenderer.enabled, Is.False);
        Assert.That(sourceRenderer.sharedMaterial.name, Is.EqualTo(sourceMaterialName),
            "The original material name is part of the territory game rule.");
        Assert.That(gameplayCollider.enabled, Is.True);
        Transform inlayTransform = territory.transform.Find("ModernGroundInlay");
        Assert.That(inlayTransform, Is.Not.Null);
        Assert.That(inlayTransform.localScale.y, Is.LessThan(0.03f));
        Assert.That(inlayTransform.GetComponent<Collider>().enabled, Is.False);

        Object.DestroyImmediate(territory);
    }
}
