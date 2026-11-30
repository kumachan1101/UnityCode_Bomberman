using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class ModernVisualStyleTests
{
    [Test]
    public void PlayerBombAndExplosionShareFourDistinctTeamColors()
    {
        Color red = ModernTeamIdentity.FromMaterialType(MaterialTypes.BomMaterial1, Color.black);
        Color blue = ModernTeamIdentity.FromMaterialType(MaterialTypes.BomMaterial2, Color.black);
        Color green = ModernTeamIdentity.FromMaterialType(ExplosionTypes.Explosion3, Color.black);
        Color yellow = ModernTeamIdentity.FromMaterialType(ExplosionTypes.Explosion4, Color.black);

        Assert.That(red.r, Is.GreaterThan(red.b));
        Assert.That(blue.b, Is.GreaterThan(blue.r));
        Assert.That(green.g, Is.GreaterThan(green.r));
        Assert.That(yellow.r, Is.GreaterThan(0.8f));
        Assert.That(yellow.g, Is.GreaterThan(0.7f));
        Assert.That(Vector4.Distance(red, blue), Is.GreaterThan(0.5f));
        Assert.That(Vector4.Distance(blue, green), Is.GreaterThan(0.5f));
        Assert.That(Vector4.Distance(green, yellow), Is.GreaterThan(0.5f));
    }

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
        visual.RefreshTeamColor(MaterialTypes.BomMaterial2);

        Assert.That(visual.HasFuseLight, Is.True);
        Assert.That(visual.HasFuseSmoke, Is.True);
        Assert.That(visual.HasTeamBand, Is.True);
        Assert.That(visual.TeamColor.b, Is.GreaterThan(0.8f));
        Assert.That(visual.TeamColor.r, Is.LessThan(0.2f));
        Assert.That(bomb.transform.Find("ModernBombVisual/FuseEmber"), Is.Not.Null);
        Assert.That(bomb.transform.Find("ModernBombVisual/TeamColorBand"), Is.Not.Null);
        Assert.That(bomb.transform.Find("ModernBombVisual/ReadableBombShell"), Is.Not.Null);
        Assert.That(bomb.GetComponentsInChildren<Collider>(true).Count(collider => collider.enabled),
            Is.EqualTo(1), "Only the original gameplay collider may remain enabled.");

        Object.DestroyImmediate(bomb);
    }

    [Test]
    public void CharacterGetsLitMaterialsAndAContactShadow()
    {
        GameObject character = new GameObject("Player2");
        GameObject meshRoot = new GameObject("Mesh");
        meshRoot.transform.SetParent(character.transform, false);
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(meshRoot.transform, false);

        ModernCharacterVisual visual = ModernVisualStyle.ApplyPlayer(character);
        visual.RefreshNow();
        visual.SetLocalFocus(true);

        Assert.That(visual.HasContactShadow, Is.True);
        Assert.That(visual.HasTeamMarker, Is.True);
        Assert.That(visual.HasTeamAccent, Is.True);
        Assert.That(visual.HasTeamBeacon, Is.True);
        Assert.That(visual.HasLocalFocusIndicator, Is.True);
        Assert.That(visual.TeamColor.b, Is.GreaterThan(0.8f));
        Assert.That(visual.TeamColor.r, Is.LessThan(0.2f));
        Assert.That(character.transform.Find("ModernContactShadow"), Is.Not.Null);
        Assert.That(character.transform.Find("ModernTeamMarker"), Is.Not.Null);
        Assert.That(character.transform.Find("ModernTeamAccent"), Is.Not.Null);
        Assert.That(character.transform.Find("ModernTeamBeacon"), Is.Not.Null);
        Assert.That(character.transform.Find("ModernLocalPlayerArrow"), Is.Not.Null);
        Assert.That(body.GetComponent<Renderer>().sharedMaterial.shader.name,
            Does.Contain("Standard").Or.Contain("Diffuse"));
        Assert.That(body.GetComponent<Renderer>().sharedMaterial.color.b,
            Is.GreaterThan(body.GetComponent<Renderer>().sharedMaterial.color.r));

        Object.DestroyImmediate(character);
    }

    [Test]
    public void ItemGetsLargeReadableHaloWithoutChangingItsCollider()
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Collider gameplayCollider = item.GetComponent<Collider>();

        ModernItemVisual visual = ModernVisualStyle.ApplyItem(item);

        Assert.That(visual.HasReadableHalo, Is.True);
        Assert.That(item.transform.Find("ModernItemHalo"), Is.Not.Null);
        Assert.That(item.transform.Find("ModernItemBeacon"), Is.Not.Null);
        Assert.That(gameplayCollider.enabled, Is.True);
        Assert.That(item.GetComponentsInChildren<Collider>(true)
            .Count(collider => collider.enabled), Is.EqualTo(1));

        Object.DestroyImmediate(item);
    }

    [Test]
    public void BlastAfterglowKeepsTeamColorWithoutGameplayColliders()
    {
        Color blue = ModernTeamIdentity.FromMaterialType(
            MaterialTypes.BomMaterial2, Color.black);
        ModernBlastAfterglow afterglow = ModernBlastAfterglow.Spawn(Vector3.zero, blue);

        Assert.That(ModernBlastAfterglow.LifetimeSeconds, Is.InRange(1.8f, 2.5f));
        Assert.That(ModernBlastAfterglow.StrongHoldSeconds, Is.LessThan(0.8f));
        Assert.That(afterglow.IsVisible, Is.True);
        Assert.That(afterglow.TeamColor.b, Is.GreaterThan(0.8f));
        Assert.That(afterglow.TeamColor.r, Is.LessThan(0.2f));
        Assert.That(afterglow.transform.Find("ColorShell"), Is.Not.Null);
        Assert.That(afterglow.transform.Find("ColorRing"), Is.Not.Null);
        Assert.That(afterglow.transform.Find("SmokePlume"), Is.Not.Null);
        Assert.That(afterglow.transform.Find("TeamColorSlashHorizontal"), Is.Null);
        Assert.That(afterglow.transform.Find("TeamColorSlashVertical"), Is.Null);
        Assert.That(afterglow.GetComponentsInChildren<Collider>(true)
            .Count(collider => collider.enabled), Is.EqualTo(0));

        afterglow.Advance(ModernBlastAfterglow.LifetimeSeconds * 0.5f);
        Assert.That(afterglow.IsVisible, Is.True,
            "Smoke and halo should remain visible briefly after the gameplay blast.");
        afterglow.Advance(ModernBlastAfterglow.LifetimeSeconds);
        Assert.That(afterglow.IsVisible, Is.False);

        Object.DestroyImmediate(afterglow.gameObject);
    }

    [Test]
    public void ExplosionReplacesTheLegacyCubeWithAnimatedFire()
    {
        GameObject explosion = GameObject.CreatePrimitive(PrimitiveType.Cube);
        explosion.name = "ModernExplosionTest";
        Renderer legacyRenderer = explosion.GetComponent<Renderer>();
        Material teamMaterial = new Material(Shader.Find("Standard"));
        teamMaterial.name = MaterialTypes.BomMaterial3;
        teamMaterial.color = new Color(0.1f, 0.9f, 0.2f, 1f);
        legacyRenderer.sharedMaterial = teamMaterial;

        ModernExplosionBody body = ModernVisualStyle.ApplyExplosion(explosion);

        Assert.That(legacyRenderer.enabled, Is.False);
        Assert.That(legacyRenderer.shadowCastingMode,
            Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly));
        Assert.That(body.IsPlaying, Is.True);
        Assert.That(body.ReplacedLegacyRenderer, Is.True);
        Assert.That(body.TeamColor.g, Is.GreaterThan(0.8f));
        Assert.That(body.TeamColor.b, Is.LessThan(0.4f));
        Assert.That(explosion.transform.Find("ModernExplosionBody/FireShell"), Is.Not.Null);
        Assert.That(explosion.transform.Find("ModernExplosionBody/HotCore"), Is.Not.Null);

        body.Advance(ModernExplosionBody.VisibleLifetimeSeconds + 0.05f);
        Assert.That(body.IsPlaying, Is.False);

        Object.DestroyImmediate(explosion);
        Object.DestroyImmediate(teamMaterial);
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
        Assert.That(inlayTransform.localScale.x, Is.GreaterThan(0.9f));
        Assert.That(ModernGroundInlayVisual.ReadableAlpha, Is.GreaterThanOrEqualTo(0.6f));
        Assert.That(inlayTransform.GetComponent<Collider>().enabled, Is.False);

        Object.DestroyImmediate(territory);
    }
}
