using System.Collections.Generic;
using ApplicationCore;
using Constants;
using State;
using UnityEngine;
using View.UI.Notifications;

namespace View
{
    /// <summary>
    /// Arena world cues: a team-colored ring under every player, a name over remote ones and
    /// a beacon on every gun crate. Driven by state, after the character views have moved.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public class ArenaWorldMarkers : MonoBehaviour
    {
        const int RingSegments = 32;
        const float RingRadius = 0.7f;
        static readonly Color CrateColor = new(1f, 0.75f, 0.2f);

        readonly Dictionary<EId, GameObject> _players = new();
        readonly Dictionary<EId, GameObject> _crates = new();
        readonly HashSet<EId> _alive = new();
        readonly List<EId> _gone = new();
        Material _ringMaterial;

        void LateUpdate()
        {
            var raid = App.IsInitialized ? App.Instance.RaidSession?.RaidState : null;
            if (raid?.Arena == null) return;

            SyncPlayers(raid);
            SyncCrates(raid);
        }

        void SyncPlayers(RaidState raid)
        {
            _alive.Clear();
            if (raid.PlayerEntity != null)
                Place(raid.PlayerEntity.Id, raid.Arena.LocalTeam, null, raid.PlayerEntity.Position, true);
            foreach (var bot in raid.Bots)
                if (bot.IsRemote && bot.Remote.IsPlayer)
                    Place(bot.Id, bot.Team, bot.DisplayName, bot.Position, bot.IsVisibleToPlayer);
            RemoveGone(_players);
        }

        void Place(EId id, ArenaTeam team, string label, Vector3 position, bool visible)
        {
            _alive.Add(id);
            if (!_players.TryGetValue(id, out var marker))
            {
                marker = CreateMarker(team == ArenaTeam.Blue
                    ? ArenaConstants.BlueColor
                    : ArenaConstants.RedColor, label);
                _players[id] = marker;
            }
            marker.transform.position = position;
            marker.SetActive(visible);
        }

        void SyncCrates(RaidState raid)
        {
            _alive.Clear();
            bool appeared = false;
            foreach (var lootable in raid.Lootables)
            {
                if (lootable.TypeId != ArenaConstants.CrateTypeId) continue;
                _alive.Add(lootable.Id);
                if (_crates.ContainsKey(lootable.Id)) continue;

                var beacon = WorldBeacon.Create(lootable.Position, "ArenaCrateBeacon");
                beacon.Color = CrateColor;
                beacon.GroundRadius = 2.2f;
                beacon.BeamHalfWidth = 0.6f;
                _crates[lootable.Id] = beacon.gameObject;
                appeared = true;
            }
            RemoveGone(_crates);

            if (appeared && NotificationOverlay.Instance != null)
                NotificationOverlay.Instance.Push(NotificationKind.Loot, "ARENA", "Gun crate dropped",
                    "Look for the golden beam.");
        }

        void RemoveGone(Dictionary<EId, GameObject> markers)
        {
            _gone.Clear();
            foreach (var id in markers.Keys)
                if (!_alive.Contains(id)) _gone.Add(id);
            foreach (var id in _gone)
            {
                Destroy(markers[id]);
                markers.Remove(id);
            }
        }

        GameObject CreateMarker(Color color, string label)
        {
            var marker = new GameObject("ArenaPlayerMarker");
            var ring = marker.AddComponent<LineRenderer>();
            if (_ringMaterial == null) _ringMaterial = new Material(Shader.Find("Sprites/Default"));
            ring.sharedMaterial = _ringMaterial;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.widthMultiplier = 0.08f;
            ring.startColor = ring.endColor = color;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.positionCount = RingSegments;
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / RingSegments;
                ring.SetPosition(i, new Vector3(
                    Mathf.Cos(angle) * RingRadius, 0.06f, Mathf.Sin(angle) * RingRadius));
            }

            if (!string.IsNullOrEmpty(label))
            {
                var labelObject = new GameObject("Name");
                labelObject.transform.SetParent(marker.transform, false);
                labelObject.transform.localPosition = new Vector3(0f, 2.9f, 0f);
                var text = labelObject.AddComponent<TextMesh>();
                text.text = label;
                text.characterSize = 0.12f;
                text.fontSize = 48;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = color;
                labelObject.AddComponent<BillboardText>();
            }
            return marker;
        }

        void OnDestroy()
        {
            foreach (var marker in _players.Values) Destroy(marker);
            foreach (var crate in _crates.Values) Destroy(crate);
            if (_ringMaterial != null) Destroy(_ringMaterial);
        }
    }
}
