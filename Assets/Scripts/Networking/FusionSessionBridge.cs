using UnityEngine;

namespace MimesisClone.Networking
{
    /// <summary>
    /// Lightweight bridge placed on the NetworkRunner's GameObject so that
    /// any NetworkBehaviour can locate the FusionSession via
    /// Runner.GetComponent&lt;FusionSessionBridge&gt;().Session.
    /// This avoids Singleton patterns and FindObjectOfType calls
    /// while keeping FusionSession discoverable.
    /// </summary>
    internal class FusionSessionBridge : MonoBehaviour
    {
        public FusionSession Session { get; set; }
    }
}
