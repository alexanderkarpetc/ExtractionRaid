using UnityEngine;

namespace View.UI
{
    public sealed class LoadingScreenSettings : ScriptableObject
    {
        [System.Serializable]
        public class Layout
        {
            public float Drift = .018f;
            public float RailSpeed = .47f;
            public float Speed = 1f;
        }

        public const string Path = "UI/Loading/Settings";
        public Layout Values = new();

        public static Layout Load()
        {
            var saved = Resources.Load<LoadingScreenSettings>(Path);
            return saved ? saved.Values : new Layout();
        }
    }
}
