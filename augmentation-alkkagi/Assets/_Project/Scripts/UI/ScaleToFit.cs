using UnityEngine;

namespace Alkkagi.UI
{
    /// <summary>
    /// Keeps a fixed-size layout whole on any screen shape: the rect keeps its design size and is scaled uniformly to
    /// fit its parent, so nothing inside can overlap when the window gets narrow or short.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ScaleToFit : MonoBehaviour
    {
        [Tooltip("Never grow past this, so a wide window doesn't blow the layout up.")]
        [SerializeField, Min(0.1f)] private float _maxScale = 1.15f;

        private RectTransform _rect;
        private RectTransform _parent;
        private Vector2 _lastParentSize;

        private void Awake() => Cache();

        private void OnEnable()
        {
            Cache();
            Fit();
        }

        private void Cache()
        {
            _rect = (RectTransform)transform;
            _parent = transform.parent as RectTransform;
        }

        // A size check per frame is cheaper than missing a resize event from the browser.
        private void LateUpdate()
        {
            if (_parent != null && _parent.rect.size != _lastParentSize) Fit();
        }

        private void Fit()
        {
            if (_parent == null) return;
            var available = _parent.rect.size;
            var design = _rect.sizeDelta;
            _lastParentSize = available;
            if (design.x <= 0f || design.y <= 0f) return;
            float scale = Mathf.Min(_maxScale, available.x / design.x, available.y / design.y);
            _rect.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
