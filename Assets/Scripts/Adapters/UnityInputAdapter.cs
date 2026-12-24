using System;
using UnityEngine;
using UnityEngine.InputSystem;
using View;

namespace Adapters
{
    public interface IWorkbenchPointer
    {
        void RegisterMachine(View.SpawnPoints.WorkbenchSpawnPoint point);
        void ClearMachines();
        State.EId ConsumeMachineClick();
    }

    public class UnityInputAdapter : IInputAdapter, IDisposable, IWorkbenchPointer
    {
        readonly System.Collections.Generic.List<(View.SpawnPoints.WorkbenchSpawnPoint point, Renderer body)> _machines = new();
        int _consumedClickFrame = -1;

        public void RegisterMachine(View.SpawnPoints.WorkbenchSpawnPoint point)
        {
            if (point.TryGetComponent<Renderer>(out var body))
                _machines.Add((point, body));
        }

        public void ClearMachines() => _machines.Clear();

        public State.EId ConsumeMachineClick()
        {
            var mouse = Mouse.current;
            if (BlockGameplayInput || IsPointerOverUi || !_camera || mouse == null
                || !mouse.leftButton.wasPressedThisFrame) return State.EId.None;

            var ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            foreach (var (point, body) in _machines)
            {
                if (!point || !body || point.RuntimeState?.IsPlayerInInteractionZone != true) continue;
                var local = body.worldToLocalMatrix;
                var hit = new Ray(local.MultiplyPoint3x4(ray.origin), local.MultiplyVector(ray.direction));
                if (!body.localBounds.IntersectRay(hit)) continue;
                _consumedClickFrame = Time.frameCount;
                return point.RuntimeState.Id;
            }
            return State.EId.None;
        }

        readonly InputSystem_Actions _actions;
        Camera _camera;
        Transform _muzzlePoint;

        // Per-frame convergence cache (single Physics.Raycast, reused by both properties)
        int _convergenceFrame = -1;
        Vector3? _cachedConvergence;
        Collider _cachedConvergenceCollider;

        // Weapon aim screen pos (set by AimingSystem, includes recoil)
        Vector2 _weaponAimScreenPos;

        public bool BlockGameplayInput { get; set; }
        public bool IsPointerOverUi { get; set; }

        public UnityInputAdapter()
        {
            _actions = new InputSystem_Actions();
            ControlBindings.Changed += ApplyBindings;
            ApplyBindings();
            _actions.Player.Enable();
        }

        void ApplyBindings()
        {
            var player = _actions.Player;
            Override(player.Move, "<Keyboard>/w", "W");
            Override(player.Move, "<Keyboard>/s", "S");
            Override(player.Move, "<Keyboard>/a", "A");
            Override(player.Move, "<Keyboard>/d", "D");
            Override(player.Sprint, "<Keyboard>/leftShift", "Shift");
            Override(player.Attack, "<Mouse>/leftButton", "LMB");
        }

