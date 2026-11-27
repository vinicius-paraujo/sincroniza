using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

/// <summary>Fades the white flash that confirms a skin was applied.</summary>
public sealed class VisualFlash : MonoBehaviour
{
    private Image _image;

    private void Awake() => _image = GetComponent<Image>();

    private void Update()
    {
        Color color = _image.color;
        color.a = Mathf.MoveTowards(color.a, 0f, Time.unscaledDeltaTime * 3f);
        _image.color = color;
    }
}
