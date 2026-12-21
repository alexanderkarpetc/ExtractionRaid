using UnityEngine;

namespace View
{
    public sealed class RifleCasingContact : MonoBehaviour
    {
        public System.Action<Vector3> OnFirstContact { private get; set; }

        void OnCollisionEnter(Collision collision)
        {
            if (OnFirstContact == null || collision.contactCount == 0) return;
            ReportContact(collision.collider, collision.GetContact(0).point);
        }

        public void ReportContact(Collider other, Vector3 point)
        {
            if (OnFirstContact == null || other == null) return;
            // The pool also contains pistol, shotgun and non-player casings.
            if (transform.parent != null && other.transform.IsChildOf(transform.parent)) return;
            if (other.GetComponentInParent<IDamageableView>() != null) return;

            var play = OnFirstContact;
            OnFirstContact = null;
            play(point);
        }
    }
}