        static void Override(InputAction action, string path, string id)
        {
            var control = ControlBindings.Button(id);
            if (control == null) return;
            string device = control.device is Mouse ? "<Mouse>/" : "<Keyboard>/";
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].path == path)
                    action.ApplyBindingOverride(i, device + control.name);
        }

        public Vector2 MoveInput => BlockGameplayInput ? Vector2.zero : _actions.Player.Move.ReadValue<Vector2>();
        public bool SprintPressed => !BlockGameplayInput && _actions.Player.Sprint.IsPressed();
        // Attack/ADS are extra-gated on IsPointerOverUi — clicking on a UI panel
        // never produces a shot, but walk + other inputs continue to work.
        public bool AttackPressed => _consumedClickFrame != Time.frameCount && !BlockGameplayInput && !IsPointerOverUi && _actions.Player.Attack.IsPressed();
        public bool AttackJustPressed => _consumedClickFrame != Time.frameCount && !BlockGameplayInput && !IsPointerOverUi && _actions.Player.Attack.WasPressedThisFrame();

        void UpdateConvergence()
        {
            int frame = Time.frameCount;
            if (frame == _convergenceFrame) return;
            _convergenceFrame = frame;
            _cachedConvergence = null;
            _cachedConvergenceCollider = null;

            if (_camera == null) return;

            // Use weapon aim screen position (includes recoil) instead of raw mouse
            var aimPos = _weaponAimScreenPos;
            var ray = _camera.ScreenPointToRay(new Vector3(aimPos.x, aimPos.y, 0f));

            if (!Physics.Raycast(ray, out var hit, 200f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                return;

            // Skip player's own collider
            if (_muzzlePoint != null && hit.transform.root == _muzzlePoint.root)
                return;

            // Skip other projectiles
            if (hit.collider.GetComponent<ProjectileView>() != null)
                return;

            _cachedConvergence = hit.point;
            _cachedConvergenceCollider = hit.collider;
        }

        public Vector3 AimWorldPoint
        {
            get
            {
                if (_camera == null) return Vector3.zero;

                // Always use ground plane for smooth crosshair tracking (no snapping)
                var mousePos = Mouse.current?.position.ReadValue() ?? Vector2.zero;
                var ray = _camera.ScreenPointToRay(new Vector3(mousePos.x, mousePos.y, 0f));
                var plane = new Plane(Vector3.up, Vector3.zero);

                if (plane.Raycast(ray, out var dist))
                    return ray.GetPoint(dist);

                return Vector3.zero;
            }
        }

        public Vector3 MuzzleWorldPoint =>
            _muzzlePoint != null ? _muzzlePoint.position : Vector3.zero;

        public Transform IgnoreCollisionRoot =>
            _muzzlePoint != null ? _muzzlePoint.root : null;

        public Vector3 CameraWorldPosition =>
            _camera != null ? _camera.transform.position : Vector3.zero;

        public Vector3? ConvergencePoint
        {
            get
            {
                UpdateConvergence();
                return _cachedConvergence;
            }
        }

        public Collider ConvergenceCollider
        {
            get
            {
                UpdateConvergence();
                return _cachedConvergenceCollider;
            }
        }

        public int HotbarSlotPressed
        {
            get
            {
                if (BlockGameplayInput) return -1;
                var kb = Keyboard.current;
                if (kb == null) return -1;

                for (int i = 0; i < 2; i++)
                {
                    if (kb[ControlBindings.Bound(ControlBindings.Slots[i])].wasPressedThisFrame)
                        return i;
                }

                return -1;
            }
        }

        public bool InventoryTogglePressed
        {
            get
            {
                var kb = Keyboard.current;
                return kb != null && kb[Adapters.ControlBindings.Bound("Tab")].wasPressedThisFrame;
            }
        }

        public bool PickUpPressed
        {
            get
            {
                if (BlockGameplayInput) return false;
                var kb = Keyboard.current;
                return kb != null && kb[Adapters.ControlBindings.Bound("F")].wasPressedThisFrame;
            }
        }

        public bool InteractPressed
        {
            get
            {
                if (BlockGameplayInput) return false;
                var kb = Keyboard.current;
                return kb != null && kb[Adapters.ControlBindings.Bound("E")].wasPressedThisFrame;
            }
        }

        public bool ReloadPressed
        {
            get
            {
                if (BlockGameplayInput) return false;
                var kb = Keyboard.current;
                return kb != null && kb[Adapters.ControlBindings.Bound("R")].wasPressedThisFrame;
            }
        }

        public bool SwitchAmmoPressed
        {
            get
            {
                if (BlockGameplayInput) return false;
                var kb = Keyboard.current;
                return kb != null && kb[Adapters.ControlBindings.Bound("B")].wasPressedThisFrame;
            }
        }

        public bool DodgePressed
        {
            get
            {
                if (BlockGameplayInput) return false;
                var kb = Keyboard.current;
                return kb != null && kb[Adapters.ControlBindings.Bound("Space")].wasPressedThisFrame;
            }
        }

        public bool GrenadePressed
        {
            get
            {
                if (BlockGameplayInput) return false;
                var kb = Keyboard.current;
                return kb != null && kb[Adapters.ControlBindings.Bound("G")].wasPressedThisFrame;
            }
        }

        public int QuickSlotPressed
        {
            get
            {
                if (BlockGameplayInput) return -1;
                var kb = Keyboard.current;
                if (kb == null) return -1;

                for (int i = 0; i < ControlBindings.Slots.Length - 2; i++)
                {
                    if (kb[ControlBindings.Bound(ControlBindings.Slots[i + 2])].wasPressedThisFrame)
                        return i;
                }

                return -1;
            }
        }

        public int QuickSlotHeld
        {
            get
            {
                if (BlockGameplayInput) return -1;
                var kb = Keyboard.current;
                if (kb == null) return -1;

                for (int i = 0; i < ControlBindings.Slots.Length - 2; i++)
                {
                    if (kb[ControlBindings.Bound(ControlBindings.Slots[i + 2])].IsPressed())
                        return i;
                }

                return -1;
            }
        }

        public bool AdsPressed => !BlockGameplayInput && !IsPointerOverUi && (ControlBindings.Button("RMB")?.isPressed ?? false);

        public bool AttackJustReleased => !BlockGameplayInput && !IsPointerOverUi && _actions.Player.Attack.WasReleasedThisFrame();

        public void SetCamera(Camera camera)
        {
            _camera = camera;
        }

        public void SetMuzzlePoint(Transform muzzlePoint)
        {
            _muzzlePoint = muzzlePoint;
        }

        public Vector2 WorldToScreen(Vector3 worldPoint)
        {
            if (_camera == null) return Vector2.zero;
            var sp = _camera.WorldToScreenPoint(worldPoint);
            return new Vector2(sp.x, sp.y);
        }

        public void SetWeaponAimScreenPos(Vector2 screenPos)
        {
            _weaponAimScreenPos = screenPos;
            // Invalidate convergence cache so next query recalculates with new aim pos
            _convergenceFrame = -1;
        }

        public void Dispose()
        {
            ControlBindings.Changed -= ApplyBindings;
            _actions.Player.Disable();
            _actions.Dispose();
        }
    }
}
