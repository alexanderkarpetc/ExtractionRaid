using System.Collections.Generic;
using Constants;
using State;
using UnityEngine;

namespace View
{
    /// <summary>
    /// Bursts of the grenades and the fire puddles. Particles are set up in code from the
    /// shared VFX textures, so there are no effect prefabs to keep in step with the radii.
    /// </summary>
    public class GrenadeEffects
    {
        const int ArcCount = 9;
        const int ArcPoints = 9;
        const float ArcTime = 0.45f;
        const float ArcRefresh = 0.045f;
        const float FireFadeTime = 1.5f;

        sealed class Arcs
        {
            public GameObject Root;
            public LineRenderer[] Lines;
            public Vector3 Center;
            public float Radius, EndTime, NextRefresh;
        }

        sealed class Puddle
        {
            public GameObject Root;
            public ParticleSystem[] Systems;
            public Light Light;
            public float Brightness;
        }

        sealed class Flash
        {
            public Light Light;
            public float Brightness, StartTime, Duration;
        }

        readonly List<Arcs> _arcs = new();
        readonly List<Flash> _flashes = new();
        readonly List<GameObject> _bursts = new();
        readonly Dictionary<EId, Puddle> _puddles = new();
        readonly HashSet<EId> _burning = new();
        readonly List<EId> _stale = new();
        Material _cloud, _star, _glow, _spark;

        // ── Bursts ───────────────────────────────────────────

        public void Burst(GrenadeSpec spec, Vector3 position)
        {
            EnsureMaterials();
            var root = new GameObject($"GrenadeBurst_{spec.Type}");
            root.transform.position = position + Vector3.up * 0.15f;
            Object.Destroy(root, 4f);
            _bursts.RemoveAll(go => go == null);
            _bursts.Add(root);

            switch (spec.Type)
            {
                case GrenadeType.Frag:
                    Star(root, spec.Radius * 0.9f, Color.white);
                    Puffs(root, 14, spec.Radius * 0.9f, 0.35f, new Color(1f, 0.55f, 0.15f, 0.9f), 1.6f);
                    Puffs(root, 18, spec.Radius * 0.55f, 1.6f, new Color(0.20f, 0.18f, 0.16f, 0.75f), 2.2f);
                    Sparks(root, 45, spec.Radius * 3.2f, new Color(1f, 0.75f, 0.35f));
                    AddFlash(root, spec.Color, 9f, spec.Radius * 2.5f, 0.3f);
                    break;
                case GrenadeType.Impact:
                    Star(root, spec.Radius, Color.white);
                    Puffs(root, 9, spec.Radius * 0.9f, 0.28f, new Color(1f, 0.50f, 0.18f, 0.9f), 1.1f);
                    Puffs(root, 10, spec.Radius * 0.55f, 1.1f, new Color(0.22f, 0.20f, 0.18f, 0.7f), 1.5f);
                    Sparks(root, 30, spec.Radius * 4f, new Color(1f, 0.70f, 0.40f));
                    AddFlash(root, spec.Color, 8f, spec.Radius * 3f, 0.22f);
                    break;
                case GrenadeType.Shock:
                    Glow(root, spec.Radius * 1.1f, spec.Color);
                    Sparks(root, 40, spec.Radius * 2.2f, new Color(0.55f, 0.92f, 1f));
                    AddArcs(root, spec);
                    AddFlash(root, spec.Color, 10f, spec.Radius * 2.5f, ArcTime);
                    break;
                case GrenadeType.Fire:
                    Star(root, spec.Radius * 0.8f, Color.white);
                    Puffs(root, 20, spec.Radius * 1.1f, 0.6f, new Color(1f, 0.45f, 0.08f, 0.9f), 1.5f);
                    Sparks(root, 25, spec.Radius * 2f, new Color(1f, 0.65f, 0.2f));
                    AddFlash(root, spec.Color, 7f, spec.Radius * 2.5f, 0.35f);
                    break;
            }
        }

        void Star(GameObject root, float size, Color color)
        {
            var particles = Particles(root, "Star", _star, 0.12f, size, color);
            Resize(particles, 0.6f, 1f);
            particles.Emit(2);
        }

        void Glow(GameObject root, float size, Color color)
        {
            var particles = Particles(root, "Glow", _glow, 0.22f, size, color);
            Resize(particles, 0.4f, 1f);
            particles.Emit(1);
        }

        void Puffs(GameObject root, int count, float reach, float lifetime, Color color, float size)
        {
            var particles = Particles(root, "Puffs", _cloud, lifetime, size, color);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(reach / lifetime * 0.2f, reach / lifetime);
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.2f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var limit = particles.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.12f;
            limit.limit = 0.3f;
            Resize(particles, 0.5f, 1f);
            Fade(particles);
            particles.Emit(count);
        }

        void Sparks(GameObject root, int count, float speed, Color color)
        {
            var particles = Particles(root, "Sparks", _spark, 0.5f, 0.07f, color);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
            main.gravityModifier = 1.5f;
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1.5f;
            Fade(particles);
            particles.Emit(count);
        }

        void AddFlash(GameObject root, Color color, float brightness, float range, float duration)
        {
            _flashes.Add(new Flash
            {
                Light = AddLight(root, color, brightness, range),
                Brightness = brightness,
                StartTime = Time.time,
                Duration = duration,
            });
        }

        void AddArcs(GameObject root, GrenadeSpec spec)
        {
            var arcs = new Arcs
            {
                Root = root,
                Lines = new LineRenderer[ArcCount],
                Center = root.transform.position,
                Radius = spec.Radius,
                EndTime = Time.time + ArcTime,
            };
            for (int i = 0; i < ArcCount; i++)
            {
                var go = new GameObject("Arc");
                go.transform.SetParent(root.transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _spark;
                line.useWorldSpace = true;
                line.positionCount = ArcPoints;
                line.startWidth = 0.12f;
                line.endWidth = 0.03f;
                line.startColor = Color.white;
                line.endColor = spec.Color;
                arcs.Lines[i] = line;
            }
            _arcs.Add(arcs);
        }

        static void RedrawArcs(Arcs arcs)
        {
            for (int i = 0; i < arcs.Lines.Length; i++)
            {
                float angle = (i + Random.Range(-0.35f, 0.35f)) / arcs.Lines.Length * Mathf.PI * 2f;
                var along = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var across = new Vector3(-along.z, 0f, along.x);
                float length = arcs.Radius * Random.Range(0.65f, 1f);
                for (int p = 0; p < ArcPoints; p++)
                {
                    float t = p / (ArcPoints - 1f);
                    float jag = p == 0 ? 0f : Random.Range(-0.3f, 0.3f);
                    arcs.Lines[i].SetPosition(p, arcs.Center + along * (length * t) + across * jag
                        + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.5f + Random.Range(-0.08f, 0.08f)));
                }
            }
        }

        // ── Fire puddles ─────────────────────────────────────

        public void Tick(RaidState state)
        {
            float now = Time.time;
            for (int i = _arcs.Count - 1; i >= 0; i--)
            {
                var arcs = _arcs[i];
                if (arcs.Root == null || now >= arcs.EndTime)
                {
                    if (arcs.Root != null)
                        foreach (var line in arcs.Lines) line.enabled = false;
                    _arcs.RemoveAt(i);
                }
                else if (now >= arcs.NextRefresh)
                {
                    arcs.NextRefresh = now + ArcRefresh;
                    RedrawArcs(arcs);
                }
            }

            for (int i = _flashes.Count - 1; i >= 0; i--)
            {
                var flash = _flashes[i];
                float left = 1f - (now - flash.StartTime) / flash.Duration;
                if (flash.Light == null || left <= 0f)
                {
                    if (flash.Light != null) flash.Light.enabled = false;
                    _flashes.RemoveAt(i);
                    continue;
                }
                flash.Light.intensity = flash.Brightness * left * left;
            }

            _burning.Clear();
            foreach (var zone in state.FireZones)
            {
                _burning.Add(zone.Id);
                if (!_puddles.TryGetValue(zone.Id, out var puddle))
                    _puddles[zone.Id] = puddle = CreatePuddle(zone);
                if (puddle.Light != null)
                    puddle.Light.intensity = puddle.Brightness * (0.8f + 0.35f * Mathf.PerlinNoise(now * 9f, zone.Id.Value));
            }

            _stale.Clear();
            foreach (var id in _puddles.Keys)
                if (!_burning.Contains(id)) _stale.Add(id);
            foreach (var id in _stale)
            {
                var puddle = _puddles[id];
                _puddles.Remove(id);
                if (puddle.Root == null) continue;

                foreach (var particles in puddle.Systems)
                    particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                _flashes.Add(new Flash
                {
                    Light = puddle.Light, Brightness = puddle.Brightness, StartTime = now, Duration = FireFadeTime,
                });
                _bursts.Add(puddle.Root);
                Object.Destroy(puddle.Root, FireFadeTime + 1f);
            }
        }

