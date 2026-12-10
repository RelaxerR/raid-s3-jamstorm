using NUnit.Framework;
using SecondCatch.Stations;
using SecondCatch.Boat;
using UnityEngine;

namespace SecondCatch.Tests
{
    public sealed class BoatMovementTests : BoatTestFixture
    {
        [Test]
        public void CoastStopsTheBowAndAllowsReverseRowing()
        {
            ConfigureCoast(new Vector3(0f, 0f, 3f), new Vector3(10f, 5f, 0.1f));
            Row(1f);
            for (int i = 0; i < 250; i++) Call(Boat, "AdvanceMotion", 0.04f);
            float contactZ = Boat.transform.position.z;
            Assert.That(contactZ, Is.InRange(0.85f, 0.95f));
            Row(-1f);
            for (int i = 0; i < 150; i++)
            {
                Call(Helm, "Advance", 0.04f);
                Call(Boat, "AdvanceMotion", 0.04f);
            }
            Assert.Less(Boat.transform.position.z, contactZ - 0.5f);
        }

        [Test]
        public void HullCannotRotateIntoAPierAlongside()
        {
            ConfigureCoast(new Vector3(1.09f, 0f, 0f), new Vector3(0.1f, 5f, 20f));
            Set(Boat, "_propulsionVelocity", Vector3.forward);
            Helm.SetActive(true);
            Helm.SetSteering(1f);
            Call(Helm, "Advance", 1f);
            for (int i = 0; i < 100; i++) Call(Boat, "AdvanceYaw", 0.04f);
            float heading = Mathf.DeltaAngle(0f, Boat.transform.eulerAngles.y);
            Assert.That(heading, Is.InRange(0f, 1.2f));
            Assert.AreEqual(0f, Boat.YawSpeed);
        }

        [Test]
        public void ReefUsesClosingSpeedAndRearmsOnlyAfterTheHullClearsIt()
        {
            var coast = ConfigureCoast(new Vector3(0f, 0f, 3f), new Vector3(14f, 4f, 0.1f));
            var reef = coast.gameObject.AddComponent<BoatDamageSource>();
            var child = Create("Second hull collider", Boat.transform).AddComponent<BoxCollider>();

            void Move(Vector3 velocity, float seconds)
            {
                Set(Boat, "_propulsionVelocity", velocity);
                Call(Boat, "MoveHull", velocity * seconds);
                Physics.SyncTransforms();
            }

            foreach (Vector3 approach in new[] { Vector3.forward * 0.2f, new Vector3(2f, 0f, 0.7f) })
            {
                Boat.transform.position = Vector3.forward * 0.85f;
                Physics.SyncTransforms();
                Move(approach, 1f);
                Assert.AreEqual(100f, Boat.HitPoints, $"Weak normal velocity {approach.z}");
                Move(Vector3.back, 1f);
            }

            Move(Vector3.forward * 2f, 2f);
            Assert.AreEqual(85f, Boat.HitPoints);
            for (int i = 0; i < 100; i++)
            {
                Move(Vector3.forward * 2f, 0.04f);
                Call(reef, "OnTriggerStay", child);
            }
            Assert.AreEqual(85f, Boat.HitPoints, "Holding contact with two colliders");
            Move(Vector3.back * 0.4f, 3f);
            Assert.AreEqual(85f, Boat.HitPoints, "Reversing away");
            Move(Vector3.forward * 2f, 2f);
            Assert.AreEqual(70f, Boat.HitPoints);
        }

        [Test]
        public void FullStarterStrokeDamagesASlopingReefAndEmitsOneImpact()
        {
            var slope = ConfigureCoast(new Vector3(0f, 0f, 8f), new Vector3(12f, 5f, 0.2f));
            slope.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            slope.gameObject.AddComponent<BoatDamageSource>();
            Set(Boat, "_rowingSpeed", 1.2f);
            Set(Boat, "_movementResistance", 0.06f);
            Physics.SyncTransforms();
            Row(1f);
            int impacts = 0;
            Boat.Health.ObstacleHit += _ => impacts++;
            for (int i = 0; i < 400; i++)
            {
                Call(Boat, "AdvanceMotion", 0.04f);
                Physics.SyncTransforms();
            }
            Assert.AreEqual(85f, Boat.HitPoints);
            Assert.AreEqual(1, impacts, "One contact drives both HP and audio.");
            float stop = Boat.transform.position.z;
            Row(-1f);
            for (int i = 0; i < 180; i++)
            {
                Call(Helm, "Advance", 0.04f);
                Call(Boat, "AdvanceMotion", 0.04f);
                Physics.SyncTransforms();
            }
            Assert.Less(Boat.transform.position.z, stop - 0.5f);
            Assert.AreEqual(1, impacts);
        }

        private BoxCollider ConfigureCoast(Vector3 position, Vector3 size)
        {
            var hull = Create("Hull", Boat.transform).AddComponent<BoxCollider>();
            hull.size = new Vector3(2f, 0.1f, 4f);
            Set(Boat, "_coastHull", hull);
            int layer = LayerMask.NameToLayer("VoyageCoast");
            Assert.GreaterOrEqual(layer, 0);
            Set(Boat, "_coastLayers", (LayerMask)(1 << layer));
            var coast = Create("Coast").AddComponent<BoxCollider>();
            coast.transform.position = position;
            coast.size = size;
            coast.gameObject.layer = layer;
            Physics.SyncTransforms();
            return coast;
        }

        [TestCase(1f, 0.6f)]
        [TestCase(-1f, -0.4f)]
        public void RowingWorksWithFoldedSail(float input, float expected)
        {
            Row(input);
            Assert.IsTrue(Boat.RowingAvailable);
            Assert.AreEqual(expected, Boat.RowingThrust, 0.0001f);
        }

        [TestCase(SailPosition.Partial)]
        [TestCase(SailPosition.Full)]
        public void SailThrustBlocksBothRowingDirectionsAndPreservesInertia(SailPosition position)
        {
            Deploy(position);
            Set(Boat, "_propulsionVelocity", Vector3.forward * 2f);
            foreach (float input in new[] { 1f, -1f })
            {
                Row(input, 3f);
                Assert.Greater(Boat.SailForwardThrust, Boat.SailThrustEpsilon);
                Assert.IsFalse(Boat.RowingAvailable);
                Assert.AreEqual(0f, Boat.RowingThrust);
                VectorEqual(Vector3.forward * 2f, Boat.Velocity);
            }
            Deploy(SailPosition.Folded);
            Assert.IsTrue(Boat.RowingAvailable);
        }

        [Test]
        public void BlockedRowingDoesNotAddAccelerationToSail()
        {
            Deploy(SailPosition.Full);
            Call(Boat, "AdvancePropulsion", 0.1f);
            Vector3 sailOnly = Boat.Velocity;
            Boat.ResetMotion();
            Row(1f);
            Call(Boat, "AdvancePropulsion", 0.1f);
            VectorEqual(sailOnly, Boat.Velocity);
            Boat.ResetMotion();
            Row(-1f, 3f);
            Call(Boat, "AdvancePropulsion", 0.1f);
            VectorEqual(sailOnly, Boat.Velocity);
        }

        [TestCase(0f, 0f)]
        [TestCase(1f, 180f)]
        public void CalmAndZeroEfficiencyAllowRowing(float strength, float angle)
        {
            Deploy(SailPosition.Full);
            Set(Wind, "_strength", strength);
            Sail.SetAngle(angle);
            Row(1f);
            Assert.LessOrEqual(Boat.SailForwardThrust, Boat.SailThrustEpsilon);
            Assert.IsTrue(Boat.RowingAvailable);
            Assert.Greater(Boat.RowingThrust, 0f);
        }

        [Test]
        public void EpsilonUsesActualForwardThrust()
        {
            Deploy(SailPosition.Partial);
            Set(Wind, "_strength", 0.0001f);
            Assert.IsTrue(Boat.RowingAvailable);
            Set(Wind, "_strength", 0.01f);
            Assert.IsFalse(Boat.RowingAvailable);
        }

        [Test]
        public void AccelerationUsesConfiguredTimeAndMass()
        {
            Set(Boat, "_movementResistance", 0f);
            Set(Boat, "_maxSpeed", 0.6f);
            Row(1f);
            Call(Boat, "AdvancePropulsion", 1f);
            Assert.AreEqual(0.3f, Boat.LongitudinalSpeed, 0.0001f);
            Call(Boat, "AdvancePropulsion", 1f);
            Assert.AreEqual(0.6f, Boat.LongitudinalSpeed, 0.0001f);
            Boat.ResetMotion();
            Set(Boat, "_mass", 2000f);
            Row(1f);
            Call(Boat, "AdvancePropulsion", 1f);
            Assert.AreEqual(0.15f, Boat.LongitudinalSpeed, 0.0001f);
        }

        [Test]
        public void BrakingIsGradualAndResistanceIncreasesDecay()
        {
            Set(Boat, "_propulsionVelocity", Vector3.forward);
            Set(Boat, "_movementResistance", 0f);
            Call(Boat, "AdvancePropulsion", 0.1f);
            float withoutResistance = Boat.LongitudinalSpeed;
            Assert.That(withoutResistance, Is.InRange(0.9f, 0.9999f));
            Set(Boat, "_propulsionVelocity", Vector3.forward);
            Set(Boat, "_movementResistance", 2f);
            Call(Boat, "AdvancePropulsion", 0.1f);
            Assert.Less(Boat.LongitudinalSpeed, withoutResistance);
        }

        [Test]
        public void YawBuildsAndDecaysWithoutCourseJump()
        {
            Set(Boat, "_propulsionVelocity", Vector3.forward);
            Helm.SetActive(true);
            Helm.SetSteering(1f);
            Call(Helm, "Advance", 0.2f);
            Call(Boat, "AdvanceYaw", 0.1f);
            float yaw = Boat.YawSpeed;
            Assert.Greater(yaw, 0f);
            Helm.SetSteering(0f);
            Call(Helm, "Advance", 0.02f);
            float heading = Boat.transform.eulerAngles.y;
            Call(Boat, "AdvanceYaw", 0.02f);
            Assert.Greater(Boat.YawSpeed, 0f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(heading, Boat.transform.eulerAngles.y)), 1f);
            for (int i = 0; i < 500; i++)
            {
                Call(Helm, "Advance", 0.02f);
                Call(Boat, "AdvanceYaw", 0.02f);
            }
            Assert.AreEqual(0f, Boat.YawSpeed, 0.001f);
        }
    }
}
