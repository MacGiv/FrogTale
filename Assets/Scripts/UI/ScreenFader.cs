namespace FrogGame.UI
{
    using System.Collections;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    /// <summary>
    /// Manages UI screen fade-in and fade-out transitions for scene and interior changes,
    /// supporting both standard black fades and scrolling full-screen leaf overlays.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        [Header("Fade References")]
        [SerializeField] private CanvasGroup fadeCanvasGroup;
        [SerializeField] private GameObject leafOverlayObject;
        [SerializeField] private RawImage leafScrollImage;
        [SerializeField] private float defaultFadeDuration = 0.5f;

        [Header("Leaf Scroll Settings")]
        [Tooltip("Horizontal UV scroll speed from right to left.")]
        [SerializeField] private float leafScrollSpeed = 0.45f;

        [Header("Scene Auto Fade-In")]
        [Tooltip("Automatically fades in when this scene starts (works both from transitions and direct Play in Editor).")]
        [SerializeField] private bool fadeInOnSceneLoad = true;
        [SerializeField] private bool defaultStartWithLeaves = false;
        [SerializeField] private float sceneFadeInDuration = 0.6f;

        private Coroutine activeFadeCoroutine;

        private static bool pendingSceneFadeIn = false;
        private static bool pendingUseLeafOverlay = false;
        private static float savedLeafScrollOffset = 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (fadeCanvasGroup == null)
            {
                fadeCanvasGroup = GetComponent<CanvasGroup>();
            }

            if (leafScrollImage == null && leafOverlayObject != null)
            {
                leafScrollImage = leafOverlayObject.GetComponent<RawImage>();
            }

            bool shouldStartOpaque = pendingSceneFadeIn || fadeInOnSceneLoad;
            bool useLeaves = pendingSceneFadeIn ? pendingUseLeafOverlay : defaultStartWithLeaves;

            if (shouldStartOpaque)
            {
                SetLeafOverlayActive(useLeaves, resetOffset: !pendingSceneFadeIn);
                fadeCanvasGroup.alpha = 1f;
                fadeCanvasGroup.blocksRaycasts = true;
            }
            else
            {
                SetLeafOverlayActive(false, resetOffset: true);
                fadeCanvasGroup.alpha = 0f;
                fadeCanvasGroup.blocksRaycasts = false;
            }
        }

        private void Start()
        {
            if (pendingSceneFadeIn || fadeInOnSceneLoad)
            {
                pendingSceneFadeIn = false;
                pendingUseLeafOverlay = false;
                StartFade(0f, sceneFadeInDuration, waitOneFrameBeforeFade: true);
            }
        }

        private void Update()
        {
            if (leafOverlayObject != null && leafOverlayObject.activeInHierarchy && leafScrollImage != null)
            {
                Rect uv = leafScrollImage.uvRect;
                uv.x = Mathf.Repeat(uv.x + leafScrollSpeed * Time.unscaledDeltaTime, 1f);
                leafScrollImage.uvRect = uv;
                savedLeafScrollOffset = uv.x;
            }
        }

        /// <summary>
        /// Fades to black (or leaf overlay) and loads the target scene cleanly, followed by automatic fade-in.
        /// </summary>
        public void TransitionToScene(string sceneName, float fadeOutDuration = -1f, bool useLeafOverlay = false)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogError("[ScreenFader] Target scene name is null or empty!");
                return;
            }

            if (activeFadeCoroutine != null)
            {
                StopCoroutine(activeFadeCoroutine);
            }

            activeFadeCoroutine = StartCoroutine(SceneTransitionRoutine(sceneName, fadeOutDuration, useLeafOverlay));
        }

        private IEnumerator SceneTransitionRoutine(string sceneName, float fadeOutDuration, bool useLeafOverlay)
        {
            float duration = fadeOutDuration > 0f ? fadeOutDuration : defaultFadeDuration;
            SetLeafOverlayActive(useLeafOverlay, resetOffset: true);

            yield return StartFadeRoutine(1f, duration);

            pendingSceneFadeIn = true;
            pendingUseLeafOverlay = useLeafOverlay;

            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }

        /// <summary>
        /// Fades the screen to opaque (black or leaf overlay).
        /// </summary>
        public IEnumerator FadeToBlackRoutine(float duration = -1f, bool useLeafOverlay = false)
        {
            SetLeafOverlayActive(useLeafOverlay, resetOffset: true);
            float targetDuration = duration > 0f ? duration : defaultFadeDuration;
            yield return StartFadeRoutine(1f, targetDuration);
        }

        /// <summary>
        /// Fades the screen from opaque back to clear (transparent).
        /// </summary>
        public IEnumerator FadeToClearRoutine(float duration = -1f)
        {
            float targetDuration = duration > 0f ? duration : defaultFadeDuration;
            yield return StartFadeRoutine(0f, targetDuration);
            SetLeafOverlayActive(false, resetOffset: true);
        }

        private void StartFade(float targetAlpha, float duration, bool waitOneFrameBeforeFade = false)
        {
            if (activeFadeCoroutine != null)
            {
                StopCoroutine(activeFadeCoroutine);
            }

            activeFadeCoroutine = StartCoroutine(FadeAndCleanupRoutine(targetAlpha, duration, waitOneFrameBeforeFade));
        }

        private IEnumerator FadeAndCleanupRoutine(float targetAlpha, float duration, bool waitOneFrameBeforeFade)
        {
            if (waitOneFrameBeforeFade)
            {
                yield return null;
            }

            yield return StartFadeRoutine(targetAlpha, duration);

            if (Mathf.Approximately(targetAlpha, 0f))
            {
                SetLeafOverlayActive(false, resetOffset: true);
            }

            activeFadeCoroutine = null;
        }

        private IEnumerator StartFadeRoutine(float targetAlpha, float duration)
        {
            fadeCanvasGroup.blocksRaycasts = targetAlpha > 0.05f;
            float startAlpha = fadeCanvasGroup.alpha;
            float timer = 0f;

            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                fadeCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, timer / duration);
                yield return null;
            }

            fadeCanvasGroup.alpha = targetAlpha;
            fadeCanvasGroup.blocksRaycasts = targetAlpha > 0.05f;
        }

        private void SetLeafOverlayActive(bool active, bool resetOffset = false)
        {
            if (leafOverlayObject != null)
            {
                leafOverlayObject.SetActive(active);
            }

            if (leafScrollImage != null)
            {
                Rect uv = leafScrollImage.uvRect;
                uv.x = resetOffset ? 0f : savedLeafScrollOffset;
                leafScrollImage.uvRect = uv;
            }
        }
    }
}