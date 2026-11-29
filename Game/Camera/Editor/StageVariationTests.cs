using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class StageVariationTests
{
    [Test]
    public void FiveStagesHaveDistinctRulesBeyondFieldSize()
    {
        StageVariationProfile[] profiles = Enumerable.Range(1, 5)
            .Select(StageVariationRules.GetProfile).ToArray();

        Assert.That(profiles.Select(profile => profile.DisplayName).Distinct().Count(),
            Is.EqualTo(5));
        Assert.That(profiles[0].Gimmick, Is.EqualTo(StageGimmick.Classic));
        Assert.That(profiles[1].BrokenBlockRandomRange,
            Is.LessThan(profiles[0].BrokenBlockRandomRange),
            "Crate Rush should create more destructible crates and therefore more items.");
        Assert.That(profiles[2].Gimmick, Is.EqualTo(StageGimmick.ConveyorCross));
        Assert.That(profiles[3].Gimmick, Is.EqualTo(StageGimmick.RingFlow));
        Assert.That(profiles[4].Gimmick, Is.EqualTo(StageGimmick.ChaosGrid));
        Assert.That(profiles[4].ConveyorSpeed, Is.GreaterThan(profiles[2].ConveyorSpeed));
    }

    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    public void ConveyorStagesKeepAllFourSpawnCornersSafe(int stage)
    {
        const int xMax = 24;
        const int zMax = 24;
        List<StageConveyorSpec> conveyors = StageVariationRules.GetConveyors(
            StageVariationRules.GetProfile(stage), xMax, zMax);

        Assert.That(conveyors, Is.Not.Empty);
        Assert.That(conveyors.All(spec =>
            StageVariationRules.IsOutsideSpawnSafetyZone(spec.Position, xMax, zMax)),
            Is.True);
        Assert.That(conveyors.Select(spec => spec.Position).Distinct().Count(),
            Is.EqualTo(conveyors.Count));
    }

    [Test]
    public void StageDirectorBuildsReadableNonBlockingConveyorTiles()
    {
        GameObject field = new GameObject("Stage variation test field");
        try
        {
            StageVariationDirector director = field.AddComponent<StageVariationDirector>();
            director.Apply(StageVariationRules.GetProfile(3), 20, 20);

            Assert.That(director.ConveyorCount, Is.GreaterThan(0));
            ObjMove[] movers = field.GetComponentsInChildren<ObjMove>();
            Assert.That(movers.Length, Is.EqualTo(director.ConveyorCount));
            Assert.That(movers.All(mover => mover.GetComponent<Collider>().isTrigger), Is.True);
            Assert.That(movers.All(mover =>
                mover.transform.Find("DirectionArrow") != null), Is.True);
        }
        finally
        {
            Object.DestroyImmediate(field);
        }
    }
}
