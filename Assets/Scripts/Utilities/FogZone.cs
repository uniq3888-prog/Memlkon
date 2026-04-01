using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
public sealed class FogZone : MonoBehaviour
{
    public enum ZoneType
    {
        Local = 0,
        Global = 1
    }

    [Header("Zone Type")]
    [SerializeField] private ZoneType _zoneType = ZoneType.Local;

    [Header("Zone Bounds (local, only for Local)")]
    [SerializeField] private Vector3 _center = Vector3.zero;
    [SerializeField] private Vector3 _size = new Vector3(10f, 10f, 10f);

    [Header("Priority")]
    [Tooltip("If multiple zones are candidates, the highest priority wins.")]
    [SerializeField] private int _priority = 0;

    [Header("Fog Override")]
    [SerializeField] private bool _overrideFog = true;
    [SerializeField] private bool _fogEnabled = true;
    [SerializeField] private Color _fogColor = Color.gray;
    [SerializeField] private FogMode _fogMode = FogMode.Exponential;
    [SerializeField] private float _fogDensity = 0.01f;

    [Header("Transition")]
    [Min(0f)]
    [SerializeField] private float _enterTime = 0.5f;
    [Min(0f)]
    [SerializeField] private float _exitTime = 0.5f;

    public int Priority => _priority;
    public bool IsGlobal => _zoneType == ZoneType.Global;

    public FogSettings GetSettings()
    {
        return new FogSettings
        {
            FogEnabled = _fogEnabled,
            FogColor = _fogColor,
            FogMode = _fogMode,
            FogDensity = Mathf.Max(0f, _fogDensity)
        };
    }

    public float GetEnterTime() => Mathf.Max(0f, _enterTime);
    public float GetExitTime() => Mathf.Max(0f, _exitTime);

    public bool IsCandidateForCamera(Vector3 worldPoint)
    {
        if (!_overrideFog) return false;

        if (IsGlobal)
            return true;

        // Oriented box test in local space (rotation supported).
        var local = transform.InverseTransformPoint(worldPoint);
        var half = _size * 0.5f;
        var p = local - _center;

        return Mathf.Abs(p.x) <= half.x &&
               Mathf.Abs(p.y) <= half.y &&
               Mathf.Abs(p.z) <= half.z;
    }

    private void OnEnable()
    {
        FogZoneController.Register(this);
    }

    private void OnDisable()
    {
        FogZoneController.Unregister(this);
    }

    private void OnValidate()
    {
        _size.x = Mathf.Max(0.0001f, _size.x);
        _size.y = Mathf.Max(0.0001f, _size.y);
        _size.z = Mathf.Max(0.0001f, _size.z);

        _fogDensity = Mathf.Max(0f, _fogDensity);
        _enterTime = Mathf.Max(0f, _enterTime);
        _exitTime = Mathf.Max(0f, _exitTime);

        FogZoneController.RequestImmediateTick();
    }

    private void OnDrawGizmos()
    {
        DrawGizmos(false);
    }

    private void OnDrawGizmosSelected()
    {
        DrawGizmos(true);
    }

    private void DrawGizmos(bool selected)
    {
        if (!_overrideFog) return;

        if (IsGlobal)
        {
            Gizmos.color = selected ? new Color(1f, 0.8f, 0.2f, 0.5f) : new Color(1f, 0.8f, 0.2f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, 0.5f);
            return;
        }

        Gizmos.matrix = transform.localToWorldMatrix;

        var c = selected ? new Color(0.2f, 0.8f, 1f, 0.25f) : new Color(0.2f, 0.8f, 1f, 0.08f);
        Gizmos.color = c;
        Gizmos.DrawCube(_center, _size);

        Gizmos.color = new Color(c.r, c.g, c.b, 1f);
        Gizmos.DrawWireCube(_center, _size);

        Gizmos.matrix = Matrix4x4.identity;
    }

    [Serializable]
    public struct FogSettings
    {
        public bool FogEnabled;
        public Color FogColor;
        public FogMode FogMode;
        public float FogDensity;
    }
}

internal static class FogZoneController
{
    private static readonly List<FogZone> _zones = new List<FogZone>(64);
    private static FogZoneRuntimeDriver _runtimeDriver;

    private static FogZone _activeZone;

    private static FogZone.FogSettings _baseSettings;
    private static bool _baseCaptured;

    private static FogZone.FogSettings _from;
    private static FogZone.FogSettings _to;
    private static float _t;
    private static float _duration;
    private static bool _hasTransition;

#if UNITY_EDITOR
    private static bool _editorHooked;
    private static double _lastEditorTime;
#endif
    
    private const string DriverName = "[FogZoneController]";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureRuntimeDriver()
    {
        if (!Application.isPlaying) return;
        if (_runtimeDriver != null) return;

        var go = new GameObject(DriverName);
        Object.DontDestroyOnLoad(go);

        go.hideFlags = HideFlags.HideInHierarchy;

        _runtimeDriver = go.AddComponent<FogZoneRuntimeDriver>();

        CaptureBaseIfNeeded();
    }

    public static void NotifyRuntimeDriverDestroyed(FogZoneRuntimeDriver runtimeDriver)
    {
        if (_runtimeDriver == runtimeDriver)
            _runtimeDriver = null;
    }

    public static void Register(FogZone zone)
    {
        if (zone == null) return;
        if (_zones.Contains(zone)) return;

        _zones.Add(zone);
        EnsureHooks();
        RequestImmediateTick();
        
        if (Application.isPlaying)
            EnsureRuntimeDriver();
    }

    public static void Unregister(FogZone zone)
    {
        if (zone == null) return;

        _zones.Remove(zone);

        if (_activeZone == zone)
        {
            _activeZone = null;
            RequestImmediateTick();
        }
    }

