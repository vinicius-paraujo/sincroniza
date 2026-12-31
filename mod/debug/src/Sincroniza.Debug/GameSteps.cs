using Sincroniza.Core.Visuals;
using System;
using System.Globalization;
using System.Linq;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Steps;

namespace Sincroniza.Debug;

/// <summary>
/// The actions available to scenario files. Each action is one small step class.
/// </summary>
public static class GameSteps
{
    public static StepCatalog Catalog(Func<double> clock, string outputFolder)
    {
        return new StepCatalog()
            .AddSessionSteps(clock, outputFolder)
            .AddMovementSteps(outputFolder)
            .AddFightSteps(outputFolder)
            .AddCombatSteps(outputFolder)
            .AddSpectatingSteps()
            .AddWorldSteps(outputFolder)
            .AddBenchSteps(outputFolder)
            .AddVisualSteps(outputFolder)
            .AddTracingSteps(outputFolder);
    }

    private static StepCatalog AddSessionSteps(this StepCatalog catalog, Func<double> clock, string outputFolder) => catalog
        .Add("waitForMenu", _ => new WaitForMenuStep())
        .Add("loadSave", spec => new LoadSaveStep(Int(spec, "slot")))
        .Add("wait", spec => new WaitStep(Number(spec, "seconds"), clock))
        .Add("leaveWorld", spec => new LeaveWorldStep(Flag(spec, "stopHosting")))
        .Add("resetSession", spec => new ResetSessionStep(Flag(spec, "host")))
        .Add("hostServer", spec => new HostServerStep(Int(spec, "slot"), spec.Arg("username"), Flag(spec, "newGame"), Optional(spec, "port"), Flag(spec, "byRoom"), Flag(spec, "keepChoices")))
        .Add("chooseHosting", spec => new ChooseHostingStep(Flag(spec, "byRoom"), Flag(spec, "pvp")))
        .Add("hostServerFails", spec => new HostServerFailsStep(Int(spec, "slot"), spec.Arg("username"), spec.Arg("reason")))
        .Add("occupyHostPort", _ => new HostPortStep(true))
        .Add("releaseHostPort", _ => new HostPortStep(false))
        .Add("failNextConnection", _ => new FailNextConnectionStep())
        .Add("loseResumeAnswer", spec => new LoseResumeAnswerStep((float)Number(spec, "retryDelay")))
        .Add("dropRoomDescriptions", spec => new DropRoomDescriptionsStep(Int(spec, "count")))
        .Add("joinServer", spec => new JoinServerStep(Optional(spec, "address"), spec.Arg("username"), Optional(spec, "key")))
        .Add("connectObservingSave", spec => new ConnectObservingSaveStep(spec.Arg("username"), spec.Arg("port")))
        .Add("enterAfterConnect", spec => new EnterAfterConnectStep(Int(spec, "slot")))
        .Add("observeSync", _ => new ObserveSyncStep())
        .Add("expectEnteredWithoutSave", _ => new ExpectEnteredWithoutSaveStep())
        .Add("handOver", _ => new HandOverStep())
        .Add("armNextLoad", spec => new ArmNextLoadStep(Int(spec, "slot"),
            List(spec, "falseFields").ToDictionary(field => field, _ => false),
            Numbers(spec, "intFields"),
            spec.Arg("scene"), List(spec, "forget"), spec.Arg("gate")))
        .Add("disconnect", _ => new DisconnectStep())
        .Add("expectConnected", spec => new ExpectConnectedStep(Int(spec, "others"), Flag(spec, "inRoom")))
        .Add("forceHandover", spec => new ForceHandoverStep(outputFolder, Int(spec, "seed"),
            Optional(spec, "min") == null ? 1.5 : Number(spec, "min"), Optional(spec, "max") == null ? 4.5 : Number(spec, "max"),
            Optional(spec, "count") == null ? 1000 : Int(spec, "count"), Optional(spec, "object"), Optional(spec, "fsm"), List(spec, "states"),
            Optional(spec, "burst") == null ? 0 : Int(spec, "burst"), Optional(spec, "pause") == null ? 0 : Number(spec, "pause"),
            Optional(spec, "startAfter")))
        .Add("stopHandovers", _ => new StopHandoversStep())
        .Add("silenceConnection", spec => new ConnectionSilenceStep((float)Number(spec, "seconds"), Optional(spec, "host"), Flag(spec, "allowDrop"), Optional(spec, "target")))
        .Add("packetLoss", spec => new PacketLossStep(Number(spec, "percent"), Flag(spec, "server"), Flag(spec, "loopback")))
        .Add("enterReconnection", _ => new ReconnectionKeyStep())
        .Add("signal", spec => new SignalStep(SignalPath(outputFolder, spec.Arg("name")), false))
        .Add("waitForSignal", spec => new SignalStep(SignalPath(outputFolder, spec.Arg("name")), true));

