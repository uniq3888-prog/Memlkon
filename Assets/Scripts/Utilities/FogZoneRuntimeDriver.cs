using UnityEngine;

[DefaultExecutionOrder(-10000)]
public sealed class FogZoneRuntimeDriver : MonoBehaviour
{
    private void Update()
    {
        FogZoneController.TickRuntime(Time.unscaledDeltaTime);
    }

    private void OnDestroy()
    {
        FogZoneController.NotifyRuntimeDriverDestroyed(this);
    }
}
