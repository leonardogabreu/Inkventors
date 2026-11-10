using Inkventors.UI;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>Level objective: the player reaching this trigger completes the level.</summary>
    [RequireComponent(typeof(Collider))]
    public class GoalTrigger : MonoBehaviour
    {
        public WordInputUI ui;
        public string message = "Você conseguiu!";
        public float spinSpeed = 90f;

        bool reached;

        void Update() => transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        void OnTriggerEnter(Collider other)
        {
            if (reached || other.GetComponentInParent<PlayerController>() == null) return;
            reached = true;
            if (ui != null) ui.ShowFeedback(message);
            gameObject.SetActive(false);
        }
    }
}
