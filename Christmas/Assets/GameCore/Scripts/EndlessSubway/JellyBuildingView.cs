using UnityEngine;

namespace Christmas.GameCore.EndlessSubway
{
    /// <summary>
    /// Procedural spring state and shader parameters for one building slot.
    ///
    /// The endless subway loop owns the timing and calls the three public actions. The component itself
    /// never reads audio or input, so a future rhythm-event delegate can replace the timer without
    /// touching the deformation. All values are relative to the building root: compression is anchored
    /// at the foot and the head bend is weighted by height.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class JellyBuildingView : MonoBehaviour
    {
        public const float SquashDepth = 0.22f;
        public const float BulgeGain = 0.28f;
        public const float Hinge = 0.42f;

        private const float SquashAngularFrequency = 18f;
        private const float SquashDampingRatio = 0.5f;
        private const float LeanAngularFrequency = 15f;
        private const float LeanDampingRatio = 0.22f;
        private const float LeanKickRadiansPerSecond = 4.3f;
        private const float MaximumLeanSpeed = LeanKickRadiansPerSecond * 2f;
        private const float RestEpsilon = 1e-4f;

        private static readonly int JellyObjectToRootId = Shader.PropertyToID("_JellyObjectToRoot");
        private static readonly int JellyRootToObjectId = Shader.PropertyToID("_JellyRootToObject");
        private static readonly int JellyShapeId = Shader.PropertyToID("_JellyShape");
        private static readonly int JellyLeanId = Shader.PropertyToID("_JellyLean");

        private Renderer[] _renderers;
        private MaterialPropertyBlock[] _blocks;
        private float _height;
        private float _sideSign;
        private bool _configured;

        // Spring state. Squash 0 = rest, positive = compressed; lean is a local-Z rotation in radians,
        // positive tilting the top towards local -X (screen-left for the current fixed camera).
        private float _squash;
        private float _squashVelocity;
        private float _squashTarget;
        private float _lean;
        private float _leanVelocity;

        /// <summary>World +X is the right side of the street; both values are normalised to +/-1.</summary>
        public float SideSign => _sideSign;

        public float Height => _height;

        public bool IsConfigured => _configured;

        public float SquashValue => _squash;

        public float LeanRadians => _lean;

        public float VerticalScale => 1f - SquashDepth * Mathf.Clamp(_squash, -0.35f, 1.25f);

        public float HorizontalScale => 1f + BulgeGain * Mathf.Clamp(_squash, -0.35f, 1.25f);

        public bool IsAtRest => IsRest(_squash, _squashVelocity, _squashTarget) && IsRest(_lean, _leanVelocity, 0f);

        /// <summary>
        /// Called once when the building hierarchy has been built. Rendering blocks still need
        /// <see cref="Configure"/> because their colours and transforms only exist after a layout pass.
        /// </summary>
        public void Bind(Renderer[] renderers, float sideSign)
        {
            _renderers = renderers ?? new Renderer[0];
            _blocks = new MaterialPropertyBlock[_renderers.Length];
            _sideSign = sideSign >= 0f ? 1f : -1f;
        }

        /// <summary>
        /// Called after ApplyBuilding has set all child transforms, scales and colours. This keeps the
        /// spring phase (a pooled slot joins the global rhythm) while rebuilding the per-renderer block
        /// from the new colour and the new building-local transform.
        /// </summary>
        public void Configure(float height, float sideSign)
        {
            _height = Mathf.Max(0.01f, height);
            _sideSign = sideSign >= 0f ? 1f : -1f;
            if (_renderers == null || _blocks == null)
            {
                Bind(GetComponentsInChildren<Renderer>(true), sideSign);
            }

            Matrix4x4 worldToRoot = transform.worldToLocalMatrix;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                Matrix4x4 objectToRoot = worldToRoot * renderer.transform.localToWorldMatrix;
                MaterialPropertyBlock block = _blocks[i] ?? new MaterialPropertyBlock();
                block.Clear();
                renderer.GetPropertyBlock(block);
                block.SetMatrix(JellyObjectToRootId, objectToRoot);
                block.SetMatrix(JellyRootToObjectId, objectToRoot.inverse);
                _blocks[i] = block;
            }

            _configured = true;
            PublishCurrentState();
        }