        Puddle CreatePuddle(FireZoneState zone)
        {
            EnsureMaterials();
            var root = new GameObject("FirePuddle");
            root.transform.position = zone.Position + Vector3.up * 0.1f;
            float area = zone.Radius * zone.Radius;

            var puddle = new Puddle
            {
                Root = root,
                Systems = new[]
                {
                    Flames(root, zone.Radius, "Flames", 4.5f * area, 0.75f, 1.1f, 1.5f, new Color(1f, 0.42f, 0.06f, 0.85f)),
                    Flames(root, zone.Radius * 0.85f, "Cores", 2f * area, 0.45f, 0.6f, 1.1f, new Color(1f, 0.82f, 0.30f, 0.9f)),
                    Flames(root, zone.Radius * 0.7f, "Smoke", 0.5f * area, 1.8f, 1.5f, 1.8f, new Color(0.12f, 0.11f, 0.10f, 0.4f)),
                },
                Brightness = 4f,
            };
            puddle.Light = AddLight(root, new Color(1f, 0.5f, 0.15f), puddle.Brightness, zone.Radius * 2.5f);
            return puddle;
        }

        ParticleSystem Flames(GameObject root, float radius, string name, float rate, float lifetime, float size,
            float rise, Color color)
        {
            var particles = Particles(root, name, _cloud, lifetime, size, color);
            var main = particles.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startSpeed = 0f;
            var emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(0.1f, radius - size * 0.3f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            velocity.y = new ParticleSystem.MinMaxCurve(rise * 0.6f, rise);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            Resize(particles, 1f, 0.25f);
            Fade(particles);
            particles.Play();
            return particles;
        }

        // ── Building blocks ──────────────────────────────────

        static ParticleSystem Particles(GameObject root, string name, Material material, float lifetime,
            float size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = lifetime;
            main.startSize = size;
            main.startSpeed = 0f;
            main.startColor = color;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 300;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return particles;
        }

        static void Resize(ParticleSystem particles, float from, float to)
        {
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
        }

        // Multiplies the start colour: a quick rise, then a slow fade that cools down a little.
        static void Fade(ParticleSystem particles)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.6f, 0.55f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            var over = particles.colorOverLifetime;
            over.enabled = true;
            over.color = gradient;
        }

        static Light AddLight(GameObject root, Color color, float brightness, float range)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = Vector3.up;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = brightness;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        void EnsureMaterials()
        {
            if (_spark != null) return;

            var sprite = Shader.Find("Sprites/Default");
            _spark = new Material(sprite);
            _cloud = new Material(sprite) { mainTexture = Resources.Load<Texture2D>("Vfx/Textures/Vfx_Clouds03") };
            _star = Resources.Load<Material>("Vfx/Materials/VfxImpact01");
            _glow = new Material(Resources.Load<Material>("Vfx/Materials/VfxGlow01"));
            // The glow takes its colour from the emission, which is orange in the shared material.
            _glow.SetColor("_EmissionColor", new Color(0.8f, 4f, 7f));
        }

        public void Clear()
        {
            foreach (var puddle in _puddles.Values)
                if (puddle.Root != null) Object.Destroy(puddle.Root);
            foreach (var burst in _bursts)
                if (burst != null) Object.Destroy(burst);
            _puddles.Clear();
            _bursts.Clear();
            _arcs.Clear();
            _flashes.Clear();
        }

        public void Dispose()
        {
            Clear();
            if (_spark != null) Object.Destroy(_spark);
            if (_cloud != null) Object.Destroy(_cloud);
            if (_glow != null) Object.Destroy(_glow);
        }
    }
}
