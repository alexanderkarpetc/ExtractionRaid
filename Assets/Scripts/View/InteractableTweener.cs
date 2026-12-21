using UnityEngine;

namespace View
{
    public abstract class InteractableTweener : MonoBehaviour
    {
        public abstract void SetActive(bool active);
        public abstract void RestartForward();
        public abstract void Stop();
    }
}