    private static StepCatalog AddMovementSteps(this StepCatalog catalog, string outputFolder) => catalog
        .Add("approachPlayer", spec => new ApproachPlayerStep(spec.Arg("boss")))
        .Add("leaveRoom", spec => new LeaveRoomStep(spec.Arg("direction"), (float)Number(spec, "seconds")))
        .Add("walk", spec => new WalkStep(spec.Arg("direction"), (float)Number(spec, "seconds"), Flag(spec, "through")))
        .Add("expectWaitingAt", spec => new ExpectWaitingAtStep(Optional(spec, "fight")))
        .Add("expectHeroNear", spec => new ExpectHeroNearStep((float)Number(spec, "x"), (float)Number(spec, "y"), (float)Number(spec, "tolerance")))
        .Add("placeKnight", spec => new PlaceKnightStep((float)Number(spec, "x"), (float)Number(spec, "y")))
        .Add("recordWaysOut", spec => new RecordWaysOutStep())
        .Add("expectInsideGates", _ => new ExpectInsideGatesStep())
        .Add("goToScene", spec => new GoToSceneStep(spec.Arg("scene"), spec.Arg("gate"), Optional(spec, "anchor"), Optional(spec, "from")))
        .Add("moveHeroTo", spec => new MoveHeroToStep(spec.Arg("target"), float.Parse(Optional(spec, "offsetX") ?? "0", CultureInfo.InvariantCulture)))
        .Add("freeKnight", _ => new FreeKnightStep())
        .Add("placeNear", spec => Optional(spec, "beside") == null ? new PlaceNearStep(spec.Arg("object")) : new PlaceNearStep(spec.Arg("object"), (float)Number(spec, "beside")))
        .Add("goTo", spec => new GoToStep(spec.Arg("route"), Optional(spec, "minY") == null ? (float?)null : (float)Number(spec, "minY"), Optional(spec, "untilWait")))
        .Add("breakPhysics", spec => new BreakPhysicsStep(spec.Arg("kind")))
        .Add("placeInCameraLock", _ => new PlaceInCameraLockStep());