    public static void RequestImmediateTick()
    {
#if UNITY_EDITOR
        SceneView.RepaintAll();
#endif
    }

    private static void EnsureHooks()
    {
#if UNITY_EDITOR
        if (!_editorHooked)
        {
            _editorHooked = true;
            EditorApplication.update += EditorTick;
        }
#endif
        CaptureBaseIfNeeded();
    }

#if UNITY_EDITOR
    private static void EditorTick()
    {
        if (Application.isPlaying) return;

        var now = EditorApplication.timeSinceStartup;
        var dt = (float)(now - _lastEditorTime);
        _lastEditorTime = now;

        if (dt <= 0f || dt > 0.2f) dt = 1f / 60f;

        Tick(dt);
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _zones.Clear();
        _runtimeDriver = null;
        _activeZone = null;

        _baseCaptured = false;

        _hasTransition = false;
        _t = 0f;
        _duration = 0f;

#if UNITY_EDITOR
        _lastEditorTime = 0;
#endif
    }

    private static void CaptureBaseIfNeeded()
    {
        if (_baseCaptured) return;
        _baseCaptured = true;

        _baseSettings = ReadFromRenderSettings();
    }

    private static FogZone.FogSettings ReadFromRenderSettings()
    {
        return new FogZone.FogSettings
        {
            FogEnabled = RenderSettings.fog,
            FogColor = RenderSettings.fogColor,
            FogMode = RenderSettings.fogMode,
            FogDensity = RenderSettings.fogDensity
        };
    }

    private static void Tick(float dt)
    {
        CaptureBaseIfNeeded();

        var camPos = GetRelevantCameraPosition(out bool hasCam);
        if (!hasCam)
        {
            UpdateTransition(dt);
            return;
        }

        var nextZone = FindBestZone(camPos);

        if (nextZone != _activeZone)
        {
            var current = ReadFromRenderSettings();

            if (nextZone != null)
            {
                var target = nextZone.GetSettings();

                // When switching zones, use enter time of the new zone.
                StartTransition(current, target, nextZone.GetEnterTime());
            }
            else
            {
                // No zones at all, fallback to base (only happens if you didn't create a Global zone).
                float seconds = _activeZone != null ? _activeZone.GetExitTime() : 0f;
                StartTransition(current, _baseSettings, seconds);
            }

            _activeZone = nextZone;
        }

        UpdateTransition(dt);
    }
    
    public static void TickRuntime(float dt)
    {
        if (!Application.isPlaying) return;
        Tick(dt);
    }

    private static void StartTransition(FogZone.FogSettings from, FogZone.FogSettings to, float seconds)
    {
        _from = from;
        _to = to;

        _t = 0f;
        _duration = Mathf.Max(0.0001f, seconds);
        _hasTransition = seconds > 0f;

        if (!_hasTransition)
            ApplySettings(_to);
    }

    private static void UpdateTransition(float dt)
    {
        if (!_hasTransition) return;

        _t += dt;
        var a = Mathf.Clamp01(_t / _duration);

        var s = new FogZone.FogSettings
        {
            FogEnabled = a >= 0.5f ? _to.FogEnabled : _from.FogEnabled,
            FogMode = _to.FogMode, // mode cannot be lerped
            FogColor = Color.Lerp(_from.FogColor, _to.FogColor, a),
            FogDensity = Mathf.Lerp(_from.FogDensity, _to.FogDensity, a),
        };

        ApplySettings(s);

        if (a >= 1f)
        {
            _hasTransition = false;
            ApplySettings(_to);
        }
    }

    private static void ApplySettings(FogZone.FogSettings s)
    {
        RenderSettings.fog = s.FogEnabled;
        RenderSettings.fogMode = s.FogMode;
        RenderSettings.fogColor = s.FogColor;
        RenderSettings.fogDensity = s.FogDensity;

#if UNITY_EDITOR
        if (!Application.isPlaying)
            SceneView.RepaintAll();
#endif
    }

    private static FogZone FindBestZone(Vector3 camPos)
    {
        FogZone bestLocal = null;
        int bestLocalPriority = int.MinValue;
        float bestLocalDist = float.PositiveInfinity;

        FogZone bestGlobal = null;
        int bestGlobalPriority = int.MinValue;
        float bestGlobalDist = float.PositiveInfinity;

        for (int i = 0; i < _zones.Count; i++)
        {
            var z = _zones[i];
            if (!z) continue;

            if (!z.IsCandidateForCamera(camPos)) continue;

            var pr = z.Priority;
            var d = (z.transform.position - camPos).sqrMagnitude;

            if (z.IsGlobal)
            {
                if (bestGlobal == null || pr > bestGlobalPriority || (pr == bestGlobalPriority && d < bestGlobalDist))
                {
                    bestGlobal = z;
                    bestGlobalPriority = pr;
                    bestGlobalDist = d;
                }
            }
            else
            {
                if (bestLocal == null || pr > bestLocalPriority || (pr == bestLocalPriority && d < bestLocalDist))
                {
                    bestLocal = z;
                    bestLocalPriority = pr;
                    bestLocalDist = d;
                }
            }
        }

        // Local always beats Global if camera is inside any Local zone.
        return bestLocal != null ? bestLocal : bestGlobal;
    }

    private static Vector3 GetRelevantCameraPosition(out bool hasCamera)
    {
#if UNITY_EDITOR
        // In editor (not playing) prefer Scene View camera
        if (!Application.isPlaying)
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv != null && sv.camera != null)
            {
                hasCamera = true;
                return sv.camera.transform.position;
            }
        }
#endif

        // Runtime / fallback
        var cam = Camera.main;
        if (cam != null)
        {
            hasCamera = true;
            return cam.transform.position;
        }

        hasCamera = false;
        return Vector3.zero;
    }
}
