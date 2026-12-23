using Adapters;
using ApplicationCore;
using View.UI.Notifications;

namespace View.UI
{
    // Successful operations already emit their own sound. Only an explicit
    // failed attempt adds a rejection cue, never a preview or a window refresh.
    static class HideoutFeedback
    {
        public static void Success(string action, string title, string detail = null)
        {
            if (App.Instance?.RaidSession?.Arena != null) return;
            NotificationOverlay.Instance?.Push(NotificationKind.Success, action, title, detail, 3f);
        }

        public static void Reject(RaidEventType cue, string action, string title, string reason)
        {
            var session = App.Instance?.RaidSession;
            if (session?.Arena != null) return;
            if (session?.IsActive == true)
                session.ConsumeEvents().Append(new RaidEvent { Type = cue });
            NotificationOverlay.Instance?.Push(NotificationKind.Danger, action, title, reason, 3f);
        }

        public static void Attachment(bool changed, bool removed, string name, string reason)
        {
            if (changed)
                Success(removed ? "Attachment removed" : "Attachment installed", name,
                    removed ? "Returned to your backpack." : null);
            else if (!string.IsNullOrEmpty(reason))
                Reject(RaidEventType.WorkbenchRejected, "Attachments", name, reason);
        }
    }
}