    private static StepCatalog AddFightSteps(this StepCatalog catalog, string outputFolder) => catalog
        .Add("expectCountdown", spec => new ExpectCountdownStep(spec.Arg("number")))
        .Add("releasedDamage", spec => new ReleasedDamageStep(spec.Arg("boss")))
        .Add("expectInFightArea", spec => new ExpectInFightAreaStep(spec.Arg("fight"), Optional(spec, "near"),
            float.Parse(Optional(spec, "within") ?? "0", CultureInfo.InvariantCulture)))
        .Add("setWayOut", spec => new SetWayOutStep(spec.Arg("fight"), spec.Arg("side"), spec.Arg("file")))
        .Add("touchStart", spec => new TouchStartStep(spec.Arg("how"), spec.Arg("target"), Optional(spec, "fsm"), Optional(spec, "state"), Optional(spec, "event"), List(spec, "gates")))
        .Add("joinPeer", _ => new JoinPeerStep())
        .Add("enterEncounter", spec => new EnterEncounterStep(spec.Arg("object"), spec.Arg("fsm"), float.Parse(Optional(spec, "offsetY") ?? "0", CultureInfo.InvariantCulture)))
        .Add("expectEncounter", spec => new ExpectEncounterStep(spec.Arg("object"), spec.Arg("fsm"), spec.Arg("state")))
        .Add("expectBattleGates", spec => new ExpectBattleGatesStep(Flag(spec, "closed"), List(spec, "objects")))
        .Add("leaveEncounterWait", _ => new LeaveEncounterWaitStep())
        .Add("dashDuringCountdown", _ => new DashDuringCountdownStep())
        .Add("defeatEncounter", spec => new DefeatEncounterStep(spec.Arg("object"), spec.Arg("fsm"), spec.Arg("end"), Optional(spec, "everyEnemy") == "true"))
        .Add("indicatorShow", spec => new DriveIndicatorStep("Show", Int(spec, "waiting"), Int(spec, "required")))
        .Add("indicatorStart", _ => new DriveIndicatorStep("FightStarting"))
        .Add("placeForTargeting", spec => new TargetingPlacementStep(spec.Arg("boss"), (float)Number(spec, "offset")))
        .Add("fightFsm", spec => new FightFsmStep(spec.Arg("object"), spec.Arg("fsm"), Optional(spec, "event"), Optional(spec, "state")))
        .Add("expectFsmBool", spec => new ExpectFsmBoolStep(spec.Arg("object"), spec.Arg("fsm"), spec.Arg("variable"), Flag(spec, "value")))
        .Add("expectItemGone", spec => new ExpectItemGoneStep(spec.Arg("object"), Optional(spec, "finalState")))
        .Add("spawnShopItem", spec => new SpawnShopItemStep(spec.Arg("state")))
        .Add("driveFsm", spec => new DriveFsmStep(spec.Arg("object"), spec.Arg("fsm"), spec.Arg("state"), Optional(spec, "variables")))
        .Add("expectHeroControl", _ => new ExpectHeroControlStep())
        .Add("cutVine", spec => new CutVineStep(spec.Arg("object")))
        .Add("expectVineLanded", spec => new ExpectVineLandedStep(spec.Arg("object")))
        .Add("expectModLog", spec => new ExpectModLogStep(spec.Arg("text"), Flag(spec, "absent")))
        .Add("expectFsmState", spec => new ExpectFsmStateStep(spec.Arg("object"), spec.Arg("fsm"), List(spec, "states")))
        .Add("moveBehindWalker", spec => new MoveBehindWalkerStep(spec.Arg("walker"), (float)Number(spec, "distance")))
        .Add("expectWalkerFacesRemote", spec => new ExpectWalkerFacesRemoteStep(spec.Arg("walker")))
        .Add("expectFsmLeaves", spec => new ExpectFsmLeavesStep(spec.Arg("object"), spec.Arg("fsm"), List(spec, "states")))
        .Add("hitBoss", spec => new HitBossStep(spec.Arg("boss"), Flag(spec, "held"), spec.Arg("fsm"), spec.Arg("readyState")))
        .Add("challengeBoss", spec => new ChallengeBossStep(Flag(spec, "reject")))
        .Add("dreamNailBoss", spec => new DreamNailBossStep(spec.Arg("object")))
        .Add("walkReversePath", spec => new WalkReversePathStep(spec.Arg("fight"), Optional(spec, "until") == "area"))
        .Add("expectFightActive", spec => new ExpectFightActiveStep(spec.Arg("fight"), Flag(spec, "active")))
        .Add("prepareBossWorld", spec => new PrepareBossWorldStep(List(spec, "scenes"), List(spec, "falseFields"), Numbers(spec, "intFields"), Flag(spec, "server")))
        .Add("expectFightWait", spec => new ExpectFightWaitStep(outputFolder, spec.Arg("fight"), spec.Arg("boss"), spec.Arg("fsm"), spec.Arg("kind"), Flag(spec, "moves"), Optional(spec, "restState")))
        .Add("expectWaitPoint", _ => new ExpectWaitPointStep())
        .Add("observeSceneHost", _ => new ObserveSceneHostStep())
        .Add("expectSceneHost", spec => new ExpectSceneHostStep(Flag(spec, "value")))
        .Add("serverRooms", _ => new ServerRoomsStep())
        .Add("clientRoom", _ => new ClientRoomStep())
        .Add("expectEnemyTarget", spec => new ExpectEnemyTargetStep(spec.Arg("enemy"), spec.Arg("expected"),
            Optional(spec, "hold") == null ? 0 : (float)Number(spec, "hold"),
            Optional(spec, "within") == null ? 0 : (float)Number(spec, "within")))
        .Add("assertBossTarget", spec => new AssertBossTargetStep(spec.Arg("object"), spec.Arg("fsm"),
            spec.Arg("state"), spec.Arg("expected"), Optional(spec, "remoteStatus")));

