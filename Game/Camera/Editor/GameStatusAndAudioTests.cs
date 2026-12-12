using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class InvincibleItemControlProbe : ItemControl
{
    protected override IItemPathProvider CreateItemPathProvider()
    {
        return new ItemPathProvider_CpuMode();
    }

    public override void CreateItem_RPC(Vector3 position) { }
    protected override bool IsCreateItem() { return true; }

    public ItemInvincible SpawnInvincibilityItem(Vector3 position)
    {
        int index = itemList.FindIndex(item => item.itemName == "Item_Invincible");
        Assert.That(index, Is.GreaterThanOrEqualTo(0));
        CreateRandomItem(position, index);
        return Object.FindObjectOfType<ItemInvincible>();
    }

    public ItemMagnet SpawnMagnetItem(Vector3 position)
    {
        int index = itemList.FindIndex(item => item.itemName == "Item_Magnet");
        Assert.That(index, Is.GreaterThanOrEqualTo(0));
        CreateRandomItem(position, index);
        return Object.FindObjectOfType<ItemMagnet>();
    }
}

public sealed class GameStatusAndAudioTests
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

    [Test]
    public void StageTitleContainsNumberTotalAndModeName()
    {
        Assert.That(GameStatusHudController.FormatStageTitle("ONLINE TOWER", 3, 5),
            Is.EqualTo("STAGE 3/5  •  CONVEYOR CROSS  •  ONLINE TOWER"));
        Assert.That(GameStatusHudController.FormatStageTitle("LOCAL BATTLE", 0, 0),
            Is.EqualTo("STAGE 1/1  •  CLASSIC  •  LOCAL BATTLE"));
    }

    [UnityTest]
    public IEnumerator PreparingStageShowsNoticeAndEnablesJoystickAfterBlockPlacement()
    {
        GameObject dispatcherObject = new GameObject("EventDispatcher");
        EventDispatcher dispatcher = dispatcherObject.AddComponent<EventDispatcher>();
        GameObject managerObject = new GameObject("GameManager");
        managerObject.AddComponent<GameManager>();
        GameObject canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        GameObject joystick = new GameObject("JoystickPlayer", typeof(RectTransform));
        joystick.transform.SetParent(canvas.transform, false);
        canvas.AddComponent<TouchGestureInputController>();
        GameStatusHudController hud = canvas.AddComponent<GameStatusHudController>();
        Transform preparing = canvas.transform.Find("PreparingStage");
        CanvasGroup joystickInput = joystick.GetComponent<CanvasGroup>();

        Assert.That(preparing.gameObject.activeSelf, Is.True);
        Assert.That(joystickInput.alpha, Is.Zero);
        Assert.That(joystickInput.blocksRaycasts, Is.False);

        dispatcher.DispatchEvent(new CompleteBlockCreateEvent());
        hud.RefreshNow();
        Assert.That(preparing.gameObject.activeSelf, Is.False);
        Assert.That(joystickInput.alpha, Is.EqualTo(1f));
        Assert.That(joystickInput.blocksRaycasts, Is.True);

        Object.Destroy(canvas);
        Object.Destroy(managerObject);
        Object.Destroy(dispatcherObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator LocalBattleLoadsEachStageWithItsOwnFieldRules()
    {
        yield return SceneManager.LoadSceneAsync("GameTitle");
        GameManager manager = Object.FindObjectOfType<GameManager>();
        Assert.That(manager, Is.Not.Null);
        int[] expectedCrateRanges = { 5, 3, 6, 4, 3 };

        for (int stage = 1; stage <= expectedCrateRanges.Length; stage++)
        {
            if (stage == 1) manager.SwitchGameScene();
            else manager.GameWin();

            float deadline = Time.realtimeSinceStartup + 25f;
            StageVariationDirector field = Object.FindObjectOfType<StageVariationDirector>();
            while ((field == null || field.ActiveProfile?.Stage != stage || !manager.GetSetUp()) &&
                Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                field = Object.FindObjectOfType<StageVariationDirector>();
            }

            yield return null;
            Assert.That(manager.GetSetUp(), Is.True, $"Stage {stage} did not finish preparing.");
            Assert.That(manager.GetCurrentStage(), Is.EqualTo(stage));
            Assert.That(field, Is.Not.Null);
            Assert.That(field.ActiveProfile.Stage, Is.EqualTo(stage));
            Assert.That(field.ActiveProfile.BrokenBlockRandomRange, Is.EqualTo(expectedCrateRanges[stage - 1]));
            Assert.That(field.ConveyorCount > 0, Is.EqualTo(stage >= 3));
            Assert.That(field.SlidingBlockCount, Is.EqualTo(stage == 2 ? 3 : 0));

            PowerGage_Slider[] gauges = Object.FindObjectsOfType<PowerGage_Slider>();
            int[] numbers = gauges.Select(gauge => gauge.ReadoutPlayerNo).ToArray();
            Assert.That(gauges.Length, Is.GreaterThanOrEqualTo(4));
            Assert.That(numbers, Is.Unique);
        }
    }

    [UnityTest]
    public IEnumerator TitlePickerStartsStageTwoAndSlidingBlocksChangeBlockedCells()
    {
        yield return SceneManager.LoadSceneAsync("GameTitle");
        GameObject title = GameObject.Find("GameStartCanvas");
        Assert.That(title, Is.Not.Null);
        Button next = title.transform.Find("LocalStagePicker/NextStage").GetComponent<Button>();
        next.onClick.Invoke();
        Assert.That(title.GetComponent<ResponsiveTitleUiController>().SelectedLocalStage,
            Is.EqualTo(2));
        title.transform.Find("LocalPlay").GetComponent<Button>().onClick.Invoke();

        GameManager manager = Object.FindObjectOfType<GameManager>();
        float deadline = Time.realtimeSinceStartup + 25f;
        while (!manager.GetSetUp() && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.That(manager.GetCurrentStage(), Is.EqualTo(2));
        Assert.That(manager.GetSetUp(), Is.True);
        StageVariationDirector field = Object.FindObjectOfType<StageVariationDirector>();
        var blocks = field.GetComponentsInChildren<StageSlidingBlock>();
        Assert.That(blocks.Length, Is.EqualTo(3));
        var block = blocks[0];
        var body = block.GetComponent<Rigidbody>();
        Vector3 initial = body.position;
        Vector3 nextCell = initial + Vector3.right;
        Assert.That(field.ReservesCrateCell(Mathf.RoundToInt(nextCell.x),
            Mathf.RoundToInt(nextCell.z)), Is.True);
        Assert.That(field.SlidingBlockOccupies(initial), Is.True);

        yield return new WaitForSeconds(0.7f);
        Assert.That(body.position.x, Is.GreaterThan(initial.x + 0.7f));
        Assert.That(field.SlidingBlockOccupies(initial), Is.False);
        Assert.That(field.SlidingBlockOccupies(nextCell), Is.True);
        Assert.That(field.GetComponent<BlockCreateManager>().IsBlockedForBomb(nextCell),
            Is.True);
    }

    [UnityTest]
    public IEnumerator WinningAdvancesTheDisplayedStageOnlyWhenTheNextSceneStarts()
    {
        GameObject dispatcherObject = new GameObject("EventDispatcher");
        dispatcherObject.AddComponent<EventDispatcher>();
        GameObject managerObject = new GameObject("GameManager");
        GameManager manager = managerObject.AddComponent<GameManager>();
        yield return null;

        SetPrivateField(manager, "iStage", 1);
        SetPrivateField(manager, "maxStage", 5);
        manager.GameWin();
        manager.GameWin();

        Assert.That(manager.GetCurrentStage(), Is.EqualTo(1),
            "The win callback must not increment twice before the scene transition.");
        Assert.That(manager.GetStageCount(), Is.EqualTo(5));

        manager.CancelInvoke();
        Object.Destroy(managerObject);
        Object.Destroy(dispatcherObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator PlayerRemovalDuringWinningTransitionCannotResetNextStage()
    {
        GameObject dispatcherObject = new GameObject("EventDispatcher");
        dispatcherObject.AddComponent<EventDispatcher>();
        GameObject managerObject = new GameObject("GameManager");
        GameManager manager = managerObject.AddComponent<GameManager>();
        yield return null;

        SetPrivateField(manager, "iStage", 1);
        SetPrivateField(manager, "maxStage", 5);
        manager.GameWin();
        Assert.That(manager.IsStageTransitionPending(), Is.True);

        manager.NextStage();
        manager.GameOver();

        Assert.That(manager.GetCurrentStage(), Is.EqualTo(2),
            "Old-scene player destruction must not reset the stage during a win transition.");

        manager.CancelInvoke();
        Object.Destroy(managerObject);
        Object.Destroy(dispatcherObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ReturningToTitleResetsStageAndIgnoresSceneTeardownDeaths()
    {
        GameObject dispatcherObject = new GameObject("EventDispatcher");
        dispatcherObject.AddComponent<EventDispatcher>();
        GameObject managerObject = new GameObject("GameManager");
        GameManager manager = managerObject.AddComponent<GameManager>();
        yield return null;

        SetPrivateField(manager, "iStage", 3);
        manager.PrepareReturnToTitle();
        Assert.That(manager.GetCurrentStage(), Is.Zero);
        Assert.That(manager.IsStageTransitionPending(), Is.True);

        new PlayerAddedRemovedHandler(manager).OnRemoved(null);
        Assert.That(manager.GetCurrentStage(), Is.Zero,
            "Destroying players during title teardown must not schedule another game scene.");

        manager.CancelInvoke();
        Object.Destroy(managerObject);
        Object.Destroy(dispatcherObject);
        yield return null;
    }

    [Test]
    public void ThrowModeMakesItsSpeedExplicitAndOtherModesStayInactive()
    {
        Assert.That(GameStatusHudController.FormatDropModeStatus(
            BOM_ATTACK.BOM_ATTACK_THROW, 3), Is.EqualTo("THROW SPD 3 / 5"));
        Assert.That(GameStatusHudController.FormatThrowSpeedStatus(
            BOM_ATTACK.BOM_ATTACK_THROW, 3), Is.EqualTo("3 / 5"));
        Assert.That(GameStatusHudController.FormatThrowSpeedStatus(
            BOM_ATTACK.BOM_ATTACK_THROW, 5), Is.EqualTo("5 / 5 MAX"));
        Assert.That(GameStatusHudController.FormatThrowSpeedStatus(
            BOM_ATTACK.BOM_ATTACK_MULTI, 3), Is.EqualTo("INACTIVE"));
        Assert.That(GameStatusHudController.FormatCappedStatus(7, 7),
            Is.EqualTo("7 / 7 MAX"));
        Assert.That(GameStatusHudController.FormatUnlimitedStatus(6),
            Is.EqualTo("6 / NO MAX"));
    }

    [UnityTest]
    public IEnumerator StageHudRefreshesWhenGameManagerAdvances()
    {
        GameObject dispatcherObject = new GameObject("EventDispatcher");
        dispatcherObject.AddComponent<EventDispatcher>();
        GameObject managerObject = new GameObject("GameManager");
        GameManager manager = managerObject.AddComponent<GameManager>();
        GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        GameStatusHudController hud = canvasObject.AddComponent<GameStatusHudController>();
        hud.ConfigureMode("LOCAL BATTLE");
        yield return null;

        SetPrivateField(manager, "maxStage", 5);
        SetPrivateField(manager, "iStage", 1);
        hud.RefreshNow();
        Assert.That(hud.StageTextValue,
            Is.EqualTo("STAGE 1/5  •  CLASSIC  •  LOCAL BATTLE"));

        SetPrivateField(manager, "iStage", 2);
        hud.RefreshNow();
        Assert.That(hud.StageTextValue,
            Is.EqualTo("STAGE 2/5  •  CRATE RUSH  •  LOCAL BATTLE"));

        Object.Destroy(canvasObject);
        Object.Destroy(managerObject);
        Object.Destroy(dispatcherObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator OpponentHudTracksSurvivingTeamsWhileLocalPlayerIsOut()
    {
        EventDispatcher dispatcher = new GameObject("EventDispatcher").AddComponent<EventDispatcher>();
        new GameObject("GameManager").AddComponent<GameManager>();
        var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        GameStatusHudController hud = canvas.AddComponent<GameStatusHudController>();
        hud.ConfigureMode("TOWER BATTLE");
        Transform opponents = canvas.transform.Find("OpponentStatus");
        Text total = opponents.Find("Total").GetComponent<Text>();
        Text blue = opponents.Find("Team2").GetComponent<Text>();
        Text green = opponents.Find("Team3").GetComponent<Text>();
        var local = new GameObject("Player1").AddComponent<Player>();
        new GameObject("Player1").AddComponent<Player_CpuMode>();
        var blueFirst = new GameObject("Player2").AddComponent<Player_CpuMode>();
        var blueSecond = new GameObject("Player2").AddComponent<Player_CpuMode>();
        var greenPlayer = new GameObject("Player3").AddComponent<Player_CpuMode>();
        yield return null;
        Assert.That(opponents.gameObject.activeSelf, Is.False);

        dispatcher.DispatchEvent(new CompleteBlockCreateEvent());
        hud.RefreshNow();
        Assert.That(opponents.gameObject.activeSelf, Is.True);
        Assert.That(opponents.GetComponent<Image>().raycastTarget, Is.False);
        Assert.That(total.text, Is.EqualTo("ENEMIES 3"));
        Assert.That(opponents.Find("Team1").gameObject.activeSelf, Is.False);
        Assert.That(blue.text, Does.Contain(">P2</color>\n2"));
        Assert.That(green.text, Does.Contain(">P3</color>\n1"));

        Object.Destroy(local.gameObject);
        Object.Destroy(blueFirst.gameObject);
        yield return null;
        hud.RefreshNow();
        Assert.That(total.text, Is.EqualTo("ENEMIES 2"));
        Assert.That(blue.text, Does.Contain("\n1"));

        Object.Destroy(blueSecond.gameObject);
        Object.Destroy(greenPlayer.gameObject);
        yield return null;
        hud.RefreshNow();
        Assert.That(total.text, Is.EqualTo("ENEMIES 0"));
        Assert.That(blue.gameObject.activeSelf || green.gameObject.activeSelf, Is.False);

        new GameObject("Player2").AddComponent<Player_CpuMode>();
        yield return null;
        hud.RefreshNow();
        Assert.That(total.text, Is.EqualTo("ENEMIES 1"));
        Assert.That(blue.gameObject.activeSelf, Is.True);
    }

    [UnityTest]
    public IEnumerator ConsecutiveBombsKeepTypeAndIndependentDropMode()
    {
        GameObject playerObject = new GameObject("Player1");
        PlayerBom bomb = playerObject.AddComponent<PlayerBom>();
        yield return null;

        bomb.Request(ReqType.ExplodeBom);
        bomb.Request(ReqType.BomAttack);
        bomb.Request(ReqType.BomSpeedUp);
        BomParameters first = bomb.CreateBomParameters(Vector3.zero, Vector3.right);
        BomParameters second = bomb.CreateBomParameters(Vector3.right, Vector3.right);

        Assert.That(first.bomKind, Is.EqualTo(BOM_KIND.BOM_KIND_EXPLODE));
        Assert.That(second.bomKind, Is.EqualTo(BOM_KIND.BOM_KIND_EXPLODE));
        Assert.That(first.bomAttack, Is.EqualTo(BOM_ATTACK.BOM_ATTACK_THROW));
        Assert.That(second.bomAttack, Is.EqualTo(BOM_ATTACK.BOM_ATTACK_THROW));
        Assert.That(first.iSpeed, Is.EqualTo(2));
        Assert.That(second.iSpeed, Is.EqualTo(2));

        bomb.Request(ReqType.BigBanBom);
        BomParameters replacement = bomb.CreateBomParameters(Vector3.zero, Vector3.forward);
        Assert.That(replacement.bomKind, Is.EqualTo(BOM_KIND.BOM_KIND_BIGBAN),
            "A new bomb type replaces the previous type within that group.");
        Assert.That(replacement.bomAttack, Is.EqualTo(BOM_ATTACK.BOM_ATTACK_THROW),
            "Changing bomb type must not clear the independent drop mode.");

        Object.Destroy(playerObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ItemHudUsesIconsAndTracksTheLocalPlayersActualValues()
    {
        GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        GameStatusHudController hud = canvasObject.AddComponent<GameStatusHudController>();
        hud.ConfigureMode("LOCAL BATTLE");

        GameObject playerObject = new GameObject("Player1", typeof(Animator),
            typeof(Rigidbody));
        playerObject.AddComponent<Player>();
        PlayerBom bomb = playerObject.AddComponent<PlayerBom>();
        PlayerMovement movement = playerObject.AddComponent<PlayerMovement>();
        yield return null;
        hud.RefreshNow();

        Assert.That(canvasObject.transform.Find("ItemStatus/CoreGroup"), Is.Not.Null);
        Assert.That(canvasObject.transform.Find("ItemStatus/AbilityGroup"), Is.Not.Null);
        RectTransform invincibleCell = canvasObject.transform
            .Find("ItemStatus/Invincible") as RectTransform;
        Assert.That(invincibleCell, Is.Not.Null);
        Assert.That(invincibleCell.sizeDelta.x, Is.GreaterThan(100f));
        RectTransform magnetCell = canvasObject.transform
            .Find("ItemStatus/Magnet") as RectTransform;
        Assert.That(magnetCell, Is.Not.Null);
        Assert.That(magnetCell.sizeDelta.x, Is.GreaterThan(100f));
        Assert.That(hud.GetCellValue("Fire"), Is.EqualTo("3 / NO MAX"));
        Assert.That(hud.GetCellValue("Bomb"), Is.EqualTo("3 / 3"));
        Assert.That(hud.GetCellValue("Move"), Is.EqualTo("3 / 7"));
        Assert.That(hud.GetCellValue("Kick"), Is.EqualTo("NOT OWNED"));
        Assert.That(hud.GetCellValue("Invincible"), Is.EqualTo("NONE"));
        Assert.That(hud.GetCellActive("Invincible"), Is.False);
        Assert.That(hud.GetCellValue("Magnet"), Is.EqualTo("NONE"));
        Assert.That(hud.GetCellActive("Magnet"), Is.False);
        Assert.That(hud.GetCellValue("BombType"), Is.EqualTo("NORMAL"));
        Assert.That(hud.GetCellValue("DropMode"), Is.EqualTo("NORMAL"));
        Assert.That(hud.GetCellValue("ThrowSpeed"), Is.EqualTo("INACTIVE"));
        Assert.That(hud.GetCellActive("ThrowSpeed"), Is.False);

        bomb.Request(ReqType.FireUp);
        bomb.Request(ReqType.BomUp);
        bomb.Request(ReqType.BomSpeedUp);
        bomb.Request(ReqType.BomKick);
        bomb.Request(ReqType.ExplodeBom);
        bomb.Request(ReqType.BomAttack);
        movement.SpeedUp();
        hud.RefreshNow();

        Assert.That(hud.GetCellValue("Fire"), Is.EqualTo("4 / NO MAX"));
        Assert.That(hud.GetCellValue("Bomb"), Is.EqualTo("4 / 4"));
        Assert.That(hud.GetCellValue("Move"), Is.EqualTo("4 / 7"));
        Assert.That(hud.GetCellValue("Kick"), Is.EqualTo("OWNED"));
        Assert.That(hud.GetCellMaxed("Kick"), Is.True);
        Assert.That(hud.GetCellValue("BombType"), Is.EqualTo("EXPLODE"));
        Assert.That(hud.GetCellValue("DropMode"), Is.EqualTo("THROW SPD 2 / 5"));
        Assert.That(hud.GetCellValue("ThrowSpeed"), Is.EqualTo("2 / 5"));
        Assert.That(hud.GetCellActive("ThrowSpeed"), Is.True);
        Assert.That(hud.GetCellIconName("BombType"), Does.EndWith("TypeExplode"));
        Assert.That(hud.GetCellIconName("DropMode"), Does.EndWith("ModeThrow"));

        for (int i = 0; i < 5; i++)
        {
            bomb.Request(ReqType.BomSpeedUp);
            movement.SpeedUp();
        }
        bomb.Request(ReqType.FireUp);
        bomb.Request(ReqType.FireUp);
        bomb.Request(ReqType.BomUp);
        bomb.Request(ReqType.BomUp);
        hud.RefreshNow();
        Assert.That(hud.GetCellValue("Fire"), Is.EqualTo("6 / NO MAX"));
        Assert.That(hud.GetCellValue("Bomb"), Is.EqualTo("6 / 6"));
        var deployedBombs = new GameObject[6];
        for (int i = 0; i < deployedBombs.Length; i++)
        {
            deployedBombs[i] = new GameObject("Deployed bomb slot");
            bomb.Add(deployedBombs[i]);
        }
        hud.RefreshNow();
        Assert.That(hud.GetCellValue("Bomb"), Is.EqualTo("0 / 6"));
        Assert.That(hud.GetCellActive("Bomb"), Is.False);
        foreach (GameObject deployed in deployedBombs) Object.DestroyImmediate(deployed);
        hud.RefreshNow();
        Assert.That(hud.GetCellValue("Bomb"), Is.EqualTo("6 / 6"));
        Assert.That(hud.GetCellMaxed("Fire"), Is.False);
        Assert.That(hud.GetCellMaxed("Bomb"), Is.False);
        Assert.That(hud.GetCellValue("Move"), Is.EqualTo("7 / 7 MAX"));
        Assert.That(hud.GetCellMaxed("Move"), Is.True);
        Assert.That(hud.GetCellValue("DropMode"), Is.EqualTo("THROW SPD 5 / 5 MAX"));
        Assert.That(hud.GetCellValue("ThrowSpeed"), Is.EqualTo("5 / 5 MAX"));
        Assert.That(hud.GetCellMaxed("ThrowSpeed"), Is.True);

        PlayerInvincibility shield = playerObject.GetComponent<PlayerInvincibility>();
        shield.Activate(PlayerInvincibility.DefaultDurationSeconds);
        hud.RefreshNow();
        Assert.That(hud.GetCellValue("Invincible"), Is.EqualTo("6s"));
        Assert.That(hud.GetCellActive("Invincible"), Is.True);
        Assert.That(hud.GetCellIconName("Invincible"), Does.EndWith("Invincible"));

        PlayerItemMagnet magnet = playerObject.GetComponent<PlayerItemMagnet>();
        magnet.Activate(PlayerItemMagnet.DefaultDurationSeconds);
        hud.RefreshNow();
        Assert.That(hud.GetCellValue("Magnet"), Is.EqualTo("8s"));
        Assert.That(hud.GetCellActive("Magnet"), Is.True);
        Assert.That(hud.GetCellIconName("Magnet"), Does.EndWith("Magnet"));
        Assert.That(hud.GetCellActive("Invincible"), Is.True,
            "Timed shield and magnet effects must coexist.");

        // Bomb type and drop mode are independent. Each group is exclusive
        // internally, while the selected values from both groups coexist.
        bomb.Request(ReqType.BomMulti);
        hud.RefreshNow();
        Assert.That(hud.GetCellValue("BombType"), Is.EqualTo("EXPLODE"));
        Assert.That(hud.GetCellValue("DropMode"), Is.EqualTo("MULTI"));
        Assert.That(hud.GetCellValue("ThrowSpeed"), Is.EqualTo("INACTIVE"));
        Assert.That(hud.GetCellActive("ThrowSpeed"), Is.False);

        bomb.Request(ReqType.BigBanBom);
        hud.RefreshNow();
        Assert.That(hud.GetCellValue("BombType"), Is.EqualTo("BIG"));
        Assert.That(hud.GetCellValue("DropMode"), Is.EqualTo("MULTI"));
        Assert.That(hud.GetCellIconName("BombType"), Does.EndWith("TypeBig"));
        Assert.That(hud.GetCellIconName("DropMode"), Does.EndWith("ModeMulti"));

        Object.Destroy(playerObject);
        Object.Destroy(canvasObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator TimedInvincibilitySpawnsInEveryModeBlocksDamageAndRestoresVisibility()
    {
        Assert.That(new ItemPathProvider_CpuMode().GetItemPaths()["Item_Invincible"],
            Is.EqualTo("item_invincible"));
        Assert.That(new ItemPathProvider_Tower().GetItemPaths()["Item_Invincible"],
            Is.EqualTo("item_invincible"));
        Assert.That(new ItemPathProvider_Online().GetItemPaths()["Item_Invincible"],
            Is.EqualTo("item_invincible"));
        Assert.That(Resources.Load<GameObject>("item_invincible"), Is.Not.Null);

        GameObject field = new GameObject("Field");
        field.AddComponent<PlayerPowerManager_CpuMode>();
        GameObject canvasObject = Object.Instantiate(
            Resources.Load<GameObject>("CanvasPowerGage"));
        canvasObject.name = "CanvasPowerGage1";
        canvasObject.GetComponent<PowerGage_Slider>().SetPlayerNo(1);

        GameObject playerObject = new GameObject("Player1", typeof(Animator),
            typeof(Rigidbody));
        playerObject.AddComponent<Player>();
        PowerGageIF_CpuMode power = playerObject.AddComponent<PowerGageIF_CpuMode>();
        power.SetCanvasInsID(canvasObject.GetInstanceID());
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.transform.SetParent(playerObject.transform, false);
        Renderer playerPrefabRenderer = Resources.Load<GameObject>("Player")
            .GetComponentInChildren<Renderer>(true);
        Assert.That(playerPrefabRenderer, Is.Not.Null);
        visual.GetComponent<Renderer>().sharedMaterial =
            playerPrefabRenderer.sharedMaterial;

        GameObject controlObject = new GameObject("ItemControlProbe");
        InvincibleItemControlProbe control =
            controlObject.AddComponent<InvincibleItemControlProbe>();
        ItemInvincible item = control.SpawnInvincibilityItem(new Vector3(20f, 2f, 20f));
        Assert.That(item, Is.Not.Null);

        yield return null;
        yield return null;
        Assert.That(power.IsPowerGageReady(), Is.True);
        float initialPower = power.GetCurrentPower();
        Renderer visualRenderer = visual.GetComponent<Renderer>();
        Shader originalShader = visualRenderer.sharedMaterial.shader;
        Texture originalTexture = visualRenderer.sharedMaterial.GetTexture("_MainTex");
        Assert.That(visualRenderer.sharedMaterial.HasProperty("_Color"), Is.False,
            "The production player uses Unlit/Texture, which exposed the old visual bug.");

        item.Reflection(playerObject);
        PlayerInvincibility effect = playerObject.GetComponent<PlayerInvincibility>();
        Assert.That(effect.IsInvincible, Is.True);
        Assert.That(effect.RemainingSeconds,
            Is.GreaterThan(PlayerInvincibility.DefaultDurationSeconds - 0.5f));
        Assert.That(visualRenderer.material.HasProperty("_Color"), Is.True);
        Assert.That(visualRenderer.material.GetColor("_Color").a,
            Is.LessThan(0.7f));
        Assert.That(visualRenderer.material.GetTag("RenderType", false),
            Is.EqualTo("Transparent"));
        Assert.That(effect.CapturedRendererCount, Is.EqualTo(1));
        Assert.That(playerObject.transform.Find("GhostShieldAura"), Is.Not.Null,
            "The shield needs an unmistakable cyan visual around the player.");
        Transform shieldStatus = playerObject.transform.Find("GhostShieldStatus");
        Assert.That(shieldStatus, Is.Not.Null,
            "The active shield must show a readable status above the player.");
        TextMesh shieldStatusText = shieldStatus.GetComponent<TextMesh>();
        Assert.That(shieldStatusText.text, Does.StartWith("INVINCIBLE"));
        Assert.That(shieldStatus.gameObject.activeSelf, Is.True);

        power.SetDamage(1);
        power.SyncSetDamage(1);
        Assert.That(power.GetCurrentPower(), Is.EqualTo(initialPower),
            "Both local and synchronized damage must be ignored while protected.");

        effect.Deactivate();
        Assert.That(effect.IsInvincible, Is.False);
        Assert.That(shieldStatus.gameObject.activeSelf, Is.False);
        Assert.That(visualRenderer.sharedMaterial.shader, Is.EqualTo(originalShader));
        Assert.That(visualRenderer.sharedMaterial.GetTexture("_MainTex"),
            Is.EqualTo(originalTexture));
        power.SetDamage(1);
        Assert.That(power.GetCurrentPower(), Is.EqualTo(initialPower - 1f));

        effect.Activate(1.2f);
        bool sawVisibleFrame = false;
        bool sawHiddenFrame = false;
        for (int sample = 0; sample < 15; sample++)
        {
            yield return new WaitForSecondsRealtime(0.06f);
            sawVisibleFrame |= visualRenderer.enabled;
            sawHiddenFrame |= !visualRenderer.enabled;
        }
        Assert.That(sawVisibleFrame && sawHiddenFrame, Is.True,
            "The real player renderer must visibly blink before expiration.");
        yield return new WaitForSecondsRealtime(0.35f);
        Assert.That(effect.IsInvincible, Is.False,
            "The shield must expire instead of becoming permanent.");
        Assert.That(visualRenderer.enabled, Is.True);
        Assert.That(visualRenderer.sharedMaterial.shader, Is.EqualTo(originalShader));
        Assert.That(visualRenderer.sharedMaterial.GetTexture("_MainTex"),
            Is.EqualTo(originalTexture));

        Object.Destroy(item.gameObject);
        Object.Destroy(controlObject);
        Object.Destroy(playerObject);
        Object.Destroy(canvasObject);
        Object.Destroy(field);
        yield return null;
    }

    [UnityTest]
    public IEnumerator TimedMagnetSpawnsInEveryModePullsVisibleItemsAndRespectsWalls()
    {
        Assert.That(new ItemPathProvider_CpuMode().GetItemPaths()["Item_Magnet"],
            Is.EqualTo("item_invincible"));
        Assert.That(new ItemPathProvider_Tower().GetItemPaths()["Item_Magnet"],
            Is.EqualTo("item_invincible"));
        Assert.That(new ItemPathProvider_Online().GetItemPaths()["Item_Magnet"],
            Is.EqualTo("item_invincible"));

        GameObject controlObject = new GameObject("ItemControlProbe");
        InvincibleItemControlProbe control =
            controlObject.AddComponent<InvincibleItemControlProbe>();
        ItemMagnet pickup = control.SpawnMagnetItem(new Vector3(20f, 2f, 20f));
        Assert.That(pickup, Is.Not.Null);
        Assert.That(pickup.transform.Find("MagnetRedArm"), Is.Not.Null);
        Assert.That(pickup.transform.Find("MagnetBlueArm"), Is.Not.Null);
        Assert.That(pickup.GetComponentsInChildren<Renderer>(true).Length,
            Is.GreaterThanOrEqualTo(6),
            "The ground pickup must show an unmistakable red/blue U magnet.");

        GameObject playerObject = new GameObject("Player1");
        PlayerItemMagnet magnet = playerObject.AddComponent<PlayerItemMagnet>();
        pickup.Reflection(playerObject);
        Assert.That(magnet.IsActive, Is.True);
        Assert.That(magnet.RemainingSeconds,
            Is.GreaterThan(PlayerItemMagnet.DefaultDurationSeconds - 0.5f));

        GameObject nearItemObject = new GameObject("NearItem", typeof(BoxCollider));
        nearItemObject.GetComponent<BoxCollider>().isTrigger = true;
        nearItemObject.AddComponent<ItemInvincible>();
        nearItemObject.transform.position = new Vector3(3f, 0f, 0f);

        GameObject blockedItemObject = new GameObject("BlockedItem", typeof(BoxCollider));
        blockedItemObject.GetComponent<BoxCollider>().isTrigger = true;
        blockedItemObject.AddComponent<ItemInvincible>();
        blockedItemObject.transform.position = new Vector3(0f, 0f, 3f);

        GameObject farItemObject = new GameObject("FarItem", typeof(BoxCollider));
        farItemObject.GetComponent<BoxCollider>().isTrigger = true;
        farItemObject.AddComponent<ItemInvincible>();
        farItemObject.transform.position = new Vector3(6f, 0f, 0f);

        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "SolidBlock";
        wall.transform.position = new Vector3(0f, 0.25f, 1.5f);
        wall.transform.localScale = new Vector3(1f, 1.5f, 0.5f);

        Physics.SyncTransforms();
        Vector3 nearStart = nearItemObject.transform.position;
        Vector3 blockedStart = blockedItemObject.transform.position;
        Vector3 farStart = farItemObject.transform.position;
        for (int frame = 0; frame < 10; frame++) yield return null;

        Assert.That(Vector3.Distance(nearItemObject.transform.position,
            playerObject.transform.position),
            Is.LessThan(Vector3.Distance(nearStart, playerObject.transform.position) - 0.25f));
        Assert.That(Vector3.Distance(blockedItemObject.transform.position, blockedStart),
            Is.LessThan(0.001f),
            "The magnet must not pull an item through a solid block.");
        Assert.That(Vector3.Distance(farItemObject.transform.position, farStart),
            Is.LessThan(0.001f),
            "Items outside the attraction radius must stay in place.");
        Assert.That(magnet.AttractedItemCountLastFrame, Is.GreaterThan(0));

        magnet.Activate(0.05f);
        magnet.Deactivate();
        magnet.Activate(0.05f);
        yield return new WaitForSecondsRealtime(0.08f);
        Assert.That(magnet.IsActive, Is.False,
            "The magnet must expire instead of becoming permanent.");

        Object.Destroy(wall);
        Object.Destroy(farItemObject);
        Object.Destroy(blockedItemObject);
        Object.Destroy(nearItemObject);
        Object.Destroy(playerObject);
        Object.Destroy(pickup.gameObject);
        Object.Destroy(controlObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator OverheadPowerFollowsThePlayerAndPrioritizesTheirReadout()
    {
        GameObject field = new GameObject("Field");
        field.AddComponent<PlayerPowerManager_CpuMode>();
        GameObject cameraObject = new GameObject("TestCamera", typeof(Camera));
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 7f;
        camera.transform.position = new Vector3(0f, 6f, -9f);
        camera.transform.LookAt(Vector3.up);
        GameObject canvas = new GameObject("GameHud", typeof(RectTransform), typeof(Canvas));
        canvas.AddComponent<PlayerPowerOverlay>();

        PowerGageIF local = CreateOverlayTestPlayer<Player>("Local", Vector3.zero, out Canvas localGauge);
        PowerGageIF enemy = CreateOverlayTestPlayer<Player_CpuMode>("Enemy", Vector3.right * 2f,
            out Canvas enemyGauge);
        yield return null;
        yield return null;

        Transform localBadge = canvas.transform.Find("OverheadPower/Power_Local");
        Transform enemyBadge = canvas.transform.Find("OverheadPower/Power_Enemy");
        Assert.That(localGauge.enabled || enemyGauge.enabled, Is.False);
        Assert.That(localBadge.gameObject.activeSelf, Is.True);
        Assert.That(enemyBadge.gameObject.activeSelf, Is.True);
        Text number = localBadge.Find("Value").GetComponent<Text>();
        Assert.That(number.text, Is.EqualTo("5/5"));
        Assert.That(number.raycastTarget, Is.False);
        Assert.That(enemyBadge.Find("Value").GetComponent<Text>().enabled, Is.False);
        float originalScreenX = localBadge.position.x;

        local.transform.position = Vector3.left;
        enemy.transform.position = Vector3.right * 5.5f;
        local.SetDamage(1);
        yield return null;
        yield return null;
        Assert.That(number.text, Is.EqualTo("4/5"));
        Assert.That(localBadge.position.x, Is.LessThan(originalScreenX));
        Assert.That(enemyBadge.gameObject.activeSelf, Is.False);

        enemy.SetDamage(2);
        yield return null;
        yield return null;
        Assert.That(enemyBadge.gameObject.activeSelf, Is.True);
        RectTransform fill = enemyBadge.Find("Bar/Fill") as RectTransform;
        Assert.That(fill.anchorMax.x, Is.EqualTo(0.6f).Within(0.001f));

        enemy.transform.position = local.transform.position;
        yield return null;
        yield return null;
        Assert.That(localBadge.gameObject.activeSelf, Is.True);
        Assert.That(enemyBadge.gameObject.activeSelf, Is.False);
        Object.Destroy(local.gameObject);
        Object.Destroy(enemy.gameObject);
        Object.Destroy(canvas);
        Object.Destroy(localGauge.gameObject);
        Object.Destroy(enemyGauge.gameObject);
        Object.Destroy(cameraObject);
        Object.Destroy(field);
        yield return null;
    }

    private static PowerGageIF CreateOverlayTestPlayer<T>(string name, Vector3 position,
        out Canvas gauge) where T : Player_Base
    {
        GameObject source = Object.Instantiate(Resources.Load<GameObject>("CanvasPowerGage"));
        gauge = source.GetComponent<Canvas>();
        GameObject player = new GameObject(name, typeof(Animator));
        player.transform.position = position;
        player.AddComponent<T>();
        var power = player.AddComponent<PowerGageIF_CpuMode>();
        power.SetCanvasInsID(source.GetInstanceID());
        return power;
    }

    [UnityTest]
    public IEnumerator PowerGaugeShowsPlayerNumberAndExactRemainingPower()
    {
        GameObject canvasObject = Object.Instantiate(
            Resources.Load<GameObject>("CanvasPowerGage"));
        canvasObject.name = "CanvasPowerGage3";
        PowerGage_Slider gauge = canvasObject.GetComponent<PowerGage_Slider>();
        gauge.SetPlayerNo(3);
        gauge.SetPlayerCnt(1);
        yield return null;

        Slider slider = canvasObject.transform.Find("Slider").GetComponent<Slider>();
        slider.maxValue = 8f;
        slider.value = 5f;
        gauge.RefreshReadout();

        Assert.That(gauge.HasPowerReadout, Is.True);
        Assert.That(gauge.PowerReadoutText, Is.EqualTo("P3  POWER  5 / 8"));
        Text readout = slider.transform.Find("PowerReadout").GetComponent<Text>();
        Assert.That(readout.fontStyle, Is.EqualTo(FontStyle.Bold));
        Assert.That(readout.color, Is.EqualTo(Color.white));
        Assert.That(readout.GetComponent<Outline>(), Is.Not.Null);
        Assert.That(slider.fillRect.GetComponent<Image>().color.g,
            Is.GreaterThan(0.85f));

        gauge.SetReadoutPlayerNo(6);
        Assert.That(gauge.PowerReadoutText, Is.EqualTo("P6  POWER  5 / 8"));
        Assert.That(gauge.GetPlayerNo(), Is.EqualTo(3),
            "A CPU's scoreboard number must not change its team color.");

        Object.Destroy(canvasObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SoundPrefabHasClipsAndActuallyRequestsPlayback()
    {
        int previousPreference = PlayerPrefs.GetInt(
            SoundManager.SoundEnabledPreference, 1);
        PlayerPrefs.SetInt(SoundManager.SoundEnabledPreference, 1);
        GameObject soundObject = Object.Instantiate(Resources.Load<GameObject>("SoundManager"));
        SoundManager sound = soundObject.GetComponent<SoundManager>();
        GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        GameStatusHudController hud = canvasObject.AddComponent<GameStatusHudController>();
        yield return null;
        hud.RefreshNow();

        Assert.That(sound.IsAudioReady, Is.True);
        Assert.That(sound.IsSoundEnabled, Is.True);
        Assert.That(hud.AudioButtonText, Is.EqualTo("SOUND ON"));
        AudioSource source = sound.GetComponent<AudioSource>();
        Assert.That(source, Is.Not.Null);
        Assert.That(source.volume, Is.EqualTo(SoundManager.MasterOutputVolume).Within(0.001f));
        Assert.That(SoundManager.DropBombVolumeScale, Is.InRange(0.9f, 1f));
        Assert.That(SoundManager.BlockPlaceVolumeScale, Is.InRange(0.7f, 0.85f));
        Assert.That(SoundManager.GetItemVolumeScale, Is.InRange(0.45f, 0.6f));
        Assert.That(SoundManager.ExplosionVolumeScale, Is.InRange(0.85f, 1f));
        Assert.That(SoundManager.ExplosionImpactVolumeScale, Is.InRange(0.85f, 1f));
        Assert.That(source.isPlaying, Is.False, "Opening the game should be silent.");
        int beforeUnlock = sound.PlayedEffectCount;
        sound.UnlockAudioFromBrowserGesture();
        Assert.That(sound.AudioUnlocked, Is.True);
        Assert.That(sound.AudioUnlockCount, Is.EqualTo(1));
        Assert.That(sound.BrowserAudioGestureCount, Is.EqualTo(1));
        Assert.That(sound.WebAudioContextRunning, Is.True);
        sound.ConfirmBrowserAudioRunning();
        yield return null;
        Assert.That(sound.AudioUnlockCount, Is.EqualTo(1),
            "The async browser confirmation must not unlock a second time.");
        Assert.That(source.isPlaying, Is.False, "Unlocking audio must not play the pickup sound.");
        Assert.That(sound.PlayedEffectCount, Is.EqualTo(beforeUnlock));
        Assert.That(sound.ExplosionLayerCount, Is.EqualTo(2));
        Assert.That(soundObject.GetComponentsInChildren<AudioSource>(true).Length,
            Is.GreaterThanOrEqualTo(3));
        AssertComfortableClip(sound.sDropBomb, "bomb_place_soft", 0.12f, 0.22f);
        AssertComfortableClip(sound.BlockPlaceClip, "block_place_wood", 0.16f, 0.21f);
        AssertComfortableClip(sound.sGetItem, "item_collect_soft", 0.08f, 0.12f);
        Assert.That(SoundManager.GetItemCooldownSeconds, Is.GreaterThanOrEqualTo(sound.sGetItem.length));
        AssertComfortableClip(sound.sExploison, "explosion_soft", 0.45f, 0.65f);
        AssertComfortableClip(sound.ExplosionImpactClip, "explosion_impact_layer", 0.6f, 0.75f);

        int before = sound.PlayedEffectCount;
        Assert.That(sound.PlaySoundEffect("DROPBOMB"), Is.True);
        Assert.That(sound.PlaySoundEffect("DROPBOMB"), Is.False,
            "Rapid bomb placement sounds should not stack into a sharp peak.");
        Assert.That(sound.PlayedEffectCount, Is.EqualTo(before + 1));
        int beforeBlock = sound.PlayedEffectCount;
        Assert.That(sound.PlaySoundEffect("BLOCKPLACE"), Is.True);
        Assert.That(sound.PlaySoundEffect("BLOCKPLACE"), Is.False,
            "Rapid stage block creation should make distinct wooden knocks, not a sharp stack.");
        Assert.That(sound.PlayedEffectCount, Is.EqualTo(beforeBlock + 1));

        Button soundButton = canvasObject.transform
            .Find("StageStatus/SoundToggle").GetComponent<Button>();
        soundButton.onClick.Invoke();
        Assert.That(sound.IsSoundEnabled, Is.False);
        Assert.That(sound.GetComponent<AudioSource>().mute, Is.True);
        Assert.That(hud.AudioButtonText, Is.EqualTo("SOUND OFF"));
        Assert.That(PlayerPrefs.GetInt(SoundManager.SoundEnabledPreference), Is.EqualTo(0));
        Assert.That(sound.PlaySoundEffect("GETITEM"), Is.False);
        Assert.That(sound.PlayedEffectCount, Is.EqualTo(beforeBlock + 1));

        sound.UnlockAudioFromBrowserGesture();
        sound.ConfirmBrowserAudioRunning();
        sound.EnableAudioFromBrowserGesture();
        hud.RefreshNow();
        Assert.That(hud.AudioButtonText, Is.EqualTo("SOUND OFF"));
        Assert.That(PlayerPrefs.GetInt(SoundManager.SoundEnabledPreference), Is.Zero);
        Assert.That(sound.PlaySoundEffect("GETITEM"), Is.False);

        soundButton.onClick.Invoke();
        hud.RefreshNow();
        Assert.That(sound.IsSoundEnabled, Is.True);
        Assert.That(sound.GetComponent<AudioSource>().mute, Is.False);
        Assert.That(hud.AudioButtonText, Is.EqualTo("SOUND ON"));
        Assert.That(PlayerPrefs.GetInt(SoundManager.SoundEnabledPreference), Is.EqualTo(1));
        int beforeItem = sound.PlayedEffectCount;
        Assert.That(sound.PlaySoundEffect("GETITEM"), Is.True);
        Assert.That(sound.PlaySoundEffect("GETITEM"), Is.False,
            "Rapid item pickup sounds should not overlap.");
        Assert.That(sound.PlayedEffectCount, Is.EqualTo(beforeItem + 1));
        Assert.That(sound.PlaySoundEffect("EXPLOISON"), Is.True);
        Assert.That(sound.LastExplosionPitch, Is.InRange(0.93f, 1.07f));
        Assert.That(sound.PlaySoundEffect("EXPLOISON"), Is.False,
            "Simultaneous explosion tiles should share one sound burst.");

        sound.SetSoundEnabled(previousPreference != 0);
        Object.Destroy(canvasObject);
        Object.Destroy(soundObject);
        yield return null;
    }

    private static void AssertComfortableClip(AudioClip clip, string expectedName,
        float minimumLength, float maximumLength)
    {
        Assert.That(clip, Is.Not.Null);
        Assert.That(clip.name, Is.EqualTo(expectedName));
        Assert.That(clip.channels, Is.EqualTo(1));
        Assert.That(clip.length, Is.InRange(minimumLength, maximumLength));

        float[] samples = new float[clip.samples * clip.channels];
        Assert.That(clip.GetData(samples, 0), Is.True);

        float peak = 0f;
        double squareSum = 0d;
        double sampleSum = 0d;
        for (int i = 0; i < samples.Length; i++)
        {
            float absolute = Mathf.Abs(samples[i]);
            if (absolute > peak) peak = absolute;
            squareSum += samples[i] * samples[i];
            sampleSum += samples[i];
        }

        float rms = Mathf.Sqrt((float)(squareSum / samples.Length));
        float dcOffset = Mathf.Abs((float)(sampleSum / samples.Length));
        Assert.That(peak, Is.InRange(0.08f, 0.76f), "Clip must retain safe headroom.");
        Assert.That(rms, Is.InRange(0.01f, 0.30f), "Clip loudness is outside the safe test range.");
        Assert.That(dcOffset, Is.LessThan(0.02f), "Clip has an audible DC offset.");
        Assert.That(Mathf.Abs(samples[0]), Is.LessThan(0.01f));
        Assert.That(Mathf.Abs(samples[samples.Length - 1]), Is.LessThan(0.01f));
    }

    private static void SetPrivateField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, name);
        field.SetValue(target, value);
    }
}
