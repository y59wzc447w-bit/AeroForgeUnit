using Unity.Netcode.Components;

namespace AeroForge
{
    /// <summary>Allows the owning player to authoritatively synchronize their transform.</summary>
    public sealed class ClientNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative()
        {
            return false;
        }
    }
}