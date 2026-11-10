using UnityEngine;

namespace MissionMoon
{
    public sealed class OxygenReserve : MonoBehaviour
    {
        [Min(1)] public float capacity = 100;
        [Min(0)] public float breathingPerSecond = .8f;
        [Min(0)] public float refillPerSecond = 18;
        [Min(.01f)] public float thrustPerSecond = 8;
        [Min(0)] public float thrustAcceleration = 5;
        [Min(.1f)] public float maxAirSpeed = 5;

        public float Amount { get; private set; }
        public bool SuitLeak { get; private set; }
        public void StartSuitLeak()
        {
            SuitLeak = true;
            Amount = 0;
            StopThrust();
        }

        public bool Pressurized { get; private set; }
        public bool InsideCabin { get; set; }
        public bool Thrusting => ThrustDirection.sqrMagnitude > 0;
        public Vector3 ThrustDirection { get; private set; }
        public void ResetReserve(float fraction = 1)
        {
            SuitLeak = false;
            Amount = capacity * Mathf.Clamp01(fraction);
            Pressurized = true;
            InsideCabin = true;
            StopThrust();
        }

        public void UpdateReserve(bool pressurized, float deltaTime, bool refillEnabled = true)
        {
            Pressurized = pressurized;
            if (InsideCabin || pressurized) StopThrust();
            float change = pressurized ? (refillEnabled ? refillPerSecond : 0) : -(breathingPerSecond + (SuitLeak ? 2.5f : 0));
            Amount = Mathf.Clamp(Amount + change * deltaTime,0,capacity);
            if (pressurized && refillEnabled && Amount >= capacity) SuitLeak = false;
        }

        public void AddReserve(float amount)
        {
            Amount = Mathf.Min(capacity, Amount + Mathf.Max(0, amount));
        }

        public void StopThrust() => ThrustDirection = Vector3.zero;

        // The departure sequence owns oxygen while normal survival updates are suspended.
        internal void VentForDeparture(float remainingFraction)
        {
            Amount = capacity * Mathf.Clamp01(remainingFraction);
            StopThrust();
        }

        public Vector3 ApplyThrust(Vector3 velocity, Vector3 direction, float deltaTime)
        {
            if (InsideCabin || Pressurized || Amount <= 0 || deltaTime <= 0) return velocity;
            if (direction.sqrMagnitude < .0001f || thrustAcceleration <= 0) return velocity;
            direction.Normalize();
            float burnTime = Mathf.Min(deltaTime, Amount / thrustPerSecond);
            // Limit speed along the nozzle axis without removing existing cross-axis drift.
            float change = Mathf.Min(thrustAcceleration*burnTime,
                Mathf.Max(0,maxAirSpeed-Vector3.Dot(velocity,direction)));
            if (change <= .0001f) return velocity;
            Amount = Mathf.Max(0,Amount-thrustPerSecond*change/thrustAcceleration);
            ThrustDirection = direction;
            return velocity+direction*change;
        }
    }
}
