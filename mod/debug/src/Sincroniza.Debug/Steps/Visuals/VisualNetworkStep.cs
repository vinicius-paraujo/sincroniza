using Sincroniza.Core.Visuals;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Hkmp.Api.Client;
using Sincroniza.Client.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sincroniza.Debug.Steps;

public sealed class VisualNetworkStep : IStep
{
    private readonly string _folder, _kind;
    private readonly SkinChoice _visual;
    private VisualNetworkProbe _probe;
    public VisualNetworkStep(string folder, string kind, SkinChoice visual) { _folder = folder; _kind = kind; _visual = visual; }
    public string Description => $"network visual check: {_kind}, choice {_visual}";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        if (client == null) return StepResult.Waiting("waiting for the visual client");
        if (_kind == "choose") { client.Choose(_visual); return StepResult.Succeeded(); }
        if (_kind == "trace")
        {
            var host = new GameObject("Debug Visual Network Trace");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<VisualNetworkTrace>().Begin(_folder, client);
            return StepResult.Succeeded();
        }
        VisualNetworkTrace trace = Object.FindObjectOfType<VisualNetworkTrace>();
        if (_kind == "stop") { Object.Destroy(trace); return StepResult.Succeeded(); }
        if (_kind == "assert") return trace != null && trace.RemoteSamples > 0 && trace.Failures == 0
            && trace.DashSamples > 0 && trace.SprintSamples > 0 && trace.Entries >= 2
            ? StepResult.Succeeded($"{trace.RemoteSamples} remote samples; {trace.Entries} body entries; {trace.PendingSamples} samples awaiting a choice; no texture or material isolation failures")
            : StepResult.Failed($"remote samples {trace?.RemoteSamples}, failures {trace?.Failures}, entries {trace?.Entries}, dash {trace?.DashSamples}, sprint {trace?.SprintSamples}");
        // A pair that only plays the clips once: no reentry, so one body entry is enough. It judges the rendered
        // frames; the sample taken as the body enters the scene comes before any skin reaches it.
        if (_kind == "assertSprint") return trace != null && trace.RemoteSamples > 0 && trace.RenderFailures == 0 && trace.SprintSamples > 0
            ? StepResult.Succeeded($"{trace.RemoteSamples} remote samples, {trace.SprintSamples} of them sprinting; no rendered texture or material isolation failures ({trace.Failures - trace.RenderFailures} on entry)")
            : StepResult.Failed($"remote samples {trace?.RemoteSamples}, rendered failures {trace?.RenderFailures}, sprint {trace?.SprintSamples}");
        if (_probe == null)
        {
            if (HeroController.instance == null) return StepResult.Waiting("waiting for the knight");
            _probe = HeroController.instance.gameObject.AddComponent<VisualNetworkProbe>();
            _probe.Begin();
        }
        return _probe.Done ? StepResult.Succeeded("complete clips sent through the native animation controller") : StepResult.Waiting("playing networked body animations");
    }
}

public sealed class VisualNetworkProbe : MonoBehaviour
{
    private static readonly MethodInfo NativePlay = typeof(HeroAnimationController).GetMethod("Play", BindingFlags.Instance | BindingFlags.NonPublic);
    public bool Done { get; private set; }
    public void Begin() => StartCoroutine(Run());
    private IEnumerator Run()
    {
        HeroController hero = HeroController.instance;
        tk2dSpriteAnimator animator = GetComponent<tk2dSpriteAnimator>();
        HeroAnimationController controller = GetComponent<HeroAnimationController>();
        Rigidbody2D physics = hero.GetComponent<Rigidbody2D>();
        bool kinematic = physics.isKinematic;
        hero.RelinquishControl();
        hero.StopAnimationControl();
        physics.velocity = Vector2.zero;
        physics.isKinematic = true;
        // Separate the bodies in captures without introducing movement input or collision-dependent timing.
        hero.transform.position += new Vector3(2f, 0f, 0f);
        try
        {
            foreach (string name in new[] { "Idle", "Run", "Turn", "Dash", "Dash To Idle", "Sprint", "Idle" })
            {
                NativePlay.Invoke(controller, new object[] { name });
                GetComponent<SpriteFlash>().FlashShadowRecharge();
                yield return new WaitForSeconds(animator.GetClipByName(name).Duration + 0.1f);
            }
            Done = true;
        }
        finally
        {
            physics.isKinematic = kinematic;
            hero.StartAnimationControl();
            hero.RegainControl();
        }
    }
}

