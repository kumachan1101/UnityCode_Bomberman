using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Photon.Pun;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class TowerRevivalSpawnManagerProbe : PlayerSpawnManager_CpuMode_Tower
{
    public int SpawnCount { get; private set; }
    public int LastPlayerNo { get; private set; }

    public override void SpawnPlayer(int playerNo)
    {
        SpawnCount++;
        LastPlayerNo = playerNo;
    }
}

public sealed class TowerRevivalTests
{
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator HeartHealsOnlyTheCollectorsTowerAndCapsAtFullPower()
    {
        var field = new GameObject("Field");
        var towerManager = field.AddComponent<TowerSpawnManager>();
        towerManager.enabled = false;
        PowerGageIF_Tower ownTower = CreateTowerWithPower(1);
        PowerGageIF_Tower otherTower = CreateTowerWithPower(2);
        var player = new GameObject("Player1");
        var heart = new GameObject("Heart pickup").AddComponent<ItemHeartUp>();
        yield return null;

        Assert.That(towerManager.TrySpendRevivalPower(1, 2), Is.True);
        Assert.That(towerManager.TrySpendRevivalPower(2, 2), Is.True);
        heart.Reflection(player);
        Assert.That(ownTower.GetCurrentPower(), Is.EqualTo(2f));
        Assert.That(otherTower.GetCurrentPower(), Is.EqualTo(1f));
        heart.Reflection(player);
        heart.Reflection(player);
        Assert.That(ownTower.GetCurrentPower(), Is.EqualTo(3f));

        ownTower.gameObject.SetActive(false);
        Assert.That(towerManager.TryRestorePower(1, 1), Is.False);
    }

    [UnityTest]
    public IEnumerator LastAlliedDummyBecomesControllableWithoutRespawningOrSpendingPower()
    {
        new GameObject("EventDispatcher").AddComponent<EventDispatcher>();
        GameManager manager = new GameObject("GameManager").AddComponent<GameManager>();
        new GameObject("SoundManager").AddComponent<SoundManager>();
        new GameObject("BomControl").AddComponent<BomControl_CpuMode>();
        new GameObject("ItemControl").AddComponent<ItemControl_TowerMode>();
        GameObject field = new GameObject("Field");
        var spawnManager = field.AddComponent<TowerRevivalSpawnManagerProbe>();
        var towerManager = field.AddComponent<TowerSpawnManager>();
        towerManager.enabled = false;
        PowerGageIF_Tower tower = CreateTowerWithPower(1);
        Assert.That(Resources.Load<GameObject>("CanvasButtonTower"), Is.Not.Null);
        var revival = Object.Instantiate(Resources.Load<GameObject>("CanvasButtonTower"))
            .GetComponentInChildren<TowerAddedRemoved_PlayerControl>();

        var main = new GameObject("Player1").AddComponent<Player>();
        spawnManager.SpawnDummyPlayer(1, new Vector3(5, 0.5f, 5));
        spawnManager.SpawnDummyPlayer(1, new Vector3(7, 0.5f, 7));
        spawnManager.SpawnDummyPlayer(2, new Vector3(9, 0.5f, 9));
        yield return null;
        yield return null;
        var allied = Object.FindObjectsOfType<Player_CpuMode>()
            .Where(player => player.name == "Player1").ToArray();
        var opponent = Object.FindObjectsOfType<Player_CpuMode>()
            .Single(player => player.name == "Player2");
        Player_CpuMode survivor = allied[0];
        PlayerBom inventory = survivor.GetComponent<PlayerBom>();
        int bombsBefore = inventory.Get<int>(GetKind.BomNum);
        inventory.Request(ReqType.BomUp);
        Vector3 position = survivor.transform.position;

        SetPrivateField(manager, "bSetUp", true);
        revival.RefreshAvailability();
        Assert.That(survivor.IsLocallyControlled, Is.False);
        Object.DestroyImmediate(main.gameObject);
        revival.RefreshAvailability();
        Assert.That(survivor.IsLocallyControlled, Is.False, "Two allied dummies are still alive.");

        Object.DestroyImmediate(allied[1].gameObject);
        revival.RefreshAvailability();
        Assert.That(survivor.IsLocallyControlled, Is.True);
        Assert.That(opponent.IsLocallyControlled, Is.False);
        Assert.That(survivor.transform.position, Is.EqualTo(position));
        Assert.That(survivor.GetComponent<PlayerBom>(), Is.SameAs(inventory));
        Assert.That(inventory.Get<int>(GetKind.BomNum), Is.EqualTo(bombsBefore + 1));
        Assert.That(tower.GetCurrentPower(), Is.EqualTo(3f));
        Assert.That(spawnManager.SpawnCount, Is.Zero);
        Assert.That(revival.CurrentStatusText, Is.EqualTo("DUMMY TAKEOVER\nYOU ARE IN CONTROL"));
    }

