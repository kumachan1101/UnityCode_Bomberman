using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;

public sealed class ReturnButtonProbe : ButtonClickScript
{
    public int ClickCount { get; private set; }

    public override void LoadGameScene()
    {
        ClickCount++;
    }
}

public class ResponsiveGameUiControllerTests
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
    public IEnumerator AllFourGameModesUseTheSharedResponsiveControls()
    {
        System.Type[] screenTypes =
        {
            typeof(GameSceneScreenManager),
            typeof(GameOnlineScreenManager),
            typeof(GameTowerSceneManager),
            typeof(GameTowerOnlineScreenManager)
        };
        string[] modeNames =
        {
            "LOCAL BATTLE",
            "ONLINE BATTLE",
            "TOWER BATTLE",
            "ONLINE TOWER"
        };

        for (int screenIndex = 0; screenIndex < screenTypes.Length; screenIndex++)
        {
            System.Type screenType = screenTypes[screenIndex];
            GameObject screenObject = new GameObject(screenType.Name);
            BaseScreenManager screen = (BaseScreenManager)screenObject.AddComponent(screenType);
            InvokeInitializeCanvas(screen);
            GameObject canvas = GetCurrentCanvas(screen);
            yield return null;

            Assert.That(canvas.GetComponent<ResponsiveGameUiController>(), Is.Not.Null,
                screenType.Name);
            TouchGestureInputController gestureInput =
                canvas.GetComponent<TouchGestureInputController>();
            Assert.That(gestureInput, Is.Not.Null, screenType.Name);
            GameStatusHudController statusHud =
                canvas.GetComponent<GameStatusHudController>();
            Assert.That(statusHud, Is.Not.Null, screenType.Name);
            Assert.That(statusHud.StageTextValue, Does.Contain(modeNames[screenIndex]),
                screenType.Name);
            Assert.That(canvas.transform.Find("StageStatus"), Is.Not.Null, screenType.Name);
            Assert.That(canvas.transform.Find("ItemStatus"), Is.Not.Null, screenType.Name);
            AssertScaler(canvas.GetComponent<CanvasScaler>(), screenType.Name);

            RectTransform joystick = canvas.transform.Find("JoystickPlayer") as RectTransform;
            RectTransform bomb = canvas.transform.Find("bom") as RectTransform;
            Assert.That(joystick.anchorMin, Is.EqualTo(Vector2.zero), screenType.Name);
            Assert.That(joystick.sizeDelta,
                Is.EqualTo(ResponsiveGameUiController.MovementJoystickSize), screenType.Name);
            Assert.That(joystick.anchoredPosition.x, Is.GreaterThan(0f), screenType.Name);
            Assert.That(joystick.Find("MoveLabel"), Is.Not.Null,
                screenType.Name + " joystick has a readable MOVE label");
            Assert.That(joystick.Find("Handle").GetComponent<Graphic>().color.r,
                Is.GreaterThan(0.9f), screenType.Name + " joystick handle is bright");
            Assert.That(bomb.gameObject.activeSelf, Is.False,
                screenType.Name + " uses field taps instead of a redundant bomb button");
            Assert.That(gestureInput.GestureModeEnabled, Is.True,
                screenType.Name + " uses reliable direct pointer input by default");

            gestureInput.SetGestureMode(true);
            CanvasGroup gestureJoystick = joystick.GetComponent<CanvasGroup>();
            CanvasGroup gestureBomb = bomb.GetComponent<CanvasGroup>();
            Assert.That(gestureJoystick.alpha, Is.EqualTo(1f),
                screenType.Name + " gesture joystick stays visible");
            Assert.That(gestureJoystick.interactable, Is.True,
                screenType.Name + " joystick accepts UI pointer events as a fallback");
            Assert.That(gestureJoystick.blocksRaycasts, Is.True,
                screenType.Name + " joystick receives browser drag events");
            Assert.That(gestureBomb.alpha, Is.EqualTo(0f),
                screenType.Name + " redundant bomb button stays hidden");
            Assert.That(gestureBomb.interactable, Is.False,
                screenType.Name + " hidden bomb button cannot intercept field taps");
            Vector2 shortThumbResponse = JoystickController.ShapeMovement(
                Vector2.right * 0.12f);
            Assert.That(shortThumbResponse.magnitude,
                Is.GreaterThanOrEqualTo(JoystickController.MinimumOutputMagnitude),
                screenType.Name + " short thumb movement gets an immediate arcade response");
            RectTransform handle = joystick.Find("Handle") as RectTransform;
            float handleHomeX = handle.anchoredPosition.x;
            joystick.GetComponent<JoystickController>()
                .SetGestureMoveVector(Vector2.right);
            Assert.That(handle.anchoredPosition.x, Is.GreaterThan(handleHomeX),
                screenType.Name + " joystick handle shows the accepted direction");
            JoystickController pointerJoystick =
                joystick.GetComponent<JoystickController>();
            Vector2 rightEdge = RectTransformUtility.WorldToScreenPoint(null,
                joystick.TransformPoint(joystick.rect.center + Vector2.right * 60f));
            pointerJoystick.OnPointerDown(new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = rightEdge,
                pointerId = 12
            });
            pointerJoystick.SetGestureMoveVector(Vector2.zero);
            Assert.That(pointerJoystick.GetMoveVector().x, Is.GreaterThan(0.2f),
                screenType.Name + " UI hold wins over a duplicate zero raw pointer");
            Assert.That(JoystickController.SharedMoveVector.x, Is.GreaterThan(0.2f),
                screenType.Name + " active Canvas publishes input to every player");
            pointerJoystick.OnPointerUp(new UnityEngine.EventSystems.PointerEventData(null)
            {
                pointerId = 13
            });
            Assert.That(pointerJoystick.HasActiveUiPointer, Is.True,
                screenType.Name + " a second finger does not release the joystick");
            pointerJoystick.ReconcileUiPointer(new[] { 13 });
            Assert.That(pointerJoystick.HasActiveUiPointer, Is.False);
            Assert.That(pointerJoystick.GetMoveVector(), Is.EqualTo(Vector3.zero),
                screenType.Name + " a missed pointer-up cannot keep the joystick captured");
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null,
                joystick.TransformPoint(joystick.rect.center));
            pointerJoystick.OnPointerDown(new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = center
            });
            Assert.That(pointerJoystick.HasActiveUiPointer, Is.True);
            pointerJoystick.SetGestureMoveVector(Vector2.right);
            Assert.That(pointerJoystick.HasActiveUiPointer, Is.False,
                screenType.Name + " a lost zero UI pointer cannot block raw touch movement");
            Assert.That(pointerJoystick.GetMoveVector().x, Is.GreaterThan(0.2f));
            pointerJoystick.ResetPointerState();
            Assert.That(pointerJoystick.GetMoveVector(), Is.EqualTo(Vector3.zero));
            Assert.That(JoystickController.SharedMoveVector, Is.EqualTo(Vector3.zero));
            Assert.That(joystick.gameObject.activeSelf, Is.True,
                screenType.Name + " movement input remains connected");
            gestureInput.SetGestureMode(false);
            Assert.That(joystick.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f),
                screenType.Name + " legacy joystick");

            Object.Destroy(canvas);
            Object.Destroy(screenObject);
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator GaugesAndReturnButtonUseLargeSafeAnchoredLayout()
    {
        GameSceneScreenManager screen =
            new GameObject("Screen under test").AddComponent<GameSceneScreenManager>();
        InvokeInitializeCanvas(screen);
        GameObject mainCanvas = GetCurrentCanvas(screen);
        ResponsiveGameUiController responsive =
            mainCanvas.GetComponent<ResponsiveGameUiController>();

        GameObject returnCanvas = Object.Instantiate(
            Resources.Load<GameObject>("GameEndCanvas_Local"));
        GameObject playerGaugeObject = Object.Instantiate(
            Resources.Load<GameObject>("CanvasPowerGage"));
        GameObject towerGaugeObject = Object.Instantiate(
            Resources.Load<GameObject>("CanvasPowerGageTower"));
        playerGaugeObject.GetComponent<PowerGage_Slider>().SetPlayerCnt(1);
        towerGaugeObject.GetComponent<PowerGage_Slider>().SetPlayerCnt(1);
        yield return null;
        responsive.RefreshLayout();

        RectTransform returnButton = returnCanvas.transform.Find("ReturnTitle") as RectTransform;
        RectTransform playerGauge = playerGaugeObject.transform.Find("Slider") as RectTransform;
        RectTransform towerGauge = towerGaugeObject.transform.Find("Slider") as RectTransform;

        AssertScaler(returnCanvas.GetComponent<CanvasScaler>(), "ReturnTitle");
        AssertScaler(playerGaugeObject.GetComponent<CanvasScaler>(), "player gauge");
        AssertScaler(towerGaugeObject.GetComponent<CanvasScaler>(), "tower gauge");
        Assert.That(returnButton.anchorMin, Is.EqualTo(new Vector2(0.5f, 1f)));
        Assert.That(returnButton.sizeDelta,
            Is.EqualTo(ResponsiveGameUiController.ReturnButtonSize));
        Assert.That(returnButton.anchoredPosition.y, Is.LessThan(0f));
        Assert.That(playerGauge.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
        Assert.That(towerGauge.anchorMin, Is.EqualTo(Vector2.one));
        Assert.That(playerGauge.sizeDelta,
            Is.EqualTo(ResponsiveGameUiController.PowerGaugeSize));
        Assert.That(towerGauge.sizeDelta.x,
            Is.EqualTo(ResponsiveGameUiController.PowerGaugeSize.x * 0.78f).Within(0.01f));
        Assert.That(towerGauge.sizeDelta.y,
            Is.EqualTo(ResponsiveGameUiController.PowerGaugeSize.y * 0.82f).Within(0.01f));
        Assert.That(playerGauge.anchoredPosition.x, Is.GreaterThan(0f));
        Assert.That(towerGauge.anchoredPosition.x, Is.LessThan(0f));
        Assert.That(ResponsiveGameUiController.PowerGaugeSize.x *
            ResponsiveGameUiController.PowerGaugeSize.y,
            Is.GreaterThanOrEqualTo(300f * 42f * 2f),
            "Power gauges should have at least twice their old visible area.");
    }

    [UnityTest]
    public IEnumerator CompactLayoutAvoidsOverlapAndLeavesUnrelatedCanvasesAlone()
    {
        GameSceneScreenManager screen =
            new GameObject("Screen under test").AddComponent<GameSceneScreenManager>();
        InvokeInitializeCanvas(screen);
        ResponsiveGameUiController responsive =
            GetCurrentCanvas(screen).GetComponent<ResponsiveGameUiController>();

        GameObject unrelated = new GameObject("Unrelated Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        CanvasScaler unrelatedScaler = unrelated.GetComponent<CanvasScaler>();
        unrelatedScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        unrelatedScaler.referenceResolution = new Vector2(333f, 444f);
        responsive.RefreshLayout();
        yield return null;

        Assert.That(unrelatedScaler.uiScaleMode,
            Is.EqualTo(CanvasScaler.ScaleMode.ConstantPixelSize));
        Assert.That(unrelatedScaler.referenceResolution,
            Is.EqualTo(new Vector2(333f, 444f)));

        float compactGaugeTop = InvokePrivateLayoutMargin("GetPowerGaugeTopMargin", 650f);
        float compactTowerBottom = InvokePrivateLayoutMargin("GetTowerActionBottomMargin", 650f);
        float wideGaugeTop = InvokePrivateLayoutMargin("GetPowerGaugeTopMargin", 1280f);
        float wideTowerBottom = InvokePrivateLayoutMargin("GetTowerActionBottomMargin", 1280f);
        float veryNarrowGaugeWidth = InvokePrivateLayoutMargin("GetPowerGaugeWidth", 500f);
        Assert.That(compactGaugeTop,
            Is.EqualTo(ResponsiveGameUiController.TopGaugeMargin));
        Assert.That(compactTowerBottom,
            Is.GreaterThan(ResponsiveGameUiController.MovementJoystickSize.y));
        Assert.That(wideGaugeTop, Is.LessThan(ResponsiveGameUiController.ReturnButtonSize.y));
        Assert.That(wideTowerBottom,
            Is.LessThan(ResponsiveGameUiController.MovementJoystickSize.y));
        Assert.That(wideTowerBottom, Is.GreaterThanOrEqualTo(
            GameStatusHudController.StatusPanelBottomMargin +
            GameStatusHudController.StatusPanelHeight +
            GameStatusHudController.PanelGap));
        Assert.That(veryNarrowGaugeWidth,
            Is.LessThan(ResponsiveGameUiController.PowerGaugeSize.x));
        Assert.That(veryNarrowGaugeWidth * 2f + 64f, Is.LessThanOrEqualTo(500f));

        Vector2 desktop = ResponsiveGameUiController.ReferenceResolution;
        Vector4 noInsets = Vector4.zero;
        Vector2 joystick = ResponsiveGameUiController.CalculateBottomCornerPosition(
            desktop, ResponsiveGameUiController.MovementJoystickSize, noInsets, false);
        Vector3 desktopLane = ResponsiveGameUiController.CalculateStatusPanelLane(
            desktop, noInsets);
        float statusLeft = desktopLane.x - desktopLane.z * 0.5f;
        Assert.That(joystick.x + ResponsiveGameUiController.MovementJoystickSize.x * 0.5f,
            Is.LessThanOrEqualTo(statusLeft - ResponsiveGameUiController.BottomLaneGap + 0.01f),
            "Prominent joystick must stay outside the status panel.");

        Vector2 browserCanvas = new Vector2(1089f, 847f);
        Vector3 browserLane = ResponsiveGameUiController.CalculateStatusPanelLane(
            browserCanvas, noInsets);
        float browserScale = ResponsiveGameUiController.CalculateBottomControlScale(
            browserCanvas, noInsets);
        Vector2 browserJoystick = ResponsiveGameUiController.CalculateBottomCornerPosition(
            browserCanvas, ResponsiveGameUiController.MovementJoystickSize * browserScale,
            noInsets, false);
        float browserStatusLeft = browserLane.x - browserLane.z * 0.5f;
        Assert.That(browserStatusLeft -
            (browserJoystick.x + ResponsiveGameUiController.MovementJoystickSize.x *
             browserScale * 0.5f),
            Is.GreaterThanOrEqualTo(ResponsiveGameUiController.BottomLaneGap - 0.01f));

        float browserGaugeWidth = InvokePrivateLayoutMargin(
            "GetPowerGaugeWidth", browserCanvas.x);
        float browserCenterWidth = ResponsiveGameUiController.CalculateTopCenterHudWidth(
            browserCanvas, noInsets);
        Assert.That(browserGaugeWidth * ResponsiveGameUiController.PowerGaugeSize.y,
            Is.GreaterThanOrEqualTo(300f * 42f * 2f),
            "Each top-grid gauge keeps at least twice its former visible area.");
        Vector2 crowdedGauge = ResponsiveGameUiController.CalculatePowerGaugeSize(
            browserCanvas.x, 9);
        Assert.That(crowdedGauge.x, Is.LessThan(browserGaugeWidth));
        Assert.That(crowdedGauge.y,
            Is.LessThan(ResponsiveGameUiController.PowerGaugeSize.y));
        Assert.That(crowdedGauge.y, Is.GreaterThanOrEqualTo(42f));
        Assert.That(ResponsiveGameUiController.TopGaugeMargin + browserGaugeWidth,
            Is.LessThanOrEqualTo((browserCanvas.x - browserCenterWidth) * 0.5f -
                                 ResponsiveGameUiController.GaugeGap + 0.01f));
        Rect landscapeViewport = MainCameraController.CalculateStageOverviewViewport(
            16f / 9f, 8);
        Rect portraitViewport = MainCameraController.CalculateStageOverviewViewport(
            9f / 16f, 8);
        Assert.That(landscapeViewport.height, Is.GreaterThan(portraitViewport.height),
            "Landscape rotation should automatically enlarge the whole-stage view.");
    }

    [UnityTest]
    public IEnumerator OnlineModesUseTheNetworkAwareReturnButton()
    {
        BaseScreenManager[] onlineScreens =
        {
            new GameObject("GameOnline screen").AddComponent<GameOnlineScreenManager>(),
            new GameObject("GameTowerOnline screen").AddComponent<GameTowerOnlineScreenManager>()
        };

        foreach (BaseScreenManager screen in onlineScreens)
        {
            screen.InitializeScreen();
            yield return null;
            ButtonClickScript_Online onlineButton =
                Object.FindObjectOfType<ButtonClickScript_Online>();
            Assert.That(onlineButton, Is.Not.Null, screen.GetType().Name);
            Assert.That(Object.FindObjectsOfType<ButtonClickScript_Online>().Length,
                Is.EqualTo(1), "Only one return handler may respond to a tap.");
            Assert.That(onlineButton, Is.InstanceOf<Photon.Realtime.IOnEventCallback>(),
                screen.GetType().Name);
            RectTransform returnControl =
                (RectTransform)onlineButton.transform.Find("ReturnTitle");
            Assert.That(returnControl.GetComponentInChildren<Text>().text,
                Is.EqualTo("BACK TO MENU"));
            Assert.That(returnControl.rect.height,
                Is.EqualTo(ResponsiveGameUiController.OnlineReturnButtonSize.y));
            Assert.That(Object.FindObjectOfType<ButtonClickScript_CpuMode>(), Is.Null,
                screen.GetType().Name);

            foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>())
                Object.Destroy(canvas.gameObject);
            yield return null;
        }

        Assert.That(ButtonClickScript_Online.ReturnTitleEventCode,
            Is.Not.EqualTo(MasterClientNotificationManager.NotificationEventCode));
    }

    [TestCase(320, 480, 0, 0)]
    [TestCase(390, 844, 0, 34)]
    [TestCase(844, 390, 44, 22)]
    [TestCase(480, 320, 25, 0)]
    [TestCase(1440, 900, 0, 0)]
    public void OnlineRoomsStayBelowTheHeaderAndInsideTheSafeArea(
        int width, int height, int leftInset, int bottomInset)
    {
        float scale = Mathf.Sqrt(width * height / (1280f * 720f));
        Rect safeArea = new Rect(leftInset / scale, bottomInset / scale,
            (width - leftInset) / scale, (height - bottomInset) / scale);
        float headerBottom = safeArea.yMax - GameStatusHudController.StagePanelTopMargin -
            ResponsiveGameUiController.OnlineReturnButtonSize.y -
            GameStatusHudController.PanelGap - GameStatusHudController.StagePanelHeight;

        Rect status = RoomListUI.CalculateControlRect(safeArea, -1, 3);
        Assert.That(status.yMax, Is.LessThan(headerBottom));
        for (int slot = 0; slot < 3; slot++)
        {
            Rect room = RoomListUI.CalculateControlRect(safeArea, slot, 3);
            Assert.That(room.width * scale, Is.GreaterThanOrEqualTo(44f));
            Assert.That(room.height * scale, Is.GreaterThanOrEqualTo(40f));
            Assert.That(room.xMin, Is.GreaterThan(safeArea.xMin));
            Assert.That(room.xMax, Is.LessThan(safeArea.xMax));
            Assert.That(room.yMin, Is.GreaterThan(safeArea.yMin));
            Assert.That(room.yMax, Is.LessThan(status.yMin));
            for (int other = 0; other < slot; other++)
                Assert.That(room.Overlaps(RoomListUI.CalculateControlRect(safeArea, other, 3)),
                    Is.False);
        }

        Rect waitingRoom = RoomListUI.CalculateControlRect(safeArea, 0, 1);
        Assert.That(waitingRoom.center.x, Is.EqualTo(safeArea.center.x).Within(0.01f));
    }

    [TestCase(320, 480, 0, 0, 0, 0)]
    [TestCase(390, 844, 0, 0, 34, 34)]
    [TestCase(844, 390, 44, 44, 0, 21)]
    [TestCase(480, 320, 25, 0, 0, 0)]
    [TestCase(1440, 900, 0, 0, 0, 0)]
    public void OpponentListStaysInTheSafeLeftLane(
        int width, int height, int left, int right, int top, int bottom)
    {
        var screenSize = new Vector2(width, height);
        float scale = Mathf.Sqrt(width * height / (1280f * 720f));
        Vector2 canvasSize = screenSize / scale;
        Vector4 safe = ResponsiveGameUiController.CalculateSafeInsets(canvasSize, screenSize,
            Rect.MinMaxRect(left, bottom, width - right, height - top));
        Rect panel = GameStatusHudController.CalculateOpponentPanelBounds(canvasSize, safe);
        float centerWidth = Mathf.Min(360f,
            ResponsiveGameUiController.CalculateTopCenterHudWidth(canvasSize, safe));
        float headerLeft = (canvasSize.x + safe.x - safe.y - centerWidth) * 0.5f;
        float bottomControlTop = safe.w + 34f + ResponsiveGameUiController.MovementJoystickSize.y;

        Assert.That(panel.xMin, Is.GreaterThan(safe.x));
        Assert.That(panel.xMax, Is.LessThan(headerLeft));
        Assert.That(panel.yMax, Is.LessThan(canvasSize.y - safe.z));
        Assert.That(panel.yMin, Is.GreaterThan(bottomControlTop));
        Assert.That(panel.width * scale, Is.GreaterThanOrEqualTo(88f));
    }

    [Test]
    public void PortraitAndLandscapeSafeAreasKeepBottomControlsVisible()
    {
        AssertBottomControlsInsideSafeArea(
            new Vector2(653f, 1413f),
            new Vector2(390f, 844f),
            new Rect(0f, 34f, 390f, 776f));
        AssertBottomControlsInsideSafeArea(
            new Vector2(1412f, 652f),
            new Vector2(844f, 390f),
            new Rect(44f, 21f, 756f, 348f));
    }

    [UnityTest]
    public IEnumerator ReturnButtonInvokesItsRuntimeHandlerExactlyOnce()
    {
        GameObject root = new GameObject("Return canvas", typeof(RectTransform));
        GameObject child = new GameObject("ReturnTitle",
            typeof(RectTransform), typeof(Image), typeof(Button));
        child.transform.SetParent(root.transform, false);
        ReturnButtonProbe probe = root.AddComponent<ReturnButtonProbe>();
        yield return null;

        Button button = child.GetComponent<Button>();
        Assert.That(button.interactable, Is.True);
        button.onClick.Invoke();
        button.onClick.Invoke();
        Assert.That(probe.ClickCount, Is.EqualTo(1));
    }

    [Test]
    public void WebGLPostprocessorAddsRotationResizeAndSafeAreaSupport()
    {
        const string html = @"<!DOCTYPE html>
<html><head>
    <meta charset=""utf-8"">
</head><body><script>
      if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent)) {

        var meta = document.createElement('meta');
        meta.name = 'viewport';
        meta.content = 'width=device-width, height=device-height, initial-scale=1.0, user-scalable=no, shrink-to-fit=yes';
        document.getElementsByTagName('head')[0].appendChild(meta);
        container.className = ""unity-mobile"";
        canvas.style.width = window.innerWidth + 'px';
        canvas.style.height = window.innerHeight + 'px';
        unityShowBanner('WebGL builds are not supported on mobile devices.');
      }