    private static StepCatalog AddCombatSteps(this StepCatalog catalog, string outputFolder) => catalog
        .Add("recordEnemy", spec => new RecordEnemyStep(spec.Arg("enemy")))
        .Add("expectEnemy", spec => new ExpectEnemyStep(spec.Arg("enemy"), spec.Arg("kind"), Optional(spec, "value") == null ? 0 : Int(spec, "value")))
        .Add("nailStrike", spec => new NailStrikeStep(spec.Arg("enemy"), Optional(spec, "ready")))
        .Add("strikeDamage", spec => new StrikeDamageStep(spec.Arg("enemy"), Int(spec, "damage")))
        .Add("recordDamage", spec => new RecordDamageStep(spec.Arg("enemy")))
        .Add("expectDamageShare", spec => new ExpectDamageShareStep(Int(spec, "players"), List(spec, "kinds"), outputFolder, List(spec, "refused")))
        .Add("expectBalancedFor", spec => new ExpectBalancedForStep(Int(spec, "players")))
        .Add("strikePlayer", spec => new StrikePlayerStep((float)Number(spec, "seconds")))
        .Add("expectHurt", spec => new ExpectHurtStep(Flag(spec, "hurt"), (float)Number(spec, "seconds")))
        .Add("nailSwings", spec => new NailSwingsStep(spec.Arg("enemy"), Int(spec, "count"), Flag(spec, "shut")))
        .Add("castSpell", spec => new CastSpellStep(spec.Arg("enemy")))
        .Add("traceDrawing", spec => new TraceDrawingStep(List(spec, "names"), (float)Number(spec, "seconds"), outputFolder))
        .Add("traceColliders", spec => new TraceCollidersStep(spec.Arg("enemy"), (float)Number(spec, "seconds"), outputFolder))
        .Add("stayBeside", spec => new StayBesideStep(spec.Arg("enemy"), (float)Number(spec, "seconds"),
            float.Parse(Optional(spec, "gap") ?? "1", CultureInfo.InvariantCulture)))
        .Add("collectGeo", _ => new CollectGeoStep())
        .Add("nailProbe", spec => new NailProbeStep(outputFolder, spec.Arg("case"), spec.Arg("phase")))
        .Add("expectNoEnemies", spec => new ExpectNoEnemiesStep(float.Parse(Optional(spec, "seconds") ?? "0", CultureInfo.InvariantCulture), Flag(spec, "record")))
        .Add("die", _ => new DieStep())
        .Add("expectNoDeath", _ => new ExpectNoDeathStep())
        .Add("keepInvincible", spec => new KeepInvincibleStep(!string.Equals(Optional(spec, "value"), "false", StringComparison.OrdinalIgnoreCase)))
        .Add("killEnemies", spec => new KillEnemiesStep(spec.Arg("prefix"), (float)Number(spec, "seconds"), spec.Arg("controller"), spec.Arg("watched"), Flag(spec, "onlyFighting")))
        .Add("dieToEnemy", spec => new DieToEnemyStep(spec.Arg("enemy")))
        .Add("fatalHit", _ => new FatalHitStep())
        .Add("fatalSpike", spec => new FatalSpikeStep(spec.Arg("target")))
        .Add("expectGeoCounterShown", spec => new ExpectGeoCounterShownStep(Flag(spec, "shown")))
        .Add("expectGeoDisplay", spec => new ExpectGeoDisplayStep(Int(spec, "value")))
        .Add("defeatBoss", spec => new DefeatBossStep(spec.Arg("boss")))
        .Add("strikeUntilEnd", spec => new StrikeUntilEndStep(spec.Arg("bodies"), Optional(spec, "fsm"), Optional(spec, "resumeAfter"), Optional(spec, "forSeconds") == null ? 0f : (float)Number(spec, "forSeconds")))
        .Add("nailFight", spec => new NailFightStep(spec.Arg("boss")))
        .Add("aimedNail", spec => new AimedNailStep(spec.Arg("boss"), Optional(spec, "every") == "true"));

