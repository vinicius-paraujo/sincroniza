using TMPro;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Fights
{
    /// <summary>
    /// The name over a mimic, made from the one HKMP draws over the local knight so it looks like any other player's.
    /// It shows only while the mimic itself is drawn, and only when HKMP shows names at all.
    /// </summary>
    public sealed class MimicName : MonoBehaviour
    {
        private const string Label = "Sincroniza Mimic Name";
        // HKMP's own name over a knight; the mimic copies its font, size, outline and height.
        private const string Source = "Username";

        private Renderer _body;
        private GameObject _source;

        public static void Show(GameObject mimic, string name)
        {
            var hero = HeroController.instance;
            var source = hero == null ? null : Child(hero.transform, Source);
            if (source == null) return;
            var existing = Child(mimic.transform, Label);
            if (existing != null) Destroy(existing.gameObject);
            var label = Instantiate(source.gameObject, mimic.transform);
            label.name = Label;
            label.transform.localPosition = source.localPosition;
            var text = label.GetComponent<TextMeshPro>();
            if (text != null) text.text = name.ToUpper();
            var component = label.AddComponent<MimicName>();
            component._body = mimic.GetComponent<Renderer>();
            component._source = source.gameObject;
        }

        private void LateUpdate()
        {
            // A mimic that ran off or vanished leaves no name hanging in the air.
            var shown = _body != null && _body.enabled && _body.gameObject.activeInHierarchy && _source != null && _source.activeSelf;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = shown;
        }

        private static Transform Child(Transform parent, string name)
        {
            foreach (var child in parent.GetComponentsInChildren<Transform>(true)) if (child.name == name) return child;
            return null;
        }
    }
}
