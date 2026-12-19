using NUnit.Framework;
using UnityEngine;
using PinchDrop.XR;

namespace PinchDrop.Tests
{
    public sealed class GripZoomTests
    {
        [Test]
        public void PushAndPullChangeSizeSymmetricallyAlongStartHeading()
        {
            var zoom = new GripZoomGesture();
            var start = new Vector3(.3f, -.2f, .45f);
            Assert.IsTrue(zoom.Begin(start, new Vector3(1, -.8f, 0), 1));
            float travel = GripZoomGesture.MetresPerDoubling + GripZoomGesture.DeadZone;
            Assert.IsTrue(zoom.TryScale(start + Vector3.right * travel, out float large));
            Assert.That(large, Is.EqualTo(2f).Within(1e-5f));
            Assert.IsTrue(zoom.TryScale(start - Vector3.right * travel, out float small));
            Assert.That(small, Is.EqualTo(.5f).Within(1e-5f));
        }

        [Test]
        public void LateralMotionAndSmallJitterLeaveScaleUnchanged()
        {
            var zoom = new GripZoomGesture();
            Assert.IsTrue(zoom.Begin(Vector3.zero, Vector3.forward, 1.3f));
            Assert.IsTrue(zoom.TryScale(new Vector3(.25f, .1f, .01f), out float same));
            Assert.That(same, Is.EqualTo(1.3f).Within(1e-5f));
        }

        [Test]
        public void ClampsAndNextGripStartsFromLastScale()
        {
            var zoom = new GripZoomGesture();
            Assert.IsTrue(zoom.Begin(Vector3.zero, Vector3.forward, 1));
            Assert.IsTrue(zoom.TryScale(Vector3.forward * 2, out float large));
            Assert.That(large, Is.EqualTo(GripZoomGesture.MaximumScale));
            Assert.IsTrue(zoom.TryScale(Vector3.back * 2, out float small));
            Assert.That(small, Is.EqualTo(GripZoomGesture.MinimumScale));
            zoom.End();
            Assert.IsFalse(zoom.TryScale(Vector3.forward, out _));
            Assert.IsTrue(zoom.Begin(Vector3.forward, Vector3.forward, large));
            Assert.IsTrue(zoom.TryScale(Vector3.forward, out float unchanged));
            Assert.That(unchanged, Is.EqualTo(large));
        }

        [Test]
        public void InvalidOrVerticalPoseCannotStartZoom()
        {
            var zoom = new GripZoomGesture();
            Assert.IsFalse(zoom.Begin(Vector3.zero, Vector3.up, 1f));
            Assert.IsFalse(zoom.Begin(new Vector3(float.NaN, 0, 0), Vector3.forward, 1f));
            Assert.IsFalse(zoom.Active);
        }
    }
}