    private static StepCatalog AddSpectatingSteps(this StepCatalog catalog) => catalog
        .Add("setSpectator", spec => new SetSpectatorStep(Flag(spec, "keepLayer")))
        .Add("observeCamera", spec => new ObserveCameraStep(spec.Arg("label")))
        .Add("driveCameraLocks", _ => new DriveCameraLocksStep())
        .Add("assertShade", spec => new AssertShadeStep(spec.Arg("expected")))
        .Add("recoverShade", _ => new RecoverShadeStep())
        .Add("watchedPlayer", spec => new WatchedPlayerStep(spec.Arg("username"), Direction(Optional(spec, "switch")), Optional(spec, "switch") == "seek"))
        .Add("combatStatus", spec => new CombatStatusStep(spec.Arg("status")))
        .Add("assertSpectator", spec => new AssertSpectatorStep(spec.Arg("expected")));

    private static StepCatalog AddWorldSteps(this StepCatalog catalog, string outputFolder) => catalog
        .Add("grant", spec => new GrantStep(spec.Arg("item")))
        .Add("recordPlayerData", spec => new RecordPlayerDataStep(List(spec, "fields")))
        .Add("walkStrikeGeoRock", spec => new WalkStrikeGeoRockStep(spec.Arg("object")))
        .Add("shieldGeoRock", spec => new ShieldGeoRockStep(spec.Arg("object")))
        .Add("shareCoins", spec => new ShareCoinsStep(SignalPath(outputFolder, spec.Arg("name")), int.Parse(Optional(spec, "minimum") ?? "1", CultureInfo.InvariantCulture)))
        .Add("expectSharedCoins", spec => new ExpectSharedCoinsStep(SignalPath(outputFolder, spec.Arg("name"))))
        .Add("expectNoCoins", _ => new ExpectNoCoinsStep())
        .Add("walkStrikeChest", spec => new WalkStrikeChestStep(spec.Arg("object")))
        .Add("collectCoins", spec => new CollectCoinsStep(spec.Arg("part")))
        .Add("markCoinLedger", _ => new MarkCoinLedgerStep())
        .Add("expectCoinLedger", spec => new ExpectCoinLedgerStep(Int(spec, "worth")))
        .Add("shareGeo", spec => new ShareGeoStep(SignalPath(outputFolder, spec.Arg("name"))))
        .Add("expectSharedGeo", spec => new ExpectSharedGeoStep(SignalPath(outputFolder, spec.Arg("name"))))
        .Add("expectGeoRock", spec => new ExpectGeoRockStep(spec.Arg("object"), spec.Arg("state")))
        .Add("changeCurrency", spec => new ChangeCurrencyStep(spec.Arg("field"), int.Parse(spec.Arg("amount"), CultureInfo.InvariantCulture)))
        .Add("expectPlayerInt", spec => new ExpectPlayerIntStep(spec.Arg("field"), int.Parse(spec.Arg("value"), CultureInfo.InvariantCulture)))
        .Add("nativePayment", spec => new NativePaymentStep(spec.Arg("kind"), Int(spec, "amount"), spec.Arg("expected")))
        .Add("shopPayment", spec => new ShopPaymentStep(Int(spec, "amount"), spec.Arg("stock"), Flag(spec, "accepted")))
        .Add("expectPlayerDataDelta", spec => new PlayerDataDeltaStep(spec.Arg("field"), int.Parse(spec.Arg("delta"), CultureInfo.InvariantCulture)))
        .Add("expectPlayerBool", spec => new PlayerBoolStep(spec.Arg("field"), Flag(spec, "value")))
        .Add("addMapMarker", _ => new AddMapMarkerStep())
        .Add("expectMapMarker", _ => new ExpectMapMarkerStep())
        .Add("setSceneState", spec => new SetSceneStateStep(spec.Arg("scene"), spec.Arg("id"), Flag(spec, "value")))
        .Add("expectSceneState", spec => new ExpectSceneStateStep(spec.Arg("scene"), spec.Arg("id"), Flag(spec, "value")))
        .Add("saveGame", _ => new SaveGameStep())
        .Add("setRoomObject", spec => new SetRoomObjectStep(spec.Arg("object"), Flag(spec, "value")))
        .Add("expectRoomObject", spec => new ExpectRoomObjectStep(spec.Arg("object"), Flag(spec, "value")))
        .Add("breakWall", spec => new BreakWallStep(spec.Arg("object")))
        .Add("expectWallBroken", spec => new ExpectWallBrokenStep(spec.Arg("object")))
        .Add("setPlayerBool", spec => new SetPlayerBoolStep(spec.Arg("field"), Flag(spec, "value")))
        .Add("resetSceneState", spec => new ResetSceneStateStep(spec.Arg("scene"), List(spec, "ids")))
        .Add("recordObject", spec => new RecordObjectStep(spec.Arg("object")))
        .Add("expectEntityCopy", spec => new ExpectEntityCopyStep(spec.Arg("object"), Flag(spec, "clone")))
        .Add("shareObject", spec => new ShareObjectStep(spec.Arg("object"), SignalPath(outputFolder, spec.Arg("name"))))
        .Add("expectObjectAtShared", spec => new ExpectObjectAtSharedStep(spec.Arg("object"), SignalPath(outputFolder, spec.Arg("name"))))
        .Add("expectObjectMoved", spec => new ExpectObjectMovedStep(spec.Arg("object"), (float)Number(spec, "distance")))
        .Add("delayWalletReplies", spec => new DelayWalletRepliesStep((float)Number(spec, "seconds"), Flag(spec, "disconnect")));