public sealed class VisualNetworkTrace : MonoBehaviour
{
    private VisualDriver _client;
    private StreamWriter _writer;
    private string _folder;
    private readonly HashSet<string> _captured = new HashSet<string>();
    public int Failures { get; private set; }
    public int RenderFailures { get; private set; }
    public int RemoteSamples { get; private set; }
    public int PendingSamples { get; private set; }
    public int Entries { get; private set; }
    public int DashSamples { get; private set; }
    public int SprintSamples { get; private set; }
    public void Begin(string folder, VisualDriver client)
    {
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 0;
        Application.targetFrameRate = 30;
        Directory.CreateDirectory(folder);
        _folder = folder;
        _client = client;
        _writer = new StreamWriter(Path.Combine(folder, "network-rendering.csv")) { AutoFlush = true };
        _writer.WriteLine("frame,phase,player,body,choice,known,clip,textureMatches,materialIsolated");
        HkmpMenu.Find().ClientManager.PlayerEnterSceneEvent += Enter;
        StartCoroutine(SampleFrames());
    }
    private void Enter(Hkmp.Api.Client.IClientPlayer player)
    {
        Entries++;
        Sample(player, "entry");
    }
    private IEnumerator SampleFrames()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            if (InputHandler.Instance?.inputActions != null) InputHandler.Instance.inputActions.Enabled = false;
            foreach (IClientPlayer player in HkmpMenu.Find().ClientManager.Players)
                if (player.IsInLocalScene) Sample(player, "render");
        }
    }
    private void Sample(Hkmp.Api.Client.IClientPlayer player, string phase)
    {
        GameObject body = player.PlayerObject;
        if (body == null || !body.activeInHierarchy || _writer == null) return;
        bool known = _client.TryGetRemoteVisual(player.Id, out SkinChoice choice);
        tk2dBaseSprite sprite = body.GetComponent<tk2dBaseSprite>();
        tk2dSpriteAnimator animator = body.GetComponent<tk2dSpriteAnimator>();
        Renderer renderer = body.GetComponent<Renderer>();
        tk2dSpriteCollectionData collection = sprite.Collection?.inst;
        tk2dSpriteCollectionData knight = animator.GetClipByName("Idle").frames[0].spriteCollection.inst;
        tk2dSpriteCollectionData sprint = animator.GetClipByName("Sprint").frames[0].spriteCollection.inst;
        Material native = sprite.GetCurrentSpriteDef()?.materialInst;
        if (native == null) return;
        Texture expected = (collection == knight || collection == sprint ? _client.Sheets.Texture(choice, collection == sprint) : null) ?? native.mainTexture;
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        Texture actual = block.GetTexture(Shader.PropertyToID("_MainTex")) ?? renderer.sharedMaterial.mainTexture;
        bool isolated = HeroController.instance == null || renderer.sharedMaterial != HeroController.instance.GetComponent<Renderer>().sharedMaterial;
        bool matches = actual == expected;
        _writer.WriteLine($"{Time.frameCount},{phase},{player.Username},{body.GetInstanceID()},{choice},{known},{animator.CurrentClip?.name},{matches},{isolated}");
        if (!known) PendingSamples++;
        else
        {
            RemoteSamples++;
            if (animator.CurrentClip?.name == "Dash") DashSamples++;
            if (animator.CurrentClip?.name == "Sprint") SprintSamples++;
            if (!matches || !isolated)
            {
                Failures++;
                if (phase == "render") RenderFailures++;
            }
        }
        string capture = $"remote-{player.Username}-{choice}-{animator.CurrentClip?.name}";
        if (known && animator.CurrentClip?.name == "Dash" && _captured.Add(capture))
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, capture + ".png"));
    }
    private void OnDestroy()
    {
        HkmpMenu.Find().ClientManager.PlayerEnterSceneEvent -= Enter;
        _writer?.Dispose();
        _writer = null;
        if (InputHandler.Instance?.inputActions != null) InputHandler.Instance.inputActions.Enabled = true;
    }
}