    [UnityTest]
    public IEnumerator LocalTowerRevivesPlayerOneAndConsumesTowerPowerAfterDelayedSetup()
    {
        GameObject dispatcherObject = new GameObject("EventDispatcher");
        dispatcherObject.AddComponent<EventDispatcher>();
        GameObject managerObject = new GameObject("GameManager");
        GameManager gameManager = managerObject.AddComponent<GameManager>();
        SetPrivateField(gameManager, "bSetUp", true);

        GameObject field = new GameObject("Field");
        TowerRevivalSpawnManagerProbe spawnManager =
            field.AddComponent<TowerRevivalSpawnManagerProbe>();
        TowerSpawnManager towerManager = field.AddComponent<TowerSpawnManager>();
        towerManager.enabled = false;

        GameObject towerCanvas = Object.Instantiate(
            Resources.Load<GameObject>("CanvasPowerGageTower"));
        towerCanvas.name = "CanvasPowerGageTower1";
        towerCanvas.GetComponent<PowerGage_Slider>().SetPlayerNo(1);
        GameObject tower = new GameObject("Tower1");
        PowerGageIF_Tower towerPower = tower.AddComponent<PowerGageIF_Tower>();
        towerPower.SetCanvasInsID(towerCanvas.GetInstanceID());

        GameObject buttonCanvas = Object.Instantiate(
            Resources.Load<GameObject>("CanvasButtonTower"));
        TowerAddedRemoved_PlayerControl revival =
            buttonCanvas.GetComponentInChildren<TowerAddedRemoved_PlayerControl>();
        Button button = revival.GetComponent<Button>();

        yield return null;
        yield return null;
        revival.RefreshAvailability();

        Assert.That(field.GetComponent<PlayerNameManager>().GetPlayerName(), Is.Null.Or.Empty,
            "The controller must work even before PlayerNameManager receives Player1.");
        Assert.That(revival.ControlledPlayerNumber, Is.EqualTo(1));
        Assert.That(towerPower.IsPowerGageReady(), Is.True);
        Assert.That(towerPower.GetCurrentPower(), Is.EqualTo(3f));
        Assert.That(button.interactable, Is.True,
            "A missing local player with sufficient tower power must be revivable.");
        Assert.That(revival.CurrentStatusText,
            Is.EqualTo("REVIVE PLAYER\nPOWER 3 -> 1"));
        Assert.That(revival.GetComponentInChildren<TMP_Text>().text,
            Is.EqualTo(revival.CurrentStatusText));
        Assert.That(revival.GetComponentInChildren<TMP_Text>().enableAutoSizing, Is.True);
        Color availableColor = button.GetComponent<Image>().color;
        Assert.That(availableColor.r, Is.GreaterThan(0.9f));
        Assert.That(availableColor.g, Is.GreaterThan(0.6f));
        Assert.That(button.colors.normalColor.a, Is.EqualTo(1f));
        Assert.That(button.colors.disabledColor.a, Is.GreaterThanOrEqualTo(0.75f));

        GameObject livingPlayer = new GameObject("Player1");
        livingPlayer.AddComponent<Player>();
        yield return null;
        revival.RefreshAvailability();
        Assert.That(button.interactable, Is.False,
            "The revival button must be disabled while Player1 is alive.");
        Assert.That(revival.CurrentStatusText,
            Is.EqualTo("PLAYER ACTIVE\nREVIVE NOT NEEDED"));

        Object.Destroy(livingPlayer);
        yield return null;
        yield return null;
        revival.RefreshAvailability();
        Assert.That(button.interactable, Is.True);

        revival.PushButton();

        Assert.That(spawnManager.SpawnCount, Is.EqualTo(1));
        Assert.That(spawnManager.LastPlayerNo, Is.EqualTo(1));
        Assert.That(towerPower.GetCurrentPower(), Is.EqualTo(1f),
            "Reviving costs two points from the player's own tower.");
        Assert.That(button.interactable, Is.False,
            "One remaining tower point is insufficient for another revival.");
        Assert.That(revival.CurrentStatusText, Is.EqualTo("REVIVING PLAYER..."));

        yield return null;
        revival.RefreshAvailability();
        Assert.That(revival.CurrentStatusText,
            Is.EqualTo("REVIVE LOCKED\nPOWER 1 / NEED 3"));

        Object.Destroy(buttonCanvas);
        Object.Destroy(tower);
        Object.Destroy(towerCanvas);
        Object.Destroy(field);
        Object.Destroy(managerObject);
        Object.Destroy(dispatcherObject);
        yield return null;
    }

    private static PowerGageIF_Tower CreateTowerWithPower(int playerNo)
    {
        var canvas = Object.Instantiate(Resources.Load<GameObject>("CanvasPowerGageTower"));
        canvas.GetComponent<PowerGage_Slider>().SetPlayerNo(playerNo);
        var tower = new GameObject("Tower" + playerNo);
        var power = tower.AddComponent<PowerGageIF_Tower>();
        power.SetCanvasInsID(canvas.GetInstanceID());
        return power;
    }

    [Test]
    public void OnlineTowerSynchronizesRevivalPowerThroughPunRpc()
    {
        MethodInfo overrideMethod = typeof(TowerSpawnManager_Online).GetMethod(
            nameof(TowerSpawnManager.TrySpendRevivalPower));
        MethodInfo rpcMethod = typeof(TowerSpawnManager_Online).GetMethod(
            "SpendRevivalPowerForAll", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.That(overrideMethod, Is.Not.Null);
        Assert.That(overrideMethod.DeclaringType, Is.EqualTo(typeof(TowerSpawnManager_Online)));
        Assert.That(rpcMethod, Is.Not.Null);
        Assert.That(rpcMethod.GetCustomAttribute<PunRPC>(), Is.Not.Null);
    }

    private static void SetPrivateField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, name);
        field.SetValue(target, value);
    }
}
