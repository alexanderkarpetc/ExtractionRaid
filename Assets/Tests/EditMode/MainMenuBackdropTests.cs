using NUnit.Framework;
using UnityEngine;
using View.UI.MainMenu;

namespace Tests.EditMode
{
    public class MainMenuBackdropTests
    {
        [TestCase(4, 3)]
        [TestCase(16, 9)]
        [TestCase(21, 9)]
        [TestCase(32, 9)]
        public void CampKeepsFireAndTravelerInFrame(int width, int height)
        {
            float aspect = (float)width / height;
            var frame = MainMenuController.BackdropCrop(1376, 768, aspect, true);
            Assert.That(frame.width / frame.height, Is.EqualTo(aspect).Within(.001f));
            var anchor = MainMenuController.CampfireViewport(frame, 1376, 768);
            Assert.That(new Rect(0, 0, 1, 1).Contains(anchor), Is.True);
            var pit = Rect.NormalizedToPoint(frame, anchor);
            Assert.That(pit.x, Is.EqualTo(752).Within(.01f));
            Assert.That(pit.y, Is.EqualTo(138).Within(.01f));
            Assert.That(frame.Contains(new Vector2(1034, 438)), Is.True);
        }

        [Test]
        public void StationKeepsLeftCenterAlignmentWithParticles()
        {
            Assert.That(MainMenuController.BackdropCrop(1600, 900, 1, false), Is.EqualTo(new Rect(0, 0, 900, 900)));
            Assert.That(MainMenuController.BackdropCrop(1600, 900, 2, false), Is.EqualTo(new Rect(0, 50, 1600, 800)));
        }
    }
}
