using System.Linq;
using NUnit.Framework;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

public class OnlineSynchronizationTests
{
    [Test]
    public void OnlineCratesLeaveEachCornerSpawnAndBothExitsClear()
    {
        const int width = 24;
        const int depth = 24;
        var root = new GameObject("Online spawn layout");
        try
        {
            var director = root.AddComponent<StageVariationDirector>();
            foreach (Vector3 spawn in PlayerPositionManager_Online.CalculateStartPositions(width, depth))
                director.ReserveSpawnExit(spawn, width, depth);

            foreach (Vector2Int cell in new[]
            {
                new Vector2Int(2, 2), new Vector2Int(3, 2), new Vector2Int(2, 3),
                new Vector2Int(21, 21), new Vector2Int(20, 21), new Vector2Int(21, 20),
                new Vector2Int(2, 21), new Vector2Int(3, 21), new Vector2Int(2, 20),
                new Vector2Int(21, 2), new Vector2Int(20, 2), new Vector2Int(21, 3)
            })
                Assert.That(director.ReservesCrateCell(cell.x, cell.y), Is.True, cell.ToString());
            Assert.That(director.ReservesCrateCell(12, 12), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void PlayerPrefabSynchronizesPositionRotationAndAnimation()
    {
        GameObject playerPrefab = Resources.Load<GameObject>("Player");
        Assert.That(playerPrefab, Is.Not.Null);
        PhotonView view = playerPrefab.GetComponent<PhotonView>();
        Assert.That(view, Is.Not.Null);
        Assert.That(view.ObservedComponents.OfType<PhotonTransformView>().Any(), Is.True,
            "Online movement needs PhotonTransformView in the observed component list.");
        Assert.That(view.ObservedComponents.OfType<PhotonAnimatorView>().Any(), Is.True,
            "Remote walking state needs PhotonAnimatorView in the observed component list.");

        PhotonTransformView transformView =
            view.ObservedComponents.OfType<PhotonTransformView>().Single();
        Assert.That(transformView.m_SynchronizePosition, Is.True);
        Assert.That(transformView.m_SynchronizeRotation, Is.True);
    }

    [Test]
    public void RoomCreationUsesTheCurrentlyObservedNamedLobby()
    {
        TypedLobby namedLobby = new TypedLobby("Lobby1", LobbyType.Default);
        Assert.That(RoomButton.ResolveTargetLobby(namedLobby), Is.SameAs(namedLobby));
        Assert.That(RoomButton.ResolveTargetLobby(null), Is.SameAs(TypedLobby.Default));
    }

    [Test]
    public void RemoteOnlinePlayerUsesKinematicPhysicsWhileReceivingTransforms()
    {
        GameObject player = new GameObject("Remote online player");
        try
        {
            player.AddComponent<Animator>();
            Rigidbody body = player.AddComponent<Rigidbody>();
            PhotonView view = player.AddComponent<PhotonView>();
            view.ControllerActorNr = PhotonNetwork.LocalPlayer.ActorNumber + 1;
            Assert.That(view.IsMine, Is.False);
            player.AddComponent<PlayerAction_Online>();

            PlayerMovement movement = player.AddComponent<PlayerMovement>();
            movement.Awake();

            Assert.That(body.isKinematic, Is.True,
                "Remote physics must not overwrite received Photon transforms.");
            Assert.That(body.collisionDetectionMode,
                Is.EqualTo(CollisionDetectionMode.ContinuousSpeculative));
            Assert.That(body.interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));
        }
        finally
        {
            Object.DestroyImmediate(player);
        }
    }
}
