using System;
using NUnit.Framework;
using Playback;
using UnityEngine;

namespace AdaptivePlayback.CoreTests
{
    public class SimpleHandReplayCoreTests
    {
        private const float DefaultDeltaTime = 0.02f;

        [Test]
        public void SnapsWhenHandEntersRadiusAndStaysWhileNear()
        {
            var frames = BuildLinearPath();
            var core = new SimpleHandReplayCore(frames, CreateDefaultConfig());

            Vector3 farPoint = frames[0].wrist + new Vector3(0f, 0.2f, 0f);
            Assert.AreEqual(-1, core.Step(farPoint, DefaultDeltaTime));
            Assert.IsFalse(core.IsSnapped);

            Vector3 nearPoint = frames[0].wrist + new Vector3(0.01f, 0f, 0f);
            int snappedIndex = core.Step(nearPoint, DefaultDeltaTime);
            Assert.AreEqual(0, snappedIndex);
            Assert.IsTrue(core.IsSnapped);

            for (int i = 0; i < 5; i++)
            {
                int index = core.Step(nearPoint, DefaultDeltaTime);
                Assert.AreEqual(0, index);
            }
        }

        [Test]
        public void AdvancesAlongPathWithoutExceedingStepLimit()
        {
            var frames = BuildLinearPath();
            var config = CreateDefaultConfig();
            config.maxStepPerUpdate = 2;
            var core = new SimpleHandReplayCore(frames, config);

            var start = frames[0].wrist;
            core.Step(start, DefaultDeltaTime);

            int lastIndex = core.CurrentFrameIndex;
            for (int i = 1; i < frames.Length; i++)
            {
                int nextIndex = core.Step(frames[i].wrist, DefaultDeltaTime);
                int delta = Mathf.Abs(nextIndex - lastIndex);
                Assert.LessOrEqual(delta, config.maxStepPerUpdate, $"Delta {delta} exceeded max step at iteration {i}.");
                lastIndex = nextIndex;
            }

            Assert.AreEqual(frames.Length - 1, core.CurrentFrameIndex);
        }

        [Test]
        public void ReleasesWhenHandLeavesTrack()
        {
            var frames = BuildLinearPath();
            var core = new SimpleHandReplayCore(frames, CreateDefaultConfig());

            core.Step(frames[3].wrist, DefaultDeltaTime);
            Assert.IsTrue(core.IsSnapped);
            int lockedIndex = core.CurrentFrameIndex;

            Vector3 farPoint = frames[lockedIndex].wrist + new Vector3(0.2f, 0.1f, 0f);
            int releasedIndex = core.Step(farPoint, DefaultDeltaTime);
            Assert.AreEqual(lockedIndex, releasedIndex);
            Assert.IsFalse(core.IsSnapped);

            // While unsnapped we stay frozen.
            for (int i = 0; i < 3; i++)
            {
                int frozenIndex = core.Step(farPoint, DefaultDeltaTime);
                Assert.AreEqual(lockedIndex, frozenIndex);
            }

            // Move back to the track to snap again.
            int targetIndex = Mathf.Min(lockedIndex + 1, frames.Length - 1);
            int resnapped = core.Step(frames[targetIndex].wrist, DefaultDeltaTime);
            Assert.AreEqual(targetIndex, resnapped);
            Assert.IsTrue(core.IsSnapped);
        }

        [Test]
        public void PlaybackPositionFollowsNearestFrameContinuously()
        {
            var frames = BuildLinearPath(frameCount: 8);
            var config = CreateDefaultConfig();
            config.maxStepPerUpdate = 1;
            var core = new SimpleHandReplayCore(frames, config);

            core.Step(frames[0].wrist, DefaultDeltaTime);
            Assert.GreaterOrEqual(core.CurrentInterpolatedIndex, 0f);

            float previousInterp = core.CurrentInterpolatedIndex;
            int lastIndex = frames.Length - 1;
            Vector3 destination = frames[lastIndex].wrist;
            for (int i = 0; i < lastIndex; i++)
            {
                core.Step(destination, DefaultDeltaTime);
                float currentInterp = core.CurrentInterpolatedIndex;
                Assert.GreaterOrEqual(currentInterp, previousInterp, $"Playback index should not move backwards at iteration {i}.");
                previousInterp = currentInterp;
            }

            Assert.AreEqual(lastIndex, Mathf.FloorToInt(core.CurrentInterpolatedIndex));
        }

        [Test]
        public void PlaybackPositionClearsWhenReleased()
        {
            var frames = BuildLinearPath();
            var config = CreateDefaultConfig();
            var core = new SimpleHandReplayCore(frames, config);

            core.Step(frames[2].wrist, DefaultDeltaTime);
            Assert.IsTrue(core.IsSnapped);
            Assert.GreaterOrEqual(core.CurrentInterpolatedIndex, 0f);

            Vector3 farPoint = frames[2].wrist + new Vector3(0f, config.releaseRadius * 2f, 0f);
            core.Step(farPoint, DefaultDeltaTime);

            Assert.AreEqual(-1f, core.CurrentInterpolatedIndex);
            Assert.IsFalse(core.IsSnapped);
        }

        private static FrameMeta[] BuildLinearPath(int frameCount = 10, float stepMeters = 0.05f)
        {
            var frames = new FrameMeta[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                Vector3 wrist = new Vector3(i * stepMeters, 0f, 0f);
                frames[i] = new FrameMeta
                {
                    wrist = wrist,
                    progress01 = frameCount <= 1 ? 0f : i / (float)(frameCount - 1),
                    relativeJoints = Array.Empty<Vector3>()
                };
            }

            return frames;
        }

        private static SimpleReplayConfig CreateDefaultConfig()
        {
            return new SimpleReplayConfig
            {
                snapRadius = 0.03f,
                releaseRadius = 0.05f,
                maxStepPerUpdate = 3,
                smoothing = 0f
            };
        }
    }
}
