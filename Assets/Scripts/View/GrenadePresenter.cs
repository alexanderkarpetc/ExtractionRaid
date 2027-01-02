using System;
using System.Collections.Generic;
using Adapters;
using Constants;
using Session;
using State;
using UnityEngine;
using Object = UnityEngine.Object;

namespace View
{
    public class GrenadePresenter
    {
        readonly GameObject[] _prefabs = new GameObject[GrenadeCatalog.Count];
        readonly GrenadePositionAdapter _positionAdapter;
        readonly Action<Vector3, float> _onBounce;
        readonly GrenadeEffects _effects = new();
        readonly Dictionary<EId, GrenadeView> _views = new();

        public GrenadePresenter(GrenadePositionAdapter positionAdapter, Action<Vector3, float> onBounce)
        {
            _onBounce = onBounce;
            _positionAdapter = positionAdapter;
            for (int i = 0; i < _prefabs.Length; i++)
            {
                string path = "Prefabs/Grenades/" + GrenadeCatalog.Get((GrenadeType)i).ItemId;
                _prefabs[i] = Resources.Load<GameObject>(path);
                if (_prefabs[i] == null)
                    Debug.LogWarning($"[GrenadePresenter] No prefab at Resources/{path}. " +
                                     "Run Raid → Weapons → Set Up Grenades.");
            }
        }

        public void LateTick(RaidSession session)
        {
            if (session == null)
            {
                _effects.Clear();
                return;
            }

            var events = session.ConsumeEvents();

            foreach (var e in events.All)
            {
                switch (e.Type)
                {
                    case RaidEventType.GrenadeSpawned:
                        SpawnView(e, session.RaidState);
                        break;
                    case RaidEventType.GrenadeExploded:
                        _effects.Burst(GrenadeCatalog.Get(e.Grenade), e.Position);
                        break;
                    case RaidEventType.GrenadeDespawned:
                        DespawnView(e.Id);
                        break;
                }
            }

            _effects.Tick(session.RaidState);
        }

        void SpawnView(RaidEvent e, RaidState state)
        {
            var prefab = _prefabs[(int)e.Grenade];
            GameObject go;
            if (prefab != null)
                go = Object.Instantiate(prefab);
            else
            {
                // A plain capsule keeps the throw playable until the prefabs are built.
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.localScale = Vector3.one * 0.15f;
            }
            go.transform.SetPositionAndRotation(e.Position, Quaternion.LookRotation(
                new Vector3(e.Direction.x, 0f, e.Direction.z) + Vector3.forward * 0.0001f));
            var view = go.GetComponent<GrenadeView>();
            if (view == null)
                view = go.AddComponent<GrenadeView>();

            var ownerId = FindOwnerId(e.Id, state);
            bool isOwn = state.PlayerEntity != null && state.PlayerEntity.Id == ownerId;
            view.Initialize(e.Id, e.Direction, GrenadeCatalog.Get(e.Grenade), warnInFlight: !isOwn,
                _positionAdapter.MarkImpacted, _onBounce);
            _views[e.Id] = view;
            _positionAdapter.Register(e.Id, go.transform);
            view.IgnoreCollisionWith(FindOwner(ownerId, isOwn));
        }

        static EId FindOwnerId(EId grenadeId, RaidState state)
        {
            foreach (var grenade in state.Grenades)
                if (grenade.Id == grenadeId) return grenade.OwnerId;
            return EId.None;
        }

        static GameObject FindOwner(EId ownerId, bool isPlayer)
        {
            if (isPlayer)
            {
                var player = Object.FindAnyObjectByType<PlayerView>();
                return player != null ? player.gameObject : null;
            }
            foreach (var bot in Object.FindObjectsByType<BotView>(FindObjectsSortMode.None))
                if (bot.EId == ownerId) return bot.gameObject;
            return null;
        }

        void DespawnView(EId id)
        {
            _positionAdapter.Unregister(id);

            if (_views.TryGetValue(id, out var view))
            {
                if (view != null) Object.Destroy(view.gameObject);
                _views.Remove(id);
            }
        }

        public void Dispose()
        {
            foreach (var kvp in _views)
            {
                if (kvp.Value != null)
                {
                    _positionAdapter.Unregister(kvp.Key);
                    Object.Destroy(kvp.Value.gameObject);
                }
            }

            _views.Clear();
            _effects.Dispose();
        }
    }
}