</script></body></html>";

        string result = ResponsiveWebGLPostprocessor.MakeIndexResponsive(html);
        string css = ResponsiveWebGLPostprocessor.MakeStyleResponsive("body { margin: 0; }");

        Assert.That(result, Does.Contain("viewport-fit=cover"));
        Assert.That(result, Does.Contain("orientationchange"));
        Assert.That(result, Does.Contain("window.visualViewport"));
        Assert.That(result, Does.Contain(
            "config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, 1.5)"));
        Assert.That(result, Does.Contain("resumeBombermanWebAudio"));
        Assert.That(result, Does.Contain("window.bombermanUnityAudioContext"));
        Assert.That(result, Does.Contain("bombermanEffectAudioContext"));
        Assert.That(result, Does.Contain("new AudioContextClass()"));
        Assert.That(result, Does.Contain("context.resume()"));
        Assert.That(result, Does.Contain("UnlockAudioFromBrowserGesture"));
        Assert.That(result, Does.Not.Contain("EnableAudioFromBrowserGesture"));
        Assert.That(result, Does.Contain("bombermanPlayWebEffect"));
        Assert.That(result, Does.Contain("Browser WAV effects loaded"));
        Assert.That(result, Does.Contain("Audio/bomb_place_soft.wav"));
        Assert.That(result, Does.Contain("Audio/item_collect_soft.wav?v=2"));
        Assert.That(result, Does.Contain("effectId === 2 ? 1 : 1.25"));
        Assert.That(result, Does.Contain("Audio/explosion_soft.wav"));
        Assert.That(result, Does.Contain("ConfirmBrowserAudioRunning"));
        Assert.That(result, Does.Contain("pointerdown"));
        Assert.That(result, Does.Contain("pointerup"));
        Assert.That(result, Does.Contain("touchend"));
        Assert.That(result, Does.Contain("bombermanSetWebSoundEnabled"));
        Assert.That(result, Does.Contain("navigator.audioSession.type"));
        Assert.That(result, Does.Contain("bombermanAudioNeedsRecovery"));
        Assert.That(result, Does.Not.Contain("audio-unlock-button"));
        Assert.That(result, Does.Contain("公開日: " + ResponsiveWebGLPostprocessor.PublicReleaseDate));
        Assert.That(result, Does.Contain("v" + ResponsiveWebGLPostprocessor.PublicVersion));
        Assert.That(result, Does.Contain("canvas.focus"));
        Assert.That(result, Does.Contain("c.appendChild(r)"));
        Assert.That(css, Does.Contain(".unity-mobile #release-info"));
        Assert.That(css, Does.Not.Contain("#release-info { display: none; }"));
        Assert.That(result, Does.Contain("effect=' + effectId"));
        Assert.That(ResponsiveWebGLPostprocessor.BrowserAudioFileNames,
            Is.EquivalentTo(new[]
            {
                "bomb_place_soft.wav",
                "item_collect_soft.wav",
                "explosion_soft.wav"
            }));
        Assert.That(result, Does.Not.Contain("WebGL builds are not supported on mobile devices"));
        Assert.That(css, Does.Contain("safe-area-inset-left"));
        Assert.That(css, Does.Contain("touch-action: none"));
        Assert.That(css, Does.Not.Contain("#audio-unlock-button"));
        Assert.That(ResponsiveWebGLPostprocessor.MakeIndexResponsive(result), Is.EqualTo(result));
        Assert.That(ResponsiveWebGLPostprocessor.MakeStyleResponsive(css), Is.EqualTo(css));
    }

    [Test]
    public void TitleButtonsUseOnePortraitColumnAndTwoLandscapeColumns()
    {
        Vector2 portraitCanvas = new Vector2(653f, 1413f);
        Vector4 portraitInsets = new Vector4(0f, 0f, 57f, 57f);
        Vector2 portraitSize = ResponsiveTitleUiController.CalculateButtonSize(
            portraitCanvas, portraitInsets, true);
        Vector2[] portraitPositions = new Vector2[4];
        for (int index = 0; index < portraitPositions.Length; index++)
            portraitPositions[index] = ResponsiveTitleUiController.CalculateButtonPosition(
                index, portraitCanvas, portraitInsets, portraitSize, true);

        foreach (Vector2 position in portraitPositions)
            Assert.That(position.x, Is.EqualTo(0f).Within(0.01f));
        Assert.That(portraitPositions[0].y, Is.GreaterThan(portraitPositions[1].y));
        Assert.That(portraitPositions[1].y, Is.GreaterThan(portraitPositions[2].y));
        Assert.That(portraitPositions[2].y, Is.GreaterThan(portraitPositions[3].y));
        foreach (Vector2 position in portraitPositions)
        {
            Assert.That(position.x - portraitSize.x * 0.5f,
                Is.GreaterThanOrEqualTo(-portraitCanvas.x * 0.5f + portraitInsets.x));
            Assert.That(position.x + portraitSize.x * 0.5f,
                Is.LessThanOrEqualTo(portraitCanvas.x * 0.5f - portraitInsets.y));
        }

        Vector2 landscapeCanvas = new Vector2(1412f, 652f);
        Vector4 landscapeInsets = new Vector4(74f, 74f, 35f, 35f);
        Vector2 landscapeSize = ResponsiveTitleUiController.CalculateButtonSize(
            landscapeCanvas, landscapeInsets, false);
        Vector2 local = ResponsiveTitleUiController.CalculateButtonPosition(
            0, landscapeCanvas, landscapeInsets, landscapeSize, false);
        Vector2 towerLocal = ResponsiveTitleUiController.CalculateButtonPosition(
            1, landscapeCanvas, landscapeInsets, landscapeSize, false);
        Vector2 online = ResponsiveTitleUiController.CalculateButtonPosition(
            2, landscapeCanvas, landscapeInsets, landscapeSize, false);
        Assert.That(local.x, Is.GreaterThan(towerLocal.x));
        Assert.That(local.y, Is.EqualTo(towerLocal.y));
        Assert.That(local.y, Is.GreaterThan(online.y));
    }

    private static void InvokeInitializeCanvas(BaseScreenManager screen)
    {
        typeof(BaseScreenManager).GetMethod("InitializeCanvas",
            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, null);
    }

    private static GameObject GetCurrentCanvas(BaseScreenManager screen)
    {
        return (GameObject)typeof(BaseScreenManager).GetField("currentCanvas",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
    }

    private static void AssertScaler(CanvasScaler scaler, string context)
    {
        Assert.That(scaler.uiScaleMode,
            Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize), context);
        Assert.That(scaler.referenceResolution,
            Is.EqualTo(ResponsiveGameUiController.ReferenceResolution), context);
        Assert.That(scaler.screenMatchMode,
            Is.EqualTo(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight), context);
        Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(0.5f), context);
    }

    private static float InvokePrivateLayoutMargin(string methodName, float availableWidth)
    {
        return (float)typeof(ResponsiveGameUiController).GetMethod(methodName,
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { availableWidth });
    }

    private static void AssertBottomControlsInsideSafeArea(Vector2 canvasSize,
        Vector2 screenSize, Rect safeArea)
    {
        Vector4 insets = ResponsiveGameUiController.CalculateSafeInsets(
            canvasSize, screenSize, safeArea);
        Vector2 joystick = ResponsiveGameUiController.CalculateBottomCornerPosition(
            canvasSize, ResponsiveGameUiController.MovementJoystickSize, insets, false);
        AssertRectInsideSafeArea(joystick,
            ResponsiveGameUiController.MovementJoystickSize, canvasSize, insets, "joystick");
    }

    private static void AssertRectInsideSafeArea(Vector2 center, Vector2 size,
        Vector2 canvasSize, Vector4 insets, string context)
    {
        Assert.That(center.x - size.x * 0.5f, Is.GreaterThanOrEqualTo(insets.x), context);
        Assert.That(center.x + size.x * 0.5f,
            Is.LessThanOrEqualTo(canvasSize.x - insets.y), context);
        Assert.That(center.y - size.y * 0.5f, Is.GreaterThanOrEqualTo(insets.w), context);
        Assert.That(center.y + size.y * 0.5f,
            Is.LessThanOrEqualTo(canvasSize.y - insets.z), context);
    }
}