    private static StepCatalog AddBenchSteps(this StepCatalog catalog, string outputFolder) => catalog
        .Add("sitOnBench", spec => new SitOnBenchStep((float)Number(spec, "offset")))
        .Add("getUp", _ => new GetUpStep())
        .Add("expectSeat", spec => new ExpectSeatStep(int.Parse(spec.Arg("seat"), CultureInfo.InvariantCulture)))
        .Add("assertSeatStable", spec => new ExpectSeatStep(int.Parse(spec.Arg("seat"), CultureInfo.InvariantCulture), true))
        .Add("traceBenchSeats", spec => new TraceBenchSeatsStep(outputFolder, Flag(spec, "ignoreInput")))
        .Add("delaySeatReplies", spec => new DelaySeatRepliesStep((float)Number(spec, "seconds")))
        .Add("expectRemoteSeat", spec => new ExpectRemoteSeatStep(spec.Arg("username"), int.Parse(spec.Arg("seat"), CultureInfo.InvariantCulture)))
        .Add("expectBenchCapacity", spec => new ExpectBenchCapacityStep(Int(spec, "count")))
        .Add("poseAtBench", spec => new PoseAtBenchStep(spec.Arg("clip"), (float)Number(spec, "offset"), Flag(spec, "faceRight")));

    private static StepCatalog AddVisualSteps(this StepCatalog catalog, string outputFolder) => catalog
        .Add("setLanguage", spec => new SetLanguageStep(spec.Arg("code")))
        .Add("cleanCapture", _ => new CleanCaptureStep())
        .Add("screenshot", spec => new ScreenshotStep(outputFolder, spec.Arg("name"), Optional(spec, "scale") == null ? 1 : int.Parse(Optional(spec, "scale"), System.Globalization.CultureInfo.InvariantCulture)))
        .Add("uiMenu", spec => new UiMenuStep(spec.Arg("method")))
        .Add("backgroundCapture", spec => new BackgroundCaptureStep(outputFolder, spec.Arg("name")))
        .Add("holdQuickMap", spec => new HoldQuickMapStep(Flag(spec, "hold")))
        .Add("skinOption", spec => new SkinOptionStep(Flag(spec, "automatic")))
        .Add("forgetSkin", spec => new ForgetSkinStep(Skin(spec, "visual")))
        .Add("unlistSkin", spec => new UnlistSkinStep(Skin(spec, "visual")))
        .Add("skinSiteDown", spec => new SkinSiteDownStep(Flag(spec, "down")))
        .Add("dropSprint", spec => new DropSprintStep(Skin(spec, "visual")))
        .Add("hudLayout", spec => new HudLayoutStep(outputFolder))
        .Add("assertSprintFallback", spec => new SprintFallbackStep(Skin(spec, "visual")))
        .Add("skinRequests", spec => new SkinRequestsStep(spec.Arg("kind")))
        .Add("skinDownloaded", spec => new SkinDownloadedStep(Skin(spec, "visual")))
        .Add("menuStyle", spec => new MenuStyleStep(int.Parse(spec.Arg("index"), System.Globalization.CultureInfo.InvariantCulture)))
        .Add("visualMenu", spec => new VisualMenuStep(spec.Arg("kind"), Skin(spec, "visual")))
        .Add("expectHud", spec => new ExpectHudStep(Skin(spec, "hud")))
        .Add("expectVisual", spec => new ExpectVisualStep(Skin(spec, "visual"), Optional(spec, "username")))
        .Add("previewMultiplayerMenu", spec => new PreviewMultiplayerMenuStep(spec.Arg("state")))
        .Add("feedback", spec => new FeedbackStep(spec.Arg("kind")))
        .Add("menuEvent", spec => new MenuEventStep(spec.Arg("kind"), spec.Arg("expected")))
        .Add("assertVisualLayout", _ => new VisualLayoutStep())
        .Add("assertPauseCursors", _ => new PauseCursorStep())
        .Add("assertVisualRenderer", _ => new VisualRendererStep(outputFolder))
        .Add("visualContinuity", spec => new VisualContinuityStep(outputFolder, Flag(spec, "verify")))
        .Add("visualNetwork", spec => new VisualNetworkStep(outputFolder, spec.Arg("kind"),
            Optional(spec, "visual") == null ? SkinChoice.Default : Skin(spec, "visual")))
        .Add("listAudioClips", spec => new ListAudioClipsStep(spec.Arg("contains")))
        .Add("spriteFrame", spec => new SpriteFrameStep(spec.Arg("clip"), Int(spec, "frame")))
        .Add("dumpAtlas", spec => new DumpAtlasStep(outputFolder, spec.Arg("clip")));

