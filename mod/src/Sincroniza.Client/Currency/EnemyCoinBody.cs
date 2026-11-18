using UnityEngine;

namespace Sincroniza.Client.Currency
{
    public sealed class EnemyCoinBody : MonoBehaviour
    {
        internal EnemyCoinView View { get; set; }
    }

    internal sealed class EnemyCoinView
    {
        internal GeoControl Control;
        internal string Scene;
        internal uint Token;
        internal uint Id;
        internal bool Picked;
        internal bool Current => Control != null && Control.GetComponent<EnemyCoinBody>()?.View == this;

        internal void Remove()
        {
            if (Current) Control.Disable(0);
        }
    }
}
