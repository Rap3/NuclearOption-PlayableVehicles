using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class HudOverlay : MonoBehaviour
    {
        private Canvas _canvas;

        private void Awake() => _canvas = GetComponent<Canvas>();
        private void OnEnable() => Canvas.preWillRenderCanvases += BeforeRender;
        private void OnDisable() => Canvas.preWillRenderCanvases -= BeforeRender;
        private void BeforeRender() => Align(_canvas);

        public static Vector3 Target(Rect pixels, Vector2 pivot)
            => new Vector3(pixels.x + pixels.width * pivot.x, pixels.y + pixels.height * pivot.y, 0f);

        public static float Align(Canvas canvas)
        {
            if (canvas == null) return 1f;
            Rect pixels = canvas.pixelRect;
            if (pixels.width > 0f && pixels.height > 0f)
            {
                var root = (RectTransform)canvas.transform;
                Vector3 target = Target(pixels, root.pivot);
                if ((root.position - target).sqrMagnitude > 0.01f)
                    root.position = target;
            }
            return canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
        }
    }
}
