using System.Net;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Makes the skins site unreachable for this copy, by sending its requests to a local port nobody listens on, or
/// reachable again.
/// </summary>
public sealed class SkinSiteDownStep : IStep
{
    private static IWebProxy _original;
    private readonly bool _down;
    public SkinSiteDownStep(bool down) => _down = down;
    public string Description => $"skins site {(_down ? "unreachable" : "reachable")}";
    public void Start() { }
    public StepResult Poll()
    {
        if (_down)
        {
            _original = WebRequest.DefaultWebProxy;
            WebRequest.DefaultWebProxy = new WebProxy("127.0.0.1", 9);
        }
        else WebRequest.DefaultWebProxy = _original;
        return StepResult.Succeeded();
    }
}
