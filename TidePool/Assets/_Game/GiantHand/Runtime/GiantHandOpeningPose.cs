using TidePool.GiantHand.AutoGrasp;
using UnityEngine;

namespace TidePool.GiantHand
{
    internal sealed class GiantHandOpeningPose
    {
        private readonly GiantHandPalmControl palm;
        private readonly GiantHandCircularArmDriver arm;
        private readonly GraspController grasp;
        private readonly HandGripController hand;
        private readonly Transform rest;
        private readonly FingerGripDriver[] fingers;
        private readonly Quaternion[,] neutral;
        private readonly Quaternion[,] closed;
        private readonly bool[] fingerStates;
        private readonly bool graspEnabled, handEnabled;
        private readonly Pose heldWrist;

        internal GiantHandOpeningPose(GiantHandPalmControl palm, GiantHandCircularArmDriver arm,
            GraspController grasp, HandGripController hand, Transform rest, Pose target)
        {
            this.palm = palm;
            this.arm = arm;
            this.grasp = grasp;
            this.hand = hand;
            this.rest = rest;
            graspEnabled = grasp.enabled;
            handEnabled = hand.enabled;
            grasp.enabled = false;
            hand.enabled = false;
            palm.DrivenExternally = true;
            arm.DrivenExternally = true;
            fingers = hand.fingers;
            neutral = new Quaternion[fingers.Length, 3];
            closed = new Quaternion[fingers.Length, 3];
            fingerStates = new bool[fingers.Length];
            heldWrist = arm.IsWristReachable(target.position) ? target : new Pose(rest.position, target.rotation);
            palm.TryApplyWristGoal(heldWrist, 1f);
            arm.Refresh();

            for (int i = 0; i < fingers.Length; i++)
            {
                FingerGripDriver finger = fingers[i];
                fingerStates[i] = finger.enabled;
                finger.enabled = false;
                neutral[i, 0] = finger.joint1.localRotation;
                neutral[i, 1] = finger.joint2.localRotation;
                neutral[i, 2] = finger.joint3.localRotation;
                var spreadAxis = finger.joint1.parent.InverseTransformDirection(finger.wrist.up);
                // The two outer digits curl around the steel rim; the long central digits brace it from behind.
                (float spread, float first, float second, float third) = finger.name switch
                {
                    "Finger_Thumb_Anchor" => (2f, -23f, -80f, -58f),
                    "Finger_Little_Anchor" => (-2f, -24f, -71f, -51f),
                    "Finger_Index_Anchor" => (2f, -25f, -105f, -77f),
                    "Finger_Ring_Anchor" => (17f, -12f, -105f, -85f),
                    _ => (0f, finger.joint1ClosedAngle, finger.joint2ClosedAngle, finger.joint3ClosedAngle)
                };
                closed[i, 0] = Quaternion.AngleAxis(spread, spreadAxis) * neutral[i, 0] *
                    Quaternion.AngleAxis(first, Vector3.forward);
                closed[i, 1] = neutral[i, 1] * Quaternion.AngleAxis(second, Vector3.forward);
                closed[i, 2] = neutral[i, 2] * Quaternion.AngleAxis(third, Vector3.forward);
            }
            Update(0f, 0f);
        }

        internal Pose HeldWrist => heldWrist;

        internal void Update(float release, float returnProgress)
        {
            palm.TryApplyWristGoal(new Pose(Vector3.Lerp(heldWrist.position, rest.position, returnProgress),
                Quaternion.Slerp(heldWrist.rotation, rest.rotation, returnProgress)), 1f);
            arm.Refresh();
            for (int i = 0; i < fingers.Length; i++)
            {
                fingers[i].joint1.localRotation = Quaternion.Slerp(closed[i, 0], neutral[i, 0], release);
                fingers[i].joint2.localRotation = Quaternion.Slerp(closed[i, 1], neutral[i, 1], release);
                fingers[i].joint3.localRotation = Quaternion.Slerp(closed[i, 2], neutral[i, 2], release);
            }
        }

        internal void Restore()
        {
            Update(1f, 1f);
            palm.DrivenExternally = false;
            arm.DrivenExternally = false;
            for (int i = 0; i < fingers.Length; i++) fingers[i].enabled = fingerStates[i];
            hand.enabled = handEnabled;
            grasp.enabled = graspEnabled;
        }
    }
}
