using System;
using NUnit.Framework;
using Playback;
using UnityEngine;

namespace AdaptivePlayback.CoreTests
{
    public class HandReplayCoreTests
    {
        private const int DefaultFrameCount = 100;
        private const float DefaultStepMeters = 0.05f;
        private const float DefaultDeltaTime = 0.02f;

        [Test]
        public void ExactPathForwardTracksUser()
        {
            var frames = BuildLinearPath();
            var core = CreateCore(frames);

            int alignedCount = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                int index = core.Step(frames[i].wrist, null, DefaultDeltaTime);
                Assert.LessOrEqual(Mathf.Abs(index - i), 1, $"Frame mismatch at step {i}");
                if (core.State == AlignmentState.Aligned)
                {
                    alignedCount++;
                }
            }

            Assert.Greater(alignedCount, frames.Length / 2, "Core never reached a stable aligned state.");
        }

        [Test]
        public void ExactPathBackwardAllowsRewind()
        {
            var frames = BuildLinearPath();
            var core = CreateCore(frames);

            for (int i = 0; i < frames.Length; i++)
            {
                core.Step(frames[i].wrist, null, DefaultDeltaTime);
            }

            int alignedCount = 0;
            for (int i = frames.Length - 1; i >= 0; i--)
            {
                int index = core.Step(frames[i].wrist, null, DefaultDeltaTime);
                Assert.LessOrEqual(Mathf.Abs(index - i), 1, $"Frame mismatch while rewinding at step {i}");
                if (core.State == AlignmentState.Aligned)
                {
                    alignedCount++;
                }
            }

            Assert.Greater(alignedCount, frames.Length / 3, "Rewinding never achieved sustained alignment.");
        }

        [Test]
        public void FarAwayHandDoesNotChaseRecording()
        {
            var frames = BuildLinearPath();
            var core = CreateCore(frames);

            for (int i = 0; i <= 50; i++)
            {
                core.Step(frames[i].wrist, null, DefaultDeltaTime);
            }

            int stayCount = 0;
            int unalignedCount = 0;
            Vector3 farPoint = frames[50].wrist + new Vector3(0f, 0.5f, 0f);
            for (int step = 0; step < 50; step++)
            {
                int index = core.Step(farPoint, null, DefaultDeltaTime);
                if (Mathf.Abs(index - 50) <= 1)
                {
                    stayCount++;
                }

                if (core.State == AlignmentState.Unaligned)
                {
                    unalignedCount++;
                }
            }

            Assert.GreaterOrEqual(stayCount, 45, "Adaptive index drifted while the user was far away.");
            Assert.GreaterOrEqual(unalignedCount, 40, "Core should mark the hand as unaligned when it is far away.");
        }

        [Test]
        public void RecaptureAfterDriftIsFast()
        {
            var frames = BuildLinearPath();
            var core = CreateCore(frames);

            for (int i = 0; i <= 10; i++)
            {
                core.Step(frames[i].wrist, null, DefaultDeltaTime);
            }

            Vector3 farPoint = frames[10].wrist + new Vector3(0f, 0.5f, 0f);
            for (int step = 0; step < 30; step++)
            {
                core.Step(farPoint, null, DefaultDeltaTime);
            }

            Assert.AreEqual(AlignmentState.Unaligned, core.State);

            int framesToRecapture = -1;
            for (int step = 0; step < 20; step++)
            {
                int index = core.Step(frames[60].wrist, null, DefaultDeltaTime);
                if (framesToRecapture < 0 && Mathf.Abs(index - 60) <= 2)
                {
                    framesToRecapture = step;
                }
            }

            Assert.GreaterOrEqual(framesToRecapture, 0, "Core never recaptured the ghost hand.");
            Assert.LessOrEqual(framesToRecapture, 10, "Recapture took too long.");
            Assert.AreEqual(AlignmentState.Aligned, core.State);
            Assert.LessOrEqual(Mathf.Abs(core.CurrentFrameIndex - 60), 2);
        }

        [Test]
        public void LocalNoiseDoesNotCauseFlipping()
        {
            var frames = BuildLinearPath();
            var core = CreateCore(frames);

            for (int i = 0; i <= 50; i++)
            {
                core.Step(frames[i].wrist, null, DefaultDeltaTime);
            }

            var rng = new System.Random(1337);
            for (int step = 0; step < 100; step++)
            {
                Vector3 jitter = RandomInsideSphere(rng, 0.015f);
                int index = core.Step(frames[50].wrist + jitter, null, DefaultDeltaTime);
                Assert.LessOrEqual(Mathf.Abs(index - 50), 2, "Noise should not cause large jumps.");
            }

            Assert.AreEqual(AlignmentState.Aligned, core.State);
        }

        [Test]
        public void PoseMismatchDoesNotBlockAlignment()
        {
            var frames = BuildLinearPath(includePose: true);
            var config = CreateDefaultConfig();
            config.alignmentPoseWeight = 0f;
            var core = CreateCore(frames, config);

            for (int i = 0; i <= 40; i++)
            {
                core.Step(frames[i].wrist, frames[i].relativeJoints, DefaultDeltaTime);
            }

            Vector3[] wrongPose = new Vector3[frames[40].relativeJoints.Length];
            for (int i = 0; i < wrongPose.Length; i++)
            {
                wrongPose[i] = Vector3.zero;
            }

            for (int step = 0; step < 20; step++)
            {
                int index = core.Step(frames[40].wrist, wrongPose, DefaultDeltaTime);
                Assert.LessOrEqual(Mathf.Abs(index - 40), 2, "Pose mismatch should not force far frames.");
            }

            Assert.AreEqual(AlignmentState.Aligned, core.State);
        }

        private static HandReplayCore CreateCore(FrameMeta[] frames, AlignmentConfig? overrideConfig = null)
        {
            AlignmentConfig config = overrideConfig ?? CreateDefaultConfig();
            return new HandReplayCore(frames, config);
        }

        private static FrameMeta[] BuildLinearPath(int frameCount = DefaultFrameCount, float stepMeters = DefaultStepMeters, bool includePose = false)
        {
            var frames = new FrameMeta[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                var wrist = new Vector3(i * stepMeters, 0f, 0f);
                frames[i] = new FrameMeta
                {
                    wrist = wrist,
                    progress01 = frameCount <= 1 ? 0f : i / (float)(frameCount - 1),
                    relativeJoints = includePose ? new[] { new Vector3(0.05f, 0.02f * i, 0f) } : Array.Empty<Vector3>()
                };
            }

            return frames;
        }

        private static AlignmentConfig CreateDefaultConfig()
        {
            return new AlignmentConfig
            {
                lockPosThreshold = 0.03f,
                unlockPosThreshold = 0.06f,
                maxFrameStepPerUpdate = 5,
                maxFrameStepAligned = 4,
                maxFrameStepUnaligned = 1,
                maxPoseFrameWindow = 4,
                minAlignedTime = 0.05f,
                alignmentPositionWeight = 1f,
                alignmentPoseWeight = 1f,
                poseWeight = 1f,
                wristWeight = 0.2f,
                minTravelDistanceForPositionDrive = 0.01f
            };
        }

        private static Vector3 RandomInsideSphere(System.Random rng, float radius)
        {
            Vector3 point;
            do
            {
                point = new Vector3(
                    (float)rng.NextDouble() * 2f - 1f,
                    (float)rng.NextDouble() * 2f - 1f,
                    (float)rng.NextDouble() * 2f - 1f);
            }
            while (point.sqrMagnitude > 1f);

            return point * radius;
        }
    }
}
