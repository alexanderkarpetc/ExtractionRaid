using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using View.UI;
using Constants;
using State;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Editor
{
    public sealed class ItemIconBrowserWindow : EditorWindow
    {
        const string All = "All categories";
        const string Cached = "Weapon cache";
        const string Built = "Built weapons";
        const string UI = "Assets/Resources/UI/";
        const string Shadows = "UI/Atomic/Surfaces/Shadows/";

        sealed class Entry
        {
            public string Id, Title, Category, Details, Path;
            public Texture2D Shadow;
            public Object Art;
            public int Index;
            public VisualElement Cell;
        }

        [SerializeField] ItemIconRegistryAsset _registry;
        [SerializeField] string _selected = "Medkit", _query = "", _category = All;
        [SerializeField] int _size = 88;
        readonly List<Entry> _items = new();
        readonly List<Entry> _visible = new();
        ScrollView _grid, _detail;
        Label _count;
        DropdownField _filter;

        [MenuItem("Raid/UI/Item Icons")]
        public static void Open() => ShowRegistry(Resources.Load<ItemIconRegistryAsset>("Configs/ItemIconRegistry"));

        public static void ShowRegistry(ItemIconRegistryAsset registry)
        {
            bool existing = HasOpenInstances<ItemIconBrowserWindow>();
            var window = GetWindow<ItemIconBrowserWindow>("Item Icons");
            window.minSize = new Vector2(720, 480);
            if (!existing && !window.docked)
            {
                var main = EditorGUIUtility.GetMainWindowPosition();
                var size = Vector2.Min(main.size * .9f, new Vector2(1152, 736));
                window.position = new Rect(main.center - size / 2, size);
            }
            window._registry = registry;
            window.Reload();
            window.Show();
        }

        void OnEnable() => Undo.undoRedoPerformed += Reload;
        void OnDisable()
        {
            Undo.undoRedoPerformed -= Reload;
            ReleaseCache();
        }
        void OnProjectChange() => Reload();

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(UI + "Theme/_tokens.uss"));
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(UI + "Inventory/_inv-slot.uss"));

            var bar = new Toolbar();
            root.Add(bar);
            var search = new ToolbarSearchField { value = _query, tooltip = "Find by name or item ID" };
            search.style.flexGrow = 1;
            search.RegisterValueChangedCallback(e => { _query = e.newValue; Filter(); });
            bar.Add(search);
            _filter = new DropdownField();
            _filter.style.width = 150;
            _filter.RegisterValueChangedCallback(e => { _category = e.newValue; Filter(); });
            bar.Add(_filter);
            bar.Add(new ToolbarButton(() =>
            {
                search.SetValueWithoutNotify("");
                _query = "";
                _category = Cached;
                Reload();
            }) { text = Cached, tooltip = WeaponIconCache.Folder });
            var size = new SliderInt(56, 144) { value = _size, tooltip = "Grid size" };
            size.style.width = 110;
            size.RegisterValueChangedCallback(e =>
            {
                _size = e.newValue;
                foreach (var item in _items) SetSize(item.Cell, _size);
            });
            bar.Add(size);
            _count = new Label();
            _count.style.alignSelf = Align.Center;
            bar.Add(_count);
            bar.Add(new ToolbarButton(Reload) { text = "Refresh" });

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            root.Add(body);
            _grid = new ScrollView();
            _grid.style.flexGrow = 1;
            _grid.style.flexBasis = 0;
            _grid.style.backgroundImage = Resources.Load<Texture2D>("UI/Atomic/Surfaces/Graphite");
            _grid.contentContainer.style.flexDirection = FlexDirection.Row;
            _grid.contentContainer.style.flexWrap = Wrap.Wrap;
            _grid.contentContainer.style.paddingLeft = 12;
            _grid.contentContainer.style.paddingTop = 12;
            body.Add(_grid);
            _detail = new ScrollView();
            _detail.style.width = 340;
            _detail.style.flexShrink = 0;
            _detail.contentContainer.style.alignItems = Align.Center;
            _detail.contentContainer.style.paddingTop = 10;
            body.Add(_detail);
            if (!_registry) _registry = Resources.Load<ItemIconRegistryAsset>("Configs/ItemIconRegistry");
            Reload();
        }

        void Reload()
        {
            if (_grid == null) return;
            ReleaseCache();
            _items.Clear();
            if (_registry)
            {
                for (int i = 0; i < _registry.Entries.Length; i++)
                {
                    var row = _registry.Entries[i];
                    if (string.IsNullOrEmpty(row.DefinitionId)) continue;
                    var def = ItemDefinition.Get(row.DefinitionId);
                    Add(row.DefinitionId, def?.DisplayName ?? row.DefinitionId,
                        def?.Category.ToString() ?? "Unclassified", row.Icon, i);
                }
            }
            foreach (var tex in Resources.LoadAll<Texture2D>("UI/WeaponIcons"))
                if (tex.name.StartsWith("Icon_Weapon_", StringComparison.Ordinal))
                    Add(tex.name, tex.name.Substring("Icon_Weapon_".Length).Replace('_', ' '), Built, tex, -1);

            LoadCache();
            var categories = _items.Select(i => i.Category).Distinct().OrderBy(c => c).ToList();
            if (!categories.Contains(Cached)) categories.Add(Cached);
            categories.Insert(0, All);
            if (!categories.Contains(_category)) _category = All;
            _filter.choices = categories;
            _filter.SetValueWithoutNotify(_category);
            Filter();
        }

        void Add(string id, string title, string category, Object art, int index)
        {
            Add(new Entry { Id = id, Title = title, Category = category, Art = art, Index = index });
        }

        void ReleaseCache()
        {
            foreach (var item in _items)
            {
                if (item.Path == null) continue;
                if (item.Art) DestroyImmediate(item.Art);
                if (item.Shadow) DestroyImmediate(item.Shadow);
            }
        }

        void LoadCache()
        {
            var folder = WeaponIconCache.Folder;
            if (!Directory.Exists(folder)) return;
            string[] files;
            try { files = Directory.GetFiles(folder, "*.png"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Cannot list weapon icons: {ex.Message}");
                return;
            }
            if (files.Length == 0) return;
            var names = BuildNames();
            var cached = new List<Entry>();
            foreach (string path in files)
            {
                string hash = Path.GetFileNameWithoutExtension(path);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = hash, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp
                };
                try
                {
                    if (!texture.LoadImage(File.ReadAllBytes(path)) || texture.width != 256 || texture.height != 256)
                    {
                        DestroyImmediate(texture);
                        continue;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UnityException)
                {
                    DestroyImmediate(texture);
                    Debug.LogWarning($"Cannot read {path}: {ex.Message}");
                    continue;
                }
                var shadow = WeaponIconCache.MakeShadow(texture);
                shadow.hideFlags = HideFlags.HideAndDontSave;
                texture.Apply(false, true);
                names.TryGetValue(hash, out var name);
                cached.Add(new Entry
                {
                    Id = hash, Title = name.title ?? "Unknown build", Details = name.mods ?? hash,
                    Category = Cached, Index = -1, Art = texture, Shadow = shadow, Path = path
                });
            }
            foreach (var item in cached.OrderBy(i => i.Title).ThenBy(i => i.Details)) Add(item);
        }

        // Existing cache files contain only a hash. Match the current visible combinations
        // without instantiating models. Unknown or retired builds still have a preview.
        static Dictionary<string, (string title, string mods)> BuildNames()
        {
            var names = new Dictionary<string, (string, string)>();
            var db = Resources.Load<CoreDefinitionDatabase>("WeaponBuilder/CoreDefinitionDatabase");
            if (!db) return names;
            var slots = db.Attachments.Where(a => a && a.ModelPrefab).GroupBy(a => a.Slot).ToArray();
            var mods = new List<AttachmentDefinition>();
            foreach (var payload in db.Payloads.Where(p => p))
            foreach (var delivery in db.Deliveries.Where(d => d))
            {
                var build = new WeaponConfiguration(new PayloadCoreInstance(payload.Id, default),
                    new DeliveryCoreInstance(delivery.Id, default), null, 0);
                Visit(0);

                void Visit(int slot)
                {
                    if (slot < slots.Length)
                    {
                        Visit(slot + 1);
                        foreach (var mod in slots[slot])
                        {
                            mods.Add(mod);
                            Visit(slot + 1);
                            mods.RemoveAt(mods.Count - 1);
                        }
                        return;
                    }
                    build.Attachments = mods.Select(m => new AttachmentInstance(m.Slot, m.Id)).ToArray();
                    string key = WeaponIconCache.VisualKey(build, _ => true);
                    names[Hash128.Compute(key).ToString()] = (payload.Id + " / " + delivery.Id,
                        mods.Count == 0 ? "Base" : string.Join(" + ", mods.Select(m => m.DisplayName)));
                }
            }
            return names;
        }

        void Add(Entry item)
        {
            item.Cell = Slot(item.Art, _size, item.Shadow);
            item.Cell.AddToClassList("inv-slot--bp");
            item.Cell.tooltip = item.Title + "\n" + (item.Details ?? item.Id);
            item.Cell.RegisterCallback<ClickEvent>(_ => Select(item));
            _items.Add(item);
        }

        static void SetSize(VisualElement cell, int size)
        {
            cell.style.width = size;
            cell.style.height = size;
        }

        // Use the inventory's actual slot styles and atlas sub-sprites, without gameplay bindings.
        static VisualElement Slot(Object art, int size, Texture2D mask)
        {
            var cell = new VisualElement();
            cell.AddToClassList("inv-slot");
            SetSize(cell, size);
            cell.style.flexShrink = 0;
            if (!art)
            {
                cell.Add(new Label("Missing"));
                return cell;
            }
            cell.AddToClassList("has-item");
            if (!mask) mask = Resources.Load<Texture2D>(Shadows + art.name);
            if (mask)
            {
                var shadow = new VisualElement();
                shadow.AddToClassList("item-shadow");
                shadow.style.backgroundImage = mask;
                cell.Add(shadow);
            }
            var picture = new VisualElement();
            picture.AddToClassList("inv-slot__icon");
            picture.style.backgroundImage = art is Sprite s ? new StyleBackground(s) : new StyleBackground((Texture2D)art);
            cell.Add(picture);
            return cell;
        }

        void Filter()
        {
            _grid.Clear();
            _visible.Clear();
            foreach (var item in _items)
            {
                if (_category != All && item.Category != _category) continue;
                if (!item.Title.Contains(_query, StringComparison.OrdinalIgnoreCase) &&
                    !item.Id.Contains(_query, StringComparison.OrdinalIgnoreCase) &&
                    item.Details?.Contains(_query, StringComparison.OrdinalIgnoreCase) != true) continue;
                _visible.Add(item);
                _grid.Add(item.Cell);
            }
            _count.text = $"  {_visible.Count} / {_items.Count}  ";
            _grid.scrollOffset = Vector2.zero;
            Select(_visible.Find(i => i.Id == _selected) ?? _visible.FirstOrDefault());
        }

        void Select(Entry item)
        {
            _detail.Clear();
            if (item == null)
            {
                _detail.Add(new Label(_category == Cached && _query.Length == 0
                    ? "No cached builds. Show a weapon in game, then Refresh." : "No matching icons"));
                return;
            }
            _selected = item.Id;
            foreach (var candidate in _items)
                candidate.Cell.EnableInClassList("selected", candidate == item);

            var nav = new VisualElement();
            nav.style.flexDirection = FlexDirection.Row;
            void Move(int step)
            {
                var next = _visible[(_visible.IndexOf(item) + step + _visible.Count) % _visible.Count];
                Select(next);
                _grid.ScrollTo(next.Cell);
            }
            nav.Add(new Button(() => Move(-1)) { text = "‹" });
            var title = new Label(item.Title);
            title.style.width = 232;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            nav.Add(title);
            nav.Add(new Button(() => Move(1)) { text = "›" });
            _detail.Add(nav);
            var description = new Label(item.Details ?? (item.Category + "  ·  " + item.Id));
            description.style.maxWidth = 306;
            description.style.whiteSpace = WhiteSpace.Normal;
            _detail.Add(description);
            var stage = new VisualElement();
            stage.style.backgroundImage = _grid.style.backgroundImage;
            stage.style.alignItems = Align.Center;
            stage.style.marginTop = stage.style.marginBottom = 8;
            stage.style.paddingTop = stage.style.paddingBottom = 8;
            stage.style.width = 312;
            var sizes = new VisualElement();
            sizes.style.flexDirection = FlexDirection.Row;
            sizes.style.alignItems = Align.Center;
            sizes.style.marginTop = 8;
            var info = new Label();
            var ping = new Button { text = "Show in Project" };
            Object current = null;
            if (item.Path != null)
            {
                ping.text = "Show PNG in folder";
                ping.clicked += () => EditorUtility.RevealInFinder(item.Path);
            }
            else ping.clicked += () => EditorGUIUtility.PingObject(current);
            void Preview(Object art)
            {
                current = art;
                ping.SetEnabled(art);
                ping.tooltip = item.Path ?? (art ? AssetDatabase.GetAssetPath(art) : "");
                info.text = "Missing sprite";
                if (art)
                {
                    var dimensions = art is Sprite sprite ? sprite.rect.size :
                        new Vector2(((Texture2D)art).width, ((Texture2D)art).height);
                    var status = item.Shadow || Resources.Load<Texture2D>(Shadows + art.name) ? "Shadow ready" : "No shadow";
                    info.text = $"{dimensions.x} × {dimensions.y}  ·  {status}";
                }
                stage.Clear();
                stage.Add(Slot(art, 288, item.Shadow));
                sizes.Clear();
                foreach (int size in new[] { 80, 112 })
                {
                    var sample = Slot(art, size, item.Shadow);
                    sample.style.marginLeft = sample.style.marginRight = 8;
                    sizes.Add(sample);
                }
                stage.Add(sizes);
            }
            Preview(item.Art);
            _detail.Add(stage);
            _detail.Add(new Label("Backpack  ·  80 px  /  112 px"));
            _detail.Add(info);
            _detail.Add(ping);
            if (item.Index < 0)
            {
                _detail.Add(new Label(item.Path == null ? "Loaded from UI/WeaponIcons" : "Local cache  ·  Read only"));
                return;
            }
            var field = new ObjectField { objectType = typeof(Sprite), allowSceneObjects = false, value = item.Art };
            field.tooltip = "Preview a sprite here. Assign updates the registry. Undo with Ctrl+Z.";
            field.style.width = 292;
            _detail.Add(field);
            var apply = new Button(() => Assign(item, (Sprite)field.value)) { text = "Assign sprite" };
            apply.SetEnabled(false);
            field.RegisterValueChangedCallback(e =>
            {
                var next = e.newValue ? e.newValue : item.Art;
                Preview(next);
                apply.SetEnabled(next && next != item.Art && !Application.isPlaying);
            });
            _detail.Add(apply);
        }

        void Assign(Entry item, Sprite sprite)
        {
            if (Application.isPlaying || !sprite || !_registry) return;
            var path = AssetDatabase.GetAssetPath(sprite);
            if (AssetDatabase.GetDependencies(path, true).Any(p =>
                p.Contains("PolygonApocalypse", StringComparison.OrdinalIgnoreCase)))
            {
                ShowNotification(new GUIContent("Excluded legacy asset"));
                return;
            }
            using var data = new SerializedObject(_registry);
            var entries = data.FindProperty("_entries");
            if (item.Index >= entries.arraySize ||
                entries.GetArrayElementAtIndex(item.Index).FindPropertyRelative("DefinitionId").stringValue != item.Id)
            {
                Reload();
                return;
            }
            entries.GetArrayElementAtIndex(item.Index).FindPropertyRelative("Icon").objectReferenceValue = sprite;
            data.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(_registry);
            Reload();
        }
    }
}
