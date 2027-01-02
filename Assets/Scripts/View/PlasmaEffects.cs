using System.Collections.Generic;
using State;
using UnityEngine;

namespace View
{
    // Owned by ProjectilePresenter. Reuse rings across successive volleys.
    sealed class PlasmaEffects
    {
        readonly List<LineRenderer> rings = new();
        Material material;
        Material Glow => material != null ? material : material = new Material(Shader.Find("Sprites/Default"));

        public void Bolt(GameObject root)
        {
            var original = root.transform.Find("TrailBullet");
            if (original != null) original.gameObject.SetActive(false);
            var core = root.GetComponent<MeshRenderer>();
            if (core != null) core.enabled = false;
            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Glow;
            trail.time = .065f;
            trail.startWidth = .17f;
            trail.endWidth = .025f;
            trail.numCapVertices = 5;
            trail.startColor = new Color(1.1f, 3f, 1.5f);
            trail.endColor = new Color(.05f, 1f, .22f, 0);
            trail.AddPosition(root.transform.position - root.transform.forward * .1f);
        }

        public void Draw(RaidState state)
        {
            int used = 0;
            foreach (var area in state.PlasmaAreas)
            {
                bool pool = area.TickDamage > 0;
                float age = Mathf.InverseLerp(area.Start, area.End, state.ElapsedTime);
                float radius = area.Radius * (pool ? 1 : Mathf.Lerp(.3f, 1, age));
                var center = area.Center;
                if (pool) center.y = .055f;
                Ring(used++, center, radius, .07f, (pool ? .75f : 1f) * (1 - age));
                if (pool)
                    Ring(used++, center, radius * .5f, radius, (.22f + .07f * Mathf.Sin(state.ElapsedTime * 17)) * (1 - age));
            }
            for (int i = used; i < rings.Count; i++)
                if (rings[i].enabled) rings[i].enabled = false;
        }

        void Ring(int index, Vector3 center, float radius, float width, float alpha)
        {
            if (index == rings.Count)
            {
                var line = new GameObject("Plasma pulse").AddComponent<LineRenderer>();
                line.sharedMaterial = Glow;
                line.useWorldSpace = false;
                line.loop = true;
                line.positionCount = 32;
                line.alignment = LineAlignment.TransformZ;
                line.transform.rotation = Quaternion.Euler(90, 0, 0);
                for (int i = 0; i < line.positionCount; i++)
                {
                    float angle = i * Mathf.PI * 2 / line.positionCount;
                    line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0));
                }
                rings.Add(line);
            }
            var ring = rings[index];
            ring.enabled = true;
            ring.transform.position = center;
            ring.transform.localScale = Vector3.one * radius;
            ring.widthMultiplier = width;
            ring.startColor = ring.endColor = new Color(.22f, 1.65f, .48f, alpha);
        }

        public void Dispose()
        {
            foreach (var ring in rings)
                if (ring != null) Object.Destroy(ring.gameObject);
            rings.Clear();
            if (material != null) Object.Destroy(material);
        }
    }
}
