namespace FrogGame.Gameplay
{
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using FrogGame.UI;

    /// <summary>
    /// Triggers a scene transition with fade-out (and optional leaf overlay) when the player enters the level exit zone.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LevelTransitionTrigger : MonoBehaviour
    {
        [Header("Scene Settings")]
        [Tooltip("Exact name of the scene to load in Build Settings")]
        [SerializeField] private string targetSceneName = "02_Mangrove";

        [Header("Fade Settings")]
        [SerializeField] private float fadeOutDuration = 0.6f;
        [SerializeField] private bool useLeafOverlay = true;

        private bool hasTriggered = false;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hasTriggered) return;

            if (other.CompareTag("Player"))
            {
                hasTriggered = true;
                LoadNextLevel();
            }
        }

        public void LoadNextLevel()
        {
            if (string.IsNullOrEmpty(targetSceneName))
            {
                Debug.LogError("[LevelTransitionTrigger] Target Scene Name is not set!");
                return;
            }

            PlayerInputHandler inputHandler = FindFirstObjectByType<PlayerInputHandler>();
            if (inputHandler != null)
            {
                inputHandler.DisableInput();
            }

            if (ScreenFader.Instance != null)
            {
                ScreenFader.Instance.TransitionToScene(targetSceneName, fadeOutDuration, useLeafOverlay);
            }
            else
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(targetSceneName);
            }
        }
    }
}