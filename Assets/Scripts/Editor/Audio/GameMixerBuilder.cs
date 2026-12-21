using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using View.Audio;
using View.Audio.Ambience;
using Object = UnityEngine.Object;

namespace Editor.Audio
{
    /// <summary>
    /// Raid → Audio → Build Game Mixer: creates Resources/Audio/Mixer/GameMixer.mixer with the
    /// approved group tree and one snapshot per acoustic type. Unity has no public API for
    /// building mixers, so this uses the editor's internal AudioMixerController by reflection.
    /// Re-running adds only what is missing; existing groups, effects and snapshot values are kept.
    /// If reflection fails (Unity changed internals) the log lists the manual steps instead.
    /// </summary>
    static class GameMixerBuilder
    {
        const string AssetPath = "Assets/Resources/" + GameAudioMixer.ResourcesPath + ".mixer";

        // Parent path → children. Paths are relative to Master.
        static readonly string[] Groups =
        {
            "Music",
            "UI",
            "SFX",
            "SFX/Weapons",
            "SFX/Footsteps",
            "SFX/Characters",
            "SFX/Interactions",
            "Environment",
            "Environment/Ambience",
            "Environment/Ambience/Outdoor",
            "Environment/Ambience/Indoor",
            "Environment/Ambience/Wind",
            "Environment/Ambience/Wildlife",
            "Environment/RandomEvents",
            "Environment/Emitters",
            "Environment/Reactive",
        };

        static string[] SnapshotNames =>
            Enum.GetNames(typeof(AcousticZoneType));

        [MenuItem("Raid/Audio/Build Game Mixer")]
        static void Build()
        {
            try
            {
                BuildInternal();
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameMixerBuilder] Automatic build failed: {e.Message}\n{ManualSteps()}");
            }
        }

        static void BuildInternal()
        {
            var editorAsm = typeof(EditorWindow).Assembly;
            var controllerType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController", true);
            var groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(AssetPath)!);
            var controller = AssetDatabase.LoadAssetAtPath(AssetPath, controllerType);
            if (controller == null)
            {
                var create = controllerType.GetMethod("CreateMixerControllerAtPath", Any, null, new[] { typeof(string) }, null)
                             ?? throw new MissingMethodException("CreateMixerControllerAtPath");
                controller = (Object)create.Invoke(null, new object[] { AssetPath });
            }

            var master = (Object)controllerType.GetProperty("masterGroup", Any)!.GetValue(controller);
            var createGroup = controllerType.GetMethod("CreateNewGroup", Any, null, new[] { typeof(string), typeof(bool) }, null)
                              ?? throw new MissingMethodException("CreateNewGroup");
            var addChild = controllerType.GetMethod("AddChildToParent", Any)
                           ?? throw new MissingMethodException("AddChildToParent");
            var addToView = controllerType.GetMethod("AddGroupToCurrentView", Any);
            var childrenProp = groupType.GetProperty("children", Any)
                               ?? throw new MissingMemberException("AudioMixerGroupController.children");

            EnsureView(controllerType, groupType, controller, master, Any);
            var byPath = new Dictionary<string, Object> { [""] = master };
            int created = 0;
            foreach (var path in Groups)
            {
                int slash = path.LastIndexOf('/');
                string parentPath = slash < 0 ? "" : path.Substring(0, slash);
                string name = path.Substring(slash + 1);
                var parent = byPath[parentPath];
                var existing = ((Array)childrenProp.GetValue(parent)).Cast<Object>().FirstOrDefault(c => c.name == name);
                if (existing == null)
                {
                    existing = (Object)createGroup.Invoke(controller, new object[] { name, false });
                    addChild.Invoke(controller, new object[] { existing, parent });
                    addToView?.Invoke(controller, new object[] { existing });
                    created++;
                }
                byPath[path] = existing;
            }

            int snapshotsCreated = EnsureSnapshots(controllerType, controller, Any);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller); // not SaveAssets: leave other unsaved assets alone
            AssetDatabase.Refresh();
            Debug.Log($"[GameMixerBuilder] {AssetPath}: {created} groups and {snapshotsCreated} snapshots added. " +
                      "Snapshots start identical; set per-type Environment levels and effects in the Audio Mixer window.");
        }

        // A mixer created from script has no view, and AddGroupToCurrentView throws without one.
        static void EnsureView(Type controllerType, Type groupType, Object controller, Object master, BindingFlags any)
        {
            var viewsProp = controllerType.GetProperty("views", any);
            var viewType = viewsProp?.PropertyType.GetElementType();
            if (viewType == null || viewsProp.GetValue(controller) is Array { Length: > 0 }) return;

            object view = Activator.CreateInstance(viewType);
            viewType.GetField("name", any)?.SetValue(view, "View");
            viewType.GetField("guids", any)?.SetValue(view,
                new[] { (GUID)groupType.GetProperty("groupID", any)!.GetValue(master) });
            var views = Array.CreateInstance(viewType, 1);
            views.SetValue(view, 0);
            viewsProp.SetValue(controller, views);
        }

        static int EnsureSnapshots(Type controllerType, Object controller, BindingFlags any)
        {
            var mixer = (AudioMixer)controller;
            var targetProp = controllerType.GetProperty("TargetSnapshot", any)
                             ?? throw new MissingMemberException("TargetSnapshot");
            var clone = controllerType.GetMethod("CloneNewSnapshotFromTarget", any)
                        ?? throw new MissingMethodException("CloneNewSnapshotFromTarget");
            var original = targetProp.GetValue(controller);
            int created = 0;
            foreach (var name in SnapshotNames)
            {
                if (mixer.FindSnapshot(name) is { } found && found.name == name) continue;
                var parameters = clone.GetParameters();
                clone.Invoke(controller, parameters.Length == 1 ? new object[] { false } : Array.Empty<object>());
                var snapshot = (Object)targetProp.GetValue(controller);
                snapshot.name = name;
                created++;
            }
            if (original != null) targetProp.SetValue(controller, original);
            return created;
        }

        static string ManualSteps() =>
            "Create it by hand: Assets/Resources/Audio/Mixer → Create → Audio Mixer named GameMixer. " +
            "Groups under Master: " + string.Join(", ", Groups) + ". " +
            "Snapshots: " + string.Join(", ", SnapshotNames) + ". Code finds groups and snapshots by name.";
    }
}
