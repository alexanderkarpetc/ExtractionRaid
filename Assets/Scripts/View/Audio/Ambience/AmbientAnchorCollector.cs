using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Collects Ambient Anchors from loaded scenes: <see cref="AmbientAnchor"/> markers first, then objects
    /// matched by name prefix, component type or layer. Read-only (nothing is added to scenes), so it is
    /// safe to run again at any time and shared by the runtime presenter and the editor report.
    /// </summary>
    public static class AmbientAnchorCollector
    {
        public struct Issue
        {
            public string Message;
            public UnityEngine.Object Context;
        }

        static readonly List<GameObject> Roots = new();
        static readonly List<Transform> Walk = new();
        static readonly HashSet<(Transform, string)> Taken = new();

        public static void Collect(RandomAmbienceConfig config, Dictionary<string, List<Transform>> result, List<Issue> issues = null)
        {
            result.Clear();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (scene.isLoaded) CollectScene(scene, config, result, issues);
            }
        }

        public static void CollectScene(Scene scene, RandomAmbienceConfig config, Dictionary<string, List<Transform>> result,
            List<Issue> issues = null)
        {
            var rules = config.Anchors ?? Array.Empty<RandomAmbienceConfig.AnchorRule>();
            int[] layerMasks = new int[rules.Length];
            for (int i = 0; i < rules.Length; i++)
                layerMasks[i] = rules[i]?.LayerNames is { Length: > 0 } names ? LayerMask.GetMask(names) : 0;

            Taken.Clear();
            Roots.Clear();
            scene.GetRootGameObjects(Roots);
            foreach (var root in Roots)
            {
                Walk.Clear();
                root.GetComponentsInChildren(true, Walk);
                foreach (var t in Walk)
                {
                    if (t.TryGetComponent<AmbientAnchor>(out var marker))
                    {
                        if (string.IsNullOrEmpty(marker.Category))
                            issues?.Add(new Issue { Message = $"AmbientAnchor on '{t.name}' has no category.", Context = t });
                        else
                            Add(result, marker.Category, t);
                        continue;
                    }

                    for (int i = 0; i < rules.Length; i++)
                    {
                        var rule = rules[i];
                        if (rule == null || !rule.Enabled || string.IsNullOrEmpty(rule.Category)) continue;
                        if (!Matches(t, rule, layerMasks[i])) continue;
                        if (!InsideAnchor(t, rule.Category)) Add(result, rule.Category, t);
                        break;
                    }
                }
            }
            Taken.Clear();
        }

        // Prefabs repeat their own name on child meshes, doors and glass; one object is one anchor.
        // Parents are walked before children, so the parent is already taken.
        static bool InsideAnchor(Transform t, string category)
        {
            for (var p = t.parent; p != null; p = p.parent)
                if (Taken.Contains((p, category))) return true;
            return false;
        }

        public static bool Matches(Transform t, RandomAmbienceConfig.AnchorRule rule, int layerMask)
        {
            string name = t.name;
            bool hit = false;
            if (rule.NamePrefixes != null)
                foreach (var prefix in rule.NamePrefixes)
                    if (!string.IsNullOrEmpty(prefix) && name.StartsWith(prefix, StringComparison.Ordinal)) { hit = true; break; }
            if (!hit && layerMask != 0 && (layerMask & (1 << t.gameObject.layer)) != 0) hit = true;
            if (!hit && rule.ComponentTypeNames != null)
                foreach (var typeName in rule.ComponentTypeNames)
                    if (!string.IsNullOrEmpty(typeName) && t.GetComponent(typeName) != null) { hit = true; break; }
            if (!hit) return false;
            if (rule.ExcludeNameContains != null)
                foreach (var bad in rule.ExcludeNameContains)
                    if (!string.IsNullOrEmpty(bad) && name.Contains(bad)) return false;
            return true;
        }

        static void Add(Dictionary<string, List<Transform>> result, string category, Transform t)
        {
            if (!result.TryGetValue(category, out var list)) result[category] = list = new List<Transform>();
            list.Add(t);
            Taken.Add((t, category));
        }

        /// <summary>Config problems that make an event silent: no clips, unknown or empty anchor categories.</summary>
        public static void Validate(RandomAmbienceConfig config, Dictionary<string, List<Transform>> anchors,
            Func<RandomAmbienceConfig.EventRule, int> clipCount, List<Issue> issues)
        {
            var known = new HashSet<string>();
            foreach (var rule in config.Anchors ?? Array.Empty<RandomAmbienceConfig.AnchorRule>())
                if (rule != null && !string.IsNullOrEmpty(rule.Category)) known.Add(rule.Category);
            foreach (var category in anchors.Keys) known.Add(category);

            foreach (var e in config.Events ?? Array.Empty<RandomAmbienceConfig.EventRule>())
            {
                if (e == null || !e.Enabled) continue;
                if (clipCount(e) == 0) issues.Add(new Issue { Message = $"Event '{e.Id}' has no clips." });
                if (e.IntervalMax < e.IntervalMin) issues.Add(new Issue { Message = $"Event '{e.Id}': IntervalMax < IntervalMin." });
                if (e.MaxDistance < e.MinDistance) issues.Add(new Issue { Message = $"Event '{e.Id}': MaxDistance < MinDistance." });
                foreach (var category in e.AnchorCategories ?? Array.Empty<string>())
                {
                    if (!known.Contains(category))
                        issues.Add(new Issue { Message = $"Event '{e.Id}' uses unknown anchor category '{category}'." });
                    else if (!anchors.ContainsKey(category))
                        issues.Add(new Issue { Message = $"Event '{e.Id}': no '{category}' anchors in the loaded scenes (silent here)." });
                }
            }
        }
    }
}
