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
        Assert.That(feedback.ParticleSystemCount, Is.EqualTo(2));
        Assert.That(feedback.HasShockwave, Is.True);
        Assert.That(feedback.HasImpactLight, Is.True);
        Assert.That(explosion.transform.Find("ImpactFx/FlashCore"), Is.Not.Null);
        Assert.That(explosion.transform.Find("ImpactFx/ShockwaveRing"), Is.Not.Null);
        Assert.That(explosion.GetComponentsInChildren<ParticleSystem>(true).Length,
            Is.EqualTo(2));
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
            Is.EqualTo(2));

        Object.DestroyImmediate(explosion);
        yield return null;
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