    private static StepCatalog AddTracingSteps(this StepCatalog catalog, string outputFolder) => catalog
        .Add("httpsProbe", spec => new HttpsProbeStep(spec.Arg("origin")))
        .Add("describeObject", spec => new DescribeObjectStep(spec.Arg("object")))
        .Add("flightCollection", spec => new FlightCollectionStep(Flag(spec, "value")))
        .Add("flightRecorder", spec => new FlightRecorderStep(spec.Arg("kind"), Optional(spec, "peers") == null ? 2 : Int(spec, "peers"), outputFolder, Optional(spec, "reason")))
        .Add("watchHandovers", spec => new HandoverWatchStep(outputFolder, List(spec, "bosses"), Optional(spec, "stopAfter") == null ? 0f : (float)Number(spec, "stopAfter")))
        .Add("handoverVerdict", spec => new HandoverVerdictStep(Flag(spec, "fail"), List(spec, "require")))
        .Add("measureFrames", spec => new MeasureFramesStep((float)Number(spec, "seconds")))
        .Add("recordFrames", spec => new RecordFramesStep(outputFolder, spec.Arg("name"), (float)Number(spec, "seconds"), Optional(spec, "fps") == null ? 30 : Int(spec, "fps")))
        .Add("surveyEnemies", spec => new SurveyEnemiesStep(List(spec, "kinds"), List(spec, "parts"), (float)Number(spec, "seconds"),
            SignalPath(outputFolder, spec.Arg("name")), Optional(spec, "reference")))
        .Add("compareEnemies", spec => new CompareEnemiesStep(SignalPath(outputFolder, spec.Arg("mine")),
            SignalPath(outputFolder, spec.Arg("theirs")), Optional(spec, "reference"), List(spec, "parts"), List(spec, "logicParts"),
            List(spec, "require"), (float)Number(spec, "tolerance")))
        .Add("showHitboxes", spec => new ShowHitboxesStep(!Flag(spec, "hide")))
        .Add("expectHitboxes", spec => new ExpectHitboxesStep(Flag(spec, "host")))
        .Add("handoverSnapshot", spec => new HandoverSnapshotStep(outputFolder, spec.Arg("case"), spec.Arg("phase"), Flag(spec, "probe")))
        .Add("traceModLog", _ => new TraceModLogStep(outputFolder))
        .Add("traceScenes", _ => new TraceScenesStep(outputFolder))
        .Add("traceFsmStates", spec => new TraceFsmStatesStep(outputFolder, List(spec, "objects")))
        .Add("traceScreen", _ => new TraceScreenStep(outputFolder))
        .Add("markSpawnBaseline", _ => new MarkSpawnBaselineStep())
        .Add("surveySpawns", spec => new SurveySpawnsStep(outputFolder, spec.Arg("copy"), (float)Number(spec, "seconds")))
        .Add("traceDeaths", _ => new TraceDeathsStep(outputFolder))
        .Add("traceEvents", spec => new TraceEventsStep(outputFolder, Optional(spec, "names")))
        .Add("surveyPersistentFsms", spec => new SurveyPersistentFsmsStep(outputFolder, Int(spec, "first"), Int(spec, "last")))
        .Add("countObjects", spec => new CountObjectsStep(outputFolder, spec.Arg("name")))
        .Add("observeFsm", spec => new ObserveFsmStep(spec.Arg("object"), spec.Arg("fsm")))
        .Add("surveyCoverage", spec => new SurveyCoverageStep(outputFolder, spec.Arg("copy"), Optional(spec, "phase"), Flag(spec, "policy"),
            Optional(spec, "within") == null ? 3f : (float)Number(spec, "within"),
            Optional(spec, "registered")?.Split(',').Select(kind => kind.Trim()).ToArray()))
        .Add("moveToFarthestEnemy", _ => new MoveToFarthestEnemyStep())
        .Add("surveyTemplateMachines", spec => new SurveyTemplateMachinesStep(outputFolder))
        .Add("regressionHandover", spec => new RegressionHandoverStep(spec.Arg("fight"), outputFolder, Int(spec, "seed")))
        .Add("regressionDialogue", _ => new RegressionDialogueStep(outputFolder))
        .Add("regressionPlace", spec => new RegressionPlaceStep(spec.Arg("fight"), spec.Arg("role"), Optional(spec, "trigger"),
            Optional(spec, "shiftX") == null ? 0f : (float)Number(spec, "shiftX")))
        .Add("regressionFight", spec => new RegressionFightStep(spec.Arg("fight"), outputFolder, (float)Number(spec, "limit"), List(spec, "bosses"), List(spec, "pickups")))
        .Add("recordRound", spec => new RecordRoundStep(outputFolder, spec.Arg("copy"), spec.Arg("boss"), spec.Arg("fsm")))
        .Add("traceBoss", spec => new TraceBossStep(outputFolder, spec.Arg("boss"), spec.Arg("fsm"), float.Parse(spec.Arg("seconds"), CultureInfo.InvariantCulture)));

