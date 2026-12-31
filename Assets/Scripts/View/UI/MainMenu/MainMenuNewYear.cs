using UnityEngine;

namespace View.UI.MainMenu
{
    public partial class MainMenuController
    {
        [Header("Camp event")]
        [SerializeField] bool newYear = true;
        public bool NewYear { get => newYear; set => newYear = value; }

        bool _appliedNewYear;
        bool NewYearChanged => _appliedNewYear != newYear;
        Transform _winter;
        Sprite[] _winterSprites;
        Material _snowMaterial;

        void SyncNewYear(bool camp)
        {
            _appliedNewYear = newYear;
            if (!camp || !newYear)
            {
                ReleaseNewYear();
                return;
            }

            if (!_winter)
            {
                var atlas = Resources.Load<Texture2D>("UI/MainMenu/NewYear");
                if (!atlas) return;
                _winter = new GameObject("Camp New Year") { hideFlags = HideFlags.HideAndDontSave }.transform;
                _winter.SetParent(_backplate.transform, false);
                BuildDecorations(atlas);
                var shader = Resources.Load<Shader>("UI/MainMenu/NewYearSnow");
                if (shader && shader.isSupported && Application.IsPlaying(gameObject))
                {
                    _snowMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    Snowfall("Distant snow", 36, 2.9f, 36, .58f);
                    Snowfall("Near snow", 74, 6.4f, 13, .78f);
                }
            }

            // Same top-left design coordinates as CampAtmosphere, before viewport cropping.
            var frame = _frameSprite.rect;
            _winter.localPosition = new Vector3(-frame.center.x, _camp.height - frame.center.y, 0) / 100;
            _winter.localScale = new Vector3(_camp.width / 1376f, _camp.height / 768f, 1) / 100;
        }

        GameObject WinterObject(string label)
        {
            var go = new GameObject(label) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(_winter, false);
            return go;
        }

        void BuildDecorations(Texture2D atlas)
        {
            Sprite Cut(float x, float y, float width, float height)
            {
                var rect = new Rect(x, atlas.height - y - height, width, height);
                var sprite = Sprite.Create(atlas, rect, Vector2.one * .5f, 1, 0, SpriteMeshType.FullRect);
                sprite.hideFlags = HideFlags.HideAndDontSave;
                return sprite;
            }
            _winterSprites = new[] { Cut(10, 54, 628, 566), Cut(661, 150, 574, 410),
                Cut(0, 648, 1254, 184), Cut(0, 855, 1254, 168), Cut(0, 1040, 1254, 163) };

            void Place(string label, int part, float x, float y, float w, float h, float tilt = 0, bool shade = false)
            {
                var go = WinterObject(label);
                var sprite = _winterSprites[part];
                go.transform.localPosition = new Vector3(x, -y, 0);
                go.transform.localScale = new Vector3(w / sprite.rect.width, h / sprite.rect.height, 1);
                go.transform.localRotation = Quaternion.Euler(0, 0, tilt);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sharedMaterial = _stationMaterial;
                if (part >= 2)
                    renderer.color = shade ? new Color(.54f, .58f, .79f, .92f) : new Color(.89f, .87f, .98f);
                renderer.sortingOrder = short.MinValue + 1;
            }
            Place("Traveler hat", 0, 1040, 329, 86, 67, 7);
            Place("Cat hat", 1, 873, 466, 34, 26, -7);
            Place("Tent ridge", 4, 1333, 298, 133, 16, -3);
            Place("Log", 2, 1231, 542, 121, 12, 2);
            Place("Log end", 3, 843, 563, 39, 7, 9);
            Place("Right rock", 2, 1317, 577, 162, 24, -3);
            Place("Near rock", 4, 1147, 685, 208, 36, 9);
            Place("Near rock rim", 2, 1268, 681, 159, 29, -11);
            Place("Small rock", 3, 1122, 640, 115, 15, 4);
            Place("Left ledge", 3, 305, 542, 176, 24, -16, true);
            Place("Left rock", 4, 207, 637, 239, 46, 12, true);
            Place("Left rock rim", 2, 341, 640, 179, 37, -17, true);
            Place("Ground", 4, 645, 703, 257, 28, 11);
            Place("Ground edge", 3, 847, 749, 305, 41, 9, true);
            Place("Pine bough", 4, 580, 80, 162, 26, -6, true);
            Place("Pine tip", 2, 458, 169, 112, 17, -12, true);
            Place("Lower bough", 3, 375, 324, 134, 18, -25, true);
        }

        void Snowfall(string label, float speed, float size, float rate, float opacity)
        {
            var go = WinterObject(label);
            go.transform.localPosition = new Vector3(650, 12, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.startLifetime = 1050 / speed;
            main.duration = main.startLifetime.constant;
            main.prewarm = true;
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(size * .45f, size);
            main.maxParticles = 1200;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.82f,.86f,1,opacity * .5f), new Color(1,.96f,.94f,opacity));
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1880, 8, .01f);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-.08f * speed, .25f * speed);
            velocity.y = new ParticleSystem.MinMaxCurve(-1.15f * speed, -.8f * speed);
            velocity.z = new ParticleSystem.MinMaxCurve(0, 0);
            var noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = true;
            noise.strengthX = 7;
            noise.strengthY = 1;
            noise.strengthZ = 0;
            noise.frequency = .06f;
            noise.scrollSpeed = .16f;
            noise.damping = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _snowMaterial;
            renderer.sortingOrder = short.MinValue + 2;
            ps.Play();
        }

        void ReleaseNewYear()
        {
            if (_winter) ReleaseTransient(_winter.gameObject);
            if (_snowMaterial) ReleaseTransient(_snowMaterial);
            if (_winterSprites != null)
                foreach (var sprite in _winterSprites)
                    if (sprite) ReleaseTransient(sprite);
            _winterSprites = null;
            _winter = null;
            _snowMaterial = null;
        }
    }
}
