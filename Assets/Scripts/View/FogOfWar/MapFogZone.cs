using System.Collections.Generic;
using UnityEngine;

namespace View.FogOfWar
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MapFogZone : MonoBehaviour
    {
        public const int MaxPoints = 128;
        [SerializeField] Vector2[] points = System.Array.Empty<Vector2>();
        [SerializeField, Min(0)] float edgeSoftness = 3f;
        [SerializeField, ColorUsage(false)] Color fogColor = new Color(.15f, .18f, .2f);

        internal static readonly List<MapFogZone> Active = new();
        readonly Vector4[] vertices = new Vector4[MaxPoints];
        MaterialPropertyBlock properties;
        Matrix4x4 cachedMatrix;
        bool dirty = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetZones()
        {
            Active.Clear();
            foreach (var zone in FindObjectsByType<MapFogZone>(FindObjectsSortMode.None))
                if (zone.isActiveAndEnabled) Active.Add(zone);
        }

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            dirty = true;
        }

        void OnDisable() => Active.Remove(this);
        void OnValidate() => dirty = true;

        internal MaterialPropertyBlock GetProperties()
        {
            if (points.Length < 3 || points.Length > MaxPoints) return null;
            var matrix = transform.localToWorldMatrix;
            if (!dirty && cachedMatrix == matrix) return properties;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = -min;
            for (int i = 0; i < points.Length; ++i)
            {
                var world = matrix.MultiplyPoint3x4(new Vector3(points[i].x, 0, points[i].y));
                var xz = new Vector2(world.x, world.z);
                vertices[i] = new Vector4(xz.x, xz.y, 0, 0);
                min = Vector2.Min(min, xz);
                max = Vector2.Max(max, xz);
            }
            properties ??= new MaterialPropertyBlock();
            properties.SetVectorArray("_ZonePoints", vertices);
            properties.SetInteger("_ZoneCount", points.Length);
            properties.SetVector("_ZoneBounds", new Vector4(min.x, min.y, max.x, max.y));
            properties.SetFloat("_ZoneSoftness", edgeSoftness);
            properties.SetFloat("_ZoneHeight", transform.position.y);
            properties.SetColor("_ZoneColor", fogColor);
            cachedMatrix = matrix;
            dirty = false;
            return properties;
        }
    }
}
