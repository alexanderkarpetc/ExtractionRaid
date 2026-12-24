using ApplicationCore;
using Constants;
using State;
using UnityEngine;
using View.UI.Extraction;

namespace View
{
    /// <summary>
    /// Drives the <see cref="ExtractionHudWindow"/> from <see cref="PlayerEntityState"/>:
    ///   * In a zone     → Progress mode, ring fills.
    ///   * Just left zone with partial progress → Interrupted flash for ~1.2s, then hide.
    ///   * App confirmed extraction → Complete mode, then hide; end-of-raid screen takes over.
    /// Display only: <see cref="App.Tick"/> ends the raid whether or not this HUD exists.
    /// </summary>
    public class ExtractionHudPresenter : MonoBehaviour
    {
        const float InterruptedDisplaySeconds = 1.2f;

        ExtractionHudWindow _window;
        bool _triedFind;

        // Internal tracking so we can detect transitions without polluting state.
        bool _wasInZone;
        float _lastProgress;
        bool _showingInterrupted;
        float _interruptedHideAt;
        string _lastZoneLabel = "";

        void Update()
        {
            if (!App.IsInitialized) return;
            var app = App.Instance;
            var session = app.RaidSession;
            var player = session?.RaidState?.PlayerEntity;

            // KIA keeps the stopped session alive for the results screen.
            // Extraction has already cleared the session by the time this runs.
            if (player == null || !session.IsActive)
            {
                if (_wasInZone && app.LastRaidOutcome == RaidOutcome.Extracted)
                {
                    _wasInZone = false;
                    _window.Show(ExtractionHudWindow.HudMode.Complete, 1f, 0f, _lastZoneLabel);
                    return;
                }
                ClearWidget();
                return;
            }

            if (!EnsureWindow()) return;

            bool inZone = player.ActiveExtractionPointId != EId.None;
            float progress = player.ExtractionProgress01;

            // ── In zone → progress mode ────────────────────────
            if (inZone)
            {
                string label = ResolveZoneLabel(session.RaidState, player.ActiveExtractionPointId);
                if (!string.IsNullOrEmpty(label)) _lastZoneLabel = label;
                float duration = Mathf.Max(0.0001f, ExtractionConstants.ExtractDurationSeconds);
                float remaining = Mathf.Max(0f, (1f - progress) * duration);

                _showingInterrupted = false;
                _window.Show(ExtractionHudWindow.HudMode.Progress, progress, remaining, label);
            }
            else
            {
                // ── Out of zone ────────────────────────────────
                bool hadPartial = _wasInZone && _lastProgress > 0f && _lastProgress < 1f;
                if (hadPartial && !_showingInterrupted)
                {
                    _showingInterrupted = true;
                    _interruptedHideAt = Time.unscaledTime + InterruptedDisplaySeconds;
                    _window.Show(ExtractionHudWindow.HudMode.Interrupted, 0f, 0f, _lastZoneLabel);
                }
                else if (_showingInterrupted)
                {
                    if (Time.unscaledTime >= _interruptedHideAt)
                    {
                        _showingInterrupted = false;
                        _window.Hide();
                    }
                }
                else if (_window.IsVisible)
                {
                    _window.Hide();
                }
            }

            _wasInZone = inZone;
            _lastProgress = progress;
        }

        bool EnsureWindow()
        {
            if (_triedFind) return _window != null;
            _triedFind = true;
            _window = ExtractionHudWindow.Instance
                      ?? FindObjectOfType<ExtractionHudWindow>(includeInactive: true);
            return _window != null;
        }

        void ClearWidget()
        {
            _wasInZone = false;
            _lastProgress = 0f;
            _showingInterrupted = false;
            if (_window != null && _window.IsVisible) _window.Hide();
        }

        static string ResolveZoneLabel(RaidState state, EId pointId)
        {
            if (state?.ExtractionPoints == null) return null;
            for (int i = 0; i < state.ExtractionPoints.Count; i++)
                if (state.ExtractionPoints[i].Id == pointId)
                    return state.ExtractionPoints[i].Label;
            return null;
        }
    }
}