        /// <summary>Compress and hold the squashed pose until the next action releases it.</summary>
        public void Squash()
        {
            _squashTarget = 1f;
        }

        /// <summary>Release the compression with a springy swing whose top first moves screen-left.</summary>
        public void BounceLeft()
        {
            _squashTarget = 0f;
            _leanVelocity = Mathf.Clamp(
                _leanVelocity + LeanKickRadiansPerSecond,
                -MaximumLeanSpeed,
                MaximumLeanSpeed);
        }

        /// <summary>Release the compression with a springy swing whose top first moves screen-right.</summary>
        public void BounceRight()
        {
            _squashTarget = 0f;
            _leanVelocity = Mathf.Clamp(
                _leanVelocity - LeanKickRadiansPerSecond,
                -MaximumLeanSpeed,
                MaximumLeanSpeed);
        }

        public void ResetToRest()
        {
            _squash = 0f;
            _squashVelocity = 0f;
            _squashTarget = 0f;
            _lean = 0f;
            _leanVelocity = 0f;
            PublishCurrentState();
        }

        /// <summary>
        /// Advance both spring channels with an exact solution of the damped oscillator. Split by the
        /// caller at every trigger so a large editor/test step still produces the same trajectory.
        /// </summary>
        public void Advance(float deltaTime)
        {
            if (deltaTime <= 0f || IsAtRest)
            {
                return;
            }

            StepSpring(
                ref _squash,
                ref _squashVelocity,
                _squashTarget,
                SquashAngularFrequency,
                SquashDampingRatio,
                deltaTime);
            StepSpring(
                ref _lean,
                ref _leanVelocity,
                0f,
                LeanAngularFrequency,
                LeanDampingRatio,
                deltaTime);

            if (Mathf.Abs(_squash - _squashTarget) < RestEpsilon &&
                Mathf.Abs(_squashVelocity) < RestEpsilon)
            {
                _squash = _squashTarget;
                _squashVelocity = 0f;
            }

            if (Mathf.Abs(_lean) < RestEpsilon && Mathf.Abs(_leanVelocity) < RestEpsilon)
            {
                _lean = 0f;
                _leanVelocity = 0f;
            }

            if (_configured && gameObject.activeInHierarchy)
            {
                PublishCurrentState();
            }
        }

        private void OnEnable()
        {
            // SetActive(true) always follows Configure in the endless loop, but re-publishing keeps
            // the cached blocks correct if a future caller toggles a building directly.
            PublishCurrentState();
        }

        private void PublishCurrentState()
        {
            if (!_configured || _blocks == null || _renderers == null)
            {
                return;
            }

            Vector4 shape = new Vector4(_height, VerticalScale, HorizontalScale, Hinge);
            Vector4 lean = new Vector4(_lean, 0f, 0f, 0f);
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null || _blocks[i] == null)
                {
                    continue;
                }

                _blocks[i].SetVector(JellyShapeId, shape);
                _blocks[i].SetVector(JellyLeanId, lean);
                renderer.SetPropertyBlock(_blocks[i]);
            }
        }

        private static bool IsRest(float value, float velocity, float target)
        {
            return Mathf.Abs(value - target) < RestEpsilon && Mathf.Abs(velocity) < RestEpsilon;
        }

        private static void StepSpring(
            ref float value,
            ref float velocity,
            float target,
            float angularFrequency,
            float dampingRatio,
            float deltaTime)
        {
            float offset = value - target;
            float dampedFrequency = angularFrequency * Mathf.Sqrt(1f - dampingRatio * dampingRatio);
            float decay = Mathf.Exp(-dampingRatio * angularFrequency * deltaTime);
            float cosine = Mathf.Cos(dampedFrequency * deltaTime);
            float sine = Mathf.Sin(dampedFrequency * deltaTime);
            float sineCoefficient = (velocity + dampingRatio * angularFrequency * offset) / dampedFrequency;

            value = target + decay * (offset * cosine + sineCoefficient * sine);
            velocity = decay * (
                (-dampingRatio * angularFrequency * offset + dampedFrequency * sineCoefficient) * cosine +
                (-dampingRatio * angularFrequency * sineCoefficient - dampedFrequency * offset) * sine);
        }
    }
}
