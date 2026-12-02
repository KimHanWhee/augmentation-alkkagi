using System.Collections;
using System.Collections.Generic;
using Alkkagi.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// "The screen breaks, then the stones come back" (깨져라, 경화수월): on GameEvents.OnScreenShatter the game view is
    /// captured as it is right now (before the rewound board arrives), cracks over it, then falls apart in shards that
    /// reveal the restored board underneath. Sits first under the HUD canvas so the HUD stays on top.
    /// </summary>
    public sealed class ScreenShatterHud : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private ShatterGraphic _shards;
        [SerializeField] private Image _crack;
        [Tooltip("Cracks appear and the picture holds, shaking.")]
        [SerializeField, Min(0f)] private float _crackSeconds = 0.3f;
        [Tooltip("Shards fly off and fade.")]
        [SerializeField, Min(0.05f)] private float _breakSeconds = 0.75f;
        [SerializeField, Min(0f)] private float _shakePixels = 14f;

        private RenderTexture _capture;
        private Coroutine _running;
        private Vector2 _restPosition;

        private void Awake()
        {
            _restPosition = ((RectTransform)transform).anchoredPosition;
            Hide();
        }

        private void OnEnable() => GameEvents.OnScreenShatter += Play;

        private void OnDisable()
        {
            GameEvents.OnScreenShatter -= Play;
            Hide();
        }

        private void Play(Sprite crack)
        {
            if (_running != null) StopCoroutine(_running);
            Capture();
            _crack.sprite = crack;
            _crack.enabled = crack != null;
            _shards.Break(_capture, Random.Range(int.MinValue, int.MaxValue));
            _running = StartCoroutine(Animate());
        }

        /// <summary>Render the camera now, synchronously: the board still shows the stones that were lost.</summary>
        private void Capture()
        {
            int width = Mathf.Max(1, Screen.width);
            int height = Mathf.Max(1, Screen.height);
            if (_capture == null || _capture.width != width || _capture.height != height)
            {
                if (_capture != null) _capture.Release();
                _capture = new RenderTexture(width, height, 24) { name = "ShatterCapture" };
            }
            var previous = _camera.targetTexture;
            _camera.targetTexture = _capture;
            _camera.Render();
            _camera.targetTexture = previous;
        }

        private IEnumerator Animate()
        {
            var rect = (RectTransform)transform;
            _shards.enabled = true;
            // Unscaled: hit-stop may freeze time scale and this must still play.
            for (float t = 0f; t < _crackSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / _crackSeconds;
                _shards.Progress = 0f;
                SetCrackAlpha(Mathf.Clamp01(k * 4f));
                float shake = _shakePixels * (1f - k);
                rect.anchoredPosition = _restPosition + Random.insideUnitCircle * shake;
                yield return null;
            }
            rect.anchoredPosition = _restPosition;
            for (float t = 0f; t < _breakSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / _breakSeconds;
                _shards.Progress = k;
                SetCrackAlpha(1f - k);
                yield return null;
            }
            Hide();
            _running = null;
        }

        private void SetCrackAlpha(float alpha)
        {
            var color = _crack.color;
            color.a = alpha;
            _crack.color = color;
        }

        private void Hide()
        {
            if (_shards != null) _shards.enabled = false;
            if (_crack != null) _crack.enabled = false;
        }

        private void OnDestroy()
        {
            if (_capture != null) _capture.Release();
        }
    }
}
