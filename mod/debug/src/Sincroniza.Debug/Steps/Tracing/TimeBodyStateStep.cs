using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Times how long HKMP takes to read the body state of each named object, which the scene host reads every frame
/// for every entity it runs.
/// </summary>
public sealed class TimeBodyStateStep : IStep
{
    private const int Reads = 50;
    private readonly string[] _objects;

    public TimeBodyStateStep(string[] objects) { _objects = objects; }

    public string Description => $"time HKMP's body state of {string.Join(", ", _objects)}";

    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        Type type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Hkmp.Game.Client.Entity.BodyState"))
            .FirstOrDefault(found => found != null);
        if (type == null) return StepResult.Failed("HKMP's BodyState not found");
        MethodInfo of = type.GetMethod("Of", BindingFlags.Public | BindingFlags.Static);

        System.Collections.Generic.IEnumerable<string> timings = _objects.Select(name =>
        {
            GameObject body = UnityEngine.Object.FindObjectsOfType<Transform>(true)
                .Select(transform => transform.gameObject)
                .FirstOrDefault(go => go.name == name && go.scene.name == Game.Scene);
            if (body == null) return $"{name}: not found";
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < Reads; i++) of.Invoke(null, new object[] { body, false, false });
            int parts = body.GetComponentsInChildren<Transform>(true).Length - 1;
            return $"{name}: {watch.Elapsed.TotalMilliseconds / Reads:F2} ms per read, {parts} parts";
        });
        return StepResult.Succeeded(string.Join("; ", timings));
    }
}