    private static string SignalPath(string outputFolder, string name) =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(outputFolder), "targeting.signals", name);

    private static int Direction(string side) => side == "left" ? -1 : side == "right" ? 1 : 0;

    private static int Int(StepSpec spec, string name)
    {
        if (!int.TryParse(spec.Arg(name), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
        {
            throw new ScenarioException($"Step '{spec.Action}' needs a whole number for '{name}'.");
        }

        return value;
    }

    /// <summary>A skin as "3/2", or a bare number for its first variant; "0" is the game's knight.</summary>
    private static SkinChoice Skin(StepSpec spec, string name)
    {
        if (!SkinChoice.TryParse(spec.Arg(name), out SkinChoice choice))
            throw new ArgumentException($"{spec.Action}: {name} must be a skin such as 3 or 3/2, not '{spec.Arg(name)}'.");
        return choice;
    }

    private static string Optional(StepSpec spec, string name) =>
        spec.Args != null && spec.Args.TryGetValue(name, out string value) ? value : null;

    private static bool Flag(StepSpec spec, string name) =>
        spec.Args != null && spec.Args.TryGetValue(name, out string value)
            && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private static string[] List(StepSpec spec, string name) =>
        spec.Args != null && spec.Args.TryGetValue(name, out string value) && !string.IsNullOrEmpty(value)
            ? value.Split(',').Select(item => item.Trim()).ToArray()
            : new string[0];

    // "name=value, name=value", for save fields that hold whole numbers.
    private static System.Collections.Generic.Dictionary<string, int> Numbers(StepSpec spec, string name) =>
        List(spec, name).ToDictionary(pair => pair.Split('=')[0].Trim(), pair =>
        {
            string[] parts = pair.Split('=');
            if (parts.Length != 2 || !int.TryParse(parts[1].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
            {
                throw new ScenarioException($"Step '{spec.Action}' needs '{name}' as name=number pairs, got '{pair}'.");
            }

            return value;
        });

    private static double Number(StepSpec spec, string name)
    {
        if (!double.TryParse(spec.Arg(name), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
        {
            throw new ScenarioException($"Step '{spec.Action}' needs a number for '{name}'.");
        }

        return value;
    }
}
