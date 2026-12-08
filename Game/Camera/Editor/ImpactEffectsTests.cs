using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class ImpactEffectsTests
{
    [UnityTest]
    public IEnumerator ExplosionFeedbackCreatesReusableImpactLayers()
    {
        GameObject explosion = new GameObject("ExplosionFeedbackTest");
        ExplosionImpactFeedback feedback = explosion.AddComponent<ExplosionImpactFeedback>();
        Vector3 position = new Vector3(2f, 1f, 3f);

        feedback.Play(position);
        yield return null;

        Assert.That(feedback.IsPlaying, Is.True);
        Assert.That(feedback.LastWorldPosition, Is.EqualTo(position));
        Assert.That(feedback.ParticleSystemCount, Is.EqualTo(4));
        Assert.That(feedback.HasShockwave, Is.True);
        Assert.That(feedback.HasImpactLight, Is.True);
        Assert.That(explosion.transform.Find("ImpactFx/FlashCore"), Is.Not.Null);
        Assert.That(explosion.transform.Find("ImpactFx/ShockwaveRing"), Is.Not.Null);
        Assert.That(explosion.GetComponentsInChildren<ParticleSystem>(true).Length,
            Is.EqualTo(4));
        Assert.That(explosion.GetComponentInChildren<Light>(true).enabled, Is.True);

        feedback.Advance(ExplosionImpactFeedback.EffectLifetimeSeconds + 0.08f);

        Assert.That(feedback.IsPlaying, Is.False);
        Assert.That(explosion.GetComponentInChildren<Light>(true).enabled, Is.False);
        Assert.That(explosion.GetComponentInChildren<LineRenderer>(true).enabled, Is.False);

        feedback.Play(Vector3.zero);
        yield return null;
        Assert.That(feedback.IsPlaying, Is.True,
            "The pooled explosion object must replay its effect without rebuilding it.");
        Assert.That(explosion.GetComponentsInChildren<ParticleSystem>(true).Length,
            Is.EqualTo(4));

        Object.DestroyImmediate(explosion);
        yield return null;
    }

    [Test]
    public void LargeBlastKeepsEveryCellVisibleAndReusesItsLimitedImpactEffects()
    {
        const int cells = 240;
        GameObject root = new GameObject("Blast effects");
        try
        {
            var effects = new ExplosionEffects(root.transform);
            for (int i = 0; i < cells; i++)
                effects.Play(new Vector3(i % 20, 1f, i / 20), Color.blue);

            var afterglows = root.GetComponentsInChildren<ModernBlastAfterglow>();
            Assert.That(afterglows.Length, Is.EqualTo(cells));
            int detailed = 0;
            foreach (ModernBlastAfterglow afterglow in afterglows)
            {
                Assert.That(afterglow.IsVisible, Is.True);
                Assert.That(afterglow.TeamColor, Is.EqualTo(Color.blue));
                if (afterglow.HasDetail) detailed++;
            }
            Assert.That(detailed, Is.EqualTo(ExplosionEffects.MaximumDetailedAfterglows));
            Assert.That(root.GetComponentsInChildren<ParticleSystem>().Length,
                Is.EqualTo(ExplosionEffects.MaximumImpactEffects * 4));

            for (int i = 0; i < cells; i++)
                effects.Play(new Vector3(i % 20, 1f, i / 20), Color.green);
            Assert.That(root.GetComponentsInChildren<ModernBlastAfterglow>().Length, Is.EqualTo(cells));

            foreach (ModernBlastAfterglow afterglow in afterglows)
            {
                Assert.That(afterglow.TeamColor, Is.EqualTo(Color.green));
                afterglow.Advance(ModernBlastAfterglow.LifetimeSeconds);
                Assert.That(afterglow.gameObject.activeSelf, Is.False);
            }
            foreach (ExplosionImpactFeedback impact in root.GetComponentsInChildren<ExplosionImpactFeedback>())
                impact.Advance(ExplosionImpactFeedback.EffectLifetimeSeconds);

            for (int i = 0; i < cells; i++)
                effects.Play(new Vector3(i % 20, 1f, i / 20), Color.red);
            Assert.That(root.GetComponentsInChildren<ModernBlastAfterglow>(true), Is.EquivalentTo(afterglows));
            Assert.That(root.GetComponentsInChildren<ParticleSystem>(true).Length,
                Is.EqualTo(ExplosionEffects.MaximumImpactEffects * 4));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [UnityTest]
    public IEnumerator CameraReceivesAShortDistanceScaledExplosionImpulse()
    {
        foreach (MainCameraController existing in
            Resources.FindObjectsOfTypeAll<MainCameraController>())
        {
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
        }
        GameObject cameraObject = new GameObject("ImpactCamera", typeof(Camera));
        MainCameraController controller = cameraObject.AddComponent<MainCameraController>();
        yield return null;

        controller.ApplyExplosionImpulse(cameraObject.transform.position + Vector3.forward * 3f);
        Assert.That(controller.ImpactShakeRemaining, Is.GreaterThan(0f));
        Assert.That(controller.ImpactShakeMagnitude, Is.GreaterThan(0.1f));

        controller.AdvanceImpactShake(0.35f);
        Assert.That(controller.ImpactShakeRemaining, Is.EqualTo(0f).Within(0.001f));

        Object.DestroyImmediate(cameraObject);
        yield return null;
    }
}
