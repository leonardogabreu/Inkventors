using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// Level flow: title and objective for the HUD, respawn after falling, R to restart,
    /// and Enter after the star to load the next level.
    /// </summary>
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }

        /// <summary>True between touching the star and loading the next level.</summary>
        public static bool LevelComplete { get; private set; }

        public int levelNumber = 1;
        public string title = "Fase";
        [TextArea] public string objective = "";
        [TextArea] public string hint = "";
        public float hintInterval = 35f;
        public float killHeight = -8f;

        public bool HasNextLevel => SceneManager.GetActiveScene().buildIndex + 1 < SceneManager.sceneCountInBuildSettings;

        Vector3 respawnPoint;
        float nextHint = 2f;

        void Awake()
        {
            Instance = this;
            LevelComplete = false;
        }

        void Start()
        {
            var player = PlayerController.Instance;
            if (player != null) respawnPoint = player.transform.position;
        }

        void Update()
        {
            var player = PlayerController.Instance;
            if (player != null && player.transform.position.y < killHeight)
            {
                player.Teleport(respawnPoint);
                GameMessages.Show("Opa! Tente de novo.");
            }

            if (!LevelComplete && !string.IsNullOrEmpty(hint) && Time.timeSinceLevelLoad > nextHint)
            {
                GameMessages.Show("Dica: " + hint, 7f);
                nextHint += hintInterval;
            }

            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool typing = player != null && player.InputBlocked && !LevelComplete;
            if (!typing && keyboard.rKey.wasPressedThisFrame) Load(SceneManager.GetActiveScene().buildIndex);
            if (LevelComplete && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                Load(HasNextLevel ? SceneManager.GetActiveScene().buildIndex + 1 : 0);
        }

        public void Complete()
        {
            if (LevelComplete) return;
            LevelComplete = true;
            if (PlayerController.Instance != null) PlayerController.Instance.InputBlocked = true;
        }

        static void Load(int buildIndex)
        {
            LevelComplete = false;
            SceneManager.LoadScene(buildIndex);
        }
    }
}
