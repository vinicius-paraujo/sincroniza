namespace Sincroniza.Core.Helper
{
    public enum HelperMessageKind : byte
    {
        /// <summary>A carry begins: the Helper flies from its start to the knight and takes it to the destination.</summary>
        Carry = 0,
        /// <summary>The Helper flies away from where it is.</summary>
        Depart = 1,
    }
}
