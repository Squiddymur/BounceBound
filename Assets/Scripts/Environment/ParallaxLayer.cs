using UnityEngine;

namespace ParkourGame.Environment
{
    /// <summary>
    /// Visual-only 2D camera parallax controller for background & midground environment layers.
    /// Runs in both Edit Mode and Play Mode so level designers can preview parallax by moving Main Camera
    /// or adjusting Transform.localScale directly in the Inspector.
    /// </summary>
    [ExecuteAlways]
    public class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("0 = stays fixed in world space (like Ground), 1 = moves 1:1 with Camera (infinitely far).")]
        [SerializeField] private Vector2 cameraFollowFactor = new(0.85f, 0.88f);

        [Tooltip("Reference world anchor around which parallax offset is computed.")]
        [SerializeField] private Vector2 anchorOrigin = Vector2.zero;

        [Tooltip("Base world offset from the anchor.")]
        [SerializeField] private Vector2 baseOffset = Vector2.zero;

        [Tooltip("Local-space width of one seamless 2-panel mirror cycle (automatically multiplied by Transform scale X).")]
        [SerializeField] private float horizontalRepeatSpan = 0f;

        public void Configure(Vector2 followFactor, Vector2 origin, Vector2 offset, float localRepeatSpan = 0f)
        {
            cameraFollowFactor = followFactor;
            anchorOrigin = origin;
            baseOffset = offset;
            horizontalRepeatSpan = localRepeatSpan;
            UpdateParallaxPosition();
        }

        private void LateUpdate()
        {
            UpdateParallaxPosition();
        }

        private void OnValidate()
        {
            UpdateParallaxPosition();
        }

        public void UpdateParallaxPosition()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 camPos = cam.transform.position;
            Vector2 deltaFromOrigin = new Vector2(camPos.x, camPos.y) - anchorOrigin;

            float targetX = anchorOrigin.x + baseOffset.x + deltaFromOrigin.x * cameraFollowFactor.x;
            float targetY = anchorOrigin.y + baseOffset.y + deltaFromOrigin.y * cameraFollowFactor.y;

            float worldRepeatSpan = Mathf.Abs(horizontalRepeatSpan * transform.lossyScale.x);
            if (worldRepeatSpan > 0.01f)
            {
                float relativeToCamX = camPos.x - targetX;
                float shiftCycles = Mathf.Round(relativeToCamX / worldRepeatSpan);
                targetX += shiftCycles * worldRepeatSpan;
            }

            transform.position = new Vector3(targetX, targetY, transform.position.z);
        }
    }
}
