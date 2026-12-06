using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Sincroniza.Debug.Core;
using UnityEngine.Networking;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Checks, inside the game's own runtime, that the mod can reach the skins site over HTTPS: the catalog through
/// .NET's HttpWebRequest and through Unity's UnityWebRequest, and one full Knight.png whose hash must match the
/// catalog. Each client is reported with its status, size and time, or the error that stopped it.
/// </summary>
public sealed class HttpsProbeStep : IStep
{
    private readonly string _origin;
    private readonly List<string> _results = new List<string>();
    private readonly List<string> _failures = new List<string>();
    private Thread _dotnet;
    private UnityWebRequestAsyncOperation _unity;
    private UnityWebRequest _unityRequest;
    private Stopwatch _unityTime;
    private Thread _download;

    public HttpsProbeStep(string origin) => _origin = origin.TrimEnd('/');

    public string Description => $"HTTPS probe of {_origin}";

    public void Start()
    {
        _dotnet = new Thread(() => Record("HttpWebRequest catalog", () => Fetch(_origin + "/skins").Length)) { IsBackground = true };
        _dotnet.Start();
        _unityTime = Stopwatch.StartNew();
        _unityRequest = UnityWebRequest.Get(_origin + "/skins");
        _unity = _unityRequest.SendWebRequest();
        _download = new Thread(DownloadKnight) { IsBackground = true };
        _download.Start();
    }

    public StepResult Poll()
    {
        if (_unityRequest != null && _unity.isDone) FinishUnity();
        if (_unityRequest != null || _dotnet.IsAlive || _download.IsAlive) return StepResult.Running;
        string detail = string.Join("; ", _results.ToArray());
        return _failures.Count == 0 ? StepResult.Succeeded(detail) : StepResult.Failed(detail);
    }

    private void FinishUnity()
    {
        bool ok = string.IsNullOrEmpty(_unityRequest.error) && _unityRequest.responseCode == 200;
        Add(ok, ok
            ? $"UnityWebRequest catalog 200, {_unityRequest.downloadHandler.data.Length} bytes, {_unityTime.ElapsedMilliseconds} ms"
            : $"UnityWebRequest catalog failed: {_unityRequest.responseCode} {_unityRequest.error}");
        _unityRequest.Dispose();
        _unityRequest = null;
    }

    /// <summary>Reads the first Knight.png of the catalog and checks it against the hash the catalog gives.</summary>
    private void DownloadKnight()
    {
        Record("HttpWebRequest Knight.png", () =>
        {
            string catalog = System.Text.Encoding.UTF8.GetString(Fetch(_origin + "/skins"));
            Match knight = Regex.Match(catalog, "\"name\":\"Knight.png\",\"bytes\":(\\d+),[^}]*\"sha256\":\"([0-9a-f]{64})\"");
            if (!knight.Success) throw new InvalidDataException("no Knight.png in the catalog");
            string expected = knight.Groups[2].Value;
            byte[] file = Fetch($"{_origin}/files/{expected}.png");
            string actual;
            using (var sha = SHA256.Create())
                actual = string.Concat(sha.ComputeHash(file).Select(b => b.ToString("x2")).ToArray());
            if (actual != expected) throw new InvalidDataException($"hash {actual} differs from {expected}");
            return file.Length;
        });
    }

    private static byte[] Fetch(string url)
    {
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.Timeout = 60000;
        request.UserAgent = "Sincroniza-debug";
        using (var response = (HttpWebResponse)request.GetResponse())
        using (Stream body = response.GetResponseStream())
        using (var copy = new MemoryStream())
        {
            body.CopyTo(copy);
            return copy.ToArray();
        }
    }

    private void Record(string label, Func<int> run)
    {
        var time = Stopwatch.StartNew();
        try
        {
            int bytes = run();
            Add(true, $"{label} ok, {bytes} bytes, {time.ElapsedMilliseconds} ms");
        }
        catch (Exception error)
        {
            Add(false, $"{label} failed: {error.GetType().Name}: {Innermost(error).Message}");
        }
    }

    private static Exception Innermost(Exception error)
    {
        while (error.InnerException != null) error = error.InnerException;
        return error;
    }

    private void Add(bool ok, string line)
    {
        lock (_results)
        {
            _results.Add(line);
            if (!ok) _failures.Add(line);
        }
    }
}
