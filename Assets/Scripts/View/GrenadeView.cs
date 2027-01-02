using System;
using System.Collections;
using Constants;
using State;
using UnityEngine;

namespace View
{
    /// <summary>
    /// The thrown body. Flies with the tuned gravity and tumbles. Landing keeps a set share of the
    /// speed, so it hops and skids a little further along the throw and then stops.
    /// </summary>
    public class GrenadeView : MonoBehaviour
    {
        public EId EId { get; private set; }

        Rigidbody _rb;
        LineRenderer _radiusLine;
        PhysicsMaterial _physicsMaterial;
        GrenadeSpec _spec;
        Action<EId> _onImpact;
        Action<Vector3, float> _onBounce;
        Vector3 _flightVelocity; // before the physics step that resolves a hit
        float _nextBounceTime;
        bool _landed;
        bool _touchedFloor;
        bool _warnInFlight;
        float _floorY;

        const int RadiusSegments = 48;
        const float IgnoreOwnerDuration = 0.5f;
        const float TumbleSpeed = 13f;          // rad/s, end over end along the throw
        const float SkidSpeedKept = 0.35f;      // of the horizontal speed, on the first floor hit
        const float HopSpeedKept = 0.22f;       // of the falling speed
        const float WallSpeedKept = 0.6f;
        const float ImpactSpinKept = 0.5f;
        const float LandedDamping = 0.6f;
        const float LandedSpinDamping = 3f;
        const float BounceSoundInterval = 0.08f;
        const float MinBounceSpeed = 1f;

        public void Initialize(EId id, Vector3 velocity, GrenadeSpec spec, bool warnInFlight, Action<EId> onImpact,
            Action<Vector3, float> onBounce)
        {
            EId = id;
            _spec = spec;
            _onImpact = onImpact;
            _onBounce = onBounce;
            _flightVelocity = velocity;
            _warnInFlight = warnInFlight;
            _floorY = transform.position.y - GrenadeConstants.LaunchHeight;
            _rb = GetComponent<Rigidbody>();
            if (_rb == null)
                _rb = gameObject.AddComponent<Rigidbody>();

            _rb.mass = 0.6f;
            _rb.useGravity = false; // FixedUpdate applies the same gravity as the aim line
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
            _rb.maxAngularVelocity = 30f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _rb.linearVelocity = velocity;

            var forward = new Vector3(velocity.x, 0f, velocity.z).normalized;
            _rb.angularVelocity = Vector3.Cross(Vector3.up, forward) * TumbleSpeed
                + UnityEngine.Random.insideUnitSphere * 3f;

            _physicsMaterial = new PhysicsMaterial("Grenade")
            {
                bounciness = 0.2f,
                dynamicFriction = 0.3f,
                staticFriction = 0.35f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };
            foreach (var body in GetComponentsInChildren<Collider>())
                body.sharedMaterial = _physicsMaterial;

            CreateRadiusCircle();
        }

        void FixedUpdate()
        {
            if (_rb == null) return;
            _flightVelocity = _rb.linearVelocity;
            _rb.AddForce(GrenadeConstants.Gravity, ForceMode.Acceleration);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (_spec == null) return;

            float hitSpeed = collision.relativeVelocity.magnitude;
            if (hitSpeed >= MinBounceSpeed && Time.time >= _nextBounceTime)
            {
                _nextBounceTime = Time.time + BounceSoundInterval;
                _onBounce?.Invoke(transform.position, hitSpeed);
            }

            // Later contacts are plain physics. The first ones are scripted: friction at the moment of
            // landing would otherwise eat the whole throw and stop the grenade on the spot.
            if (!_touchedFloor)
            {
                bool floor = collision.GetContact(0).normal.y > 0.6f;
                if (floor)
                {
                    _touchedFloor = true;
                    _rb.linearVelocity = new Vector3(_flightVelocity.x * SkidSpeedKept,
                        Mathf.Max(0f, -_flightVelocity.y) * HopSpeedKept, _flightVelocity.z * SkidSpeedKept);
                    _rb.linearDamping = LandedDamping;
                    _rb.angularDamping = LandedSpinDamping;
                }
                else
                    _rb.linearVelocity *= WallSpeedKept;
                _rb.angularVelocity *= ImpactSpinKept;
            }

            int layer = collision.collider.gameObject.layer;
            bool isBody = layer == LayerUtils.Player || layer == LayerUtils.Bot;
            if (_landed || (isBody && !_spec.BurstsOnBodies)) return;
            _landed = true;
            _onImpact?.Invoke(EId);
        }

        public void IgnoreCollisionWith(GameObject owner)
        {
            if (owner == null) return;

            var grenadeColliders = GetComponentsInChildren<Collider>();
            var ownerColliders = owner.GetComponentsInChildren<Collider>();

            foreach (var gc in grenadeColliders)
                foreach (var oc in ownerColliders)
                    Physics.IgnoreCollision(gc, oc, true);

            StartCoroutine(ReenableCollision(grenadeColliders, ownerColliders));
        }

        IEnumerator ReenableCollision(Collider[] grenadeColliders, Collider[] ownerColliders)
        {
            yield return new WaitForSeconds(IgnoreOwnerDuration);

            foreach (var gc in grenadeColliders)
            {
                if (gc == null) yield break;
                foreach (var oc in ownerColliders)
                {
                    if (oc == null) continue;
                    Physics.IgnoreCollision(gc, oc, false);
                }
            }
        }

        void CreateRadiusCircle()
        {
            var go = new GameObject("ExplosionRadius");
            go.transform.SetParent(transform);
            _radiusLine = go.AddComponent<LineRenderer>();
            _radiusLine.startWidth = 0.03f;
            _radiusLine.endWidth = 0.03f;
            _radiusLine.material = new Material(Shader.Find("Sprites/Default"));
            var color = _spec.Color;
            color.a = 0.45f;
            _radiusLine.startColor = color;
            _radiusLine.endColor = color;
            _radiusLine.loop = true;
            _radiusLine.useWorldSpace = true;
            _radiusLine.positionCount = RadiusSegments;
            _radiusLine.enabled = false;
        }

        // The ring warns about the blast. The player's own throw needs it only on the ground:
        // until then the aim line has done that job.
        void LateUpdate()
        {
            if (_radiusLine == null) return;
            _radiusLine.enabled = _landed || _warnInFlight;
            if (!_radiusLine.enabled) return;

            var center = transform.position;
            if (!_landed) center.y = _floorY + 0.05f;
            float radius = _spec.Radius;

            for (int i = 0; i < RadiusSegments; i++)
            {
                float angle = (float)i / RadiusSegments * Mathf.PI * 2f;
                _radiusLine.SetPosition(i,
                    center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
        }

        void OnDestroy()
        {
            if (_radiusLine != null) Destroy(_radiusLine.sharedMaterial);
            if (_physicsMaterial != null) Destroy(_physicsMaterial);
        }

        void OnDrawGizmos()
        {
            if (_spec == null) return;
            Gizmos.color = new Color(1f, 0.2f, 0f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, _spec.Radius);
        }
    }
}
