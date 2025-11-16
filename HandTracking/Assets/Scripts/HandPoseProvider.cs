using System.Collections.Generic;
using UnityEngine;

namespace HandRecording
{
    /// <summary>
    /// Identifies the hand being queried.
    /// </summary>
    public enum Handedness
    {
        Left,
        Right
    }

    /// <summary>
    /// Provides access to the current live hand pose data.
    /// </summary>
    public interface IHandPoseProvider
    {
        /// <summary>
        /// Attempts to populate <paramref name="jointsBuffer"/> with the current joints for the requested hand.
        /// The buffer should be cleared or overwritten by the implementation.
        /// </summary>
        /// <param name="handedness">The hand to retrieve.</param>
        /// <param name="jointsBuffer">A temporary buffer that receives the joint snapshots.</param>
        /// <returns>True if the hand data is available; otherwise false.</returns>
        bool TryGetHandJoints(Handedness handedness, List<JointData> jointsBuffer);

        /// <summary>
        /// Attempts to read the world-space position of a specific joint.
        /// </summary>
        /// <param name="handedness">The hand being queried.</param>
        /// <param name="jointName">Name of the joint.</param>
        /// <param name="position">Outputs the joint's position.</param>
        /// <returns>True when the joint is available.</returns>
        bool TryGetJointPosition(Handedness handedness, string jointName, out Vector3 position);
    }
}
