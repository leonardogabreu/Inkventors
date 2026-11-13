using System;
using Inkventors.Objects;
using UnityEngine;

namespace Inkventors.Gameplay
{
    /// <summary>
    /// An NPC with a request. Shows a speech bubble when the player is near and accepts any object
    /// with the wanted tag or id, handed over with E or simply dropped next to them.
    /// </summary>
    public class QuestGiver : MonoBehaviour, IItemReceiver
    {
        public string npcName = "Fazendeira";
        [TextArea] public string request = "Estou com fome... Você me traz algo para comer?";
        [TextArea] public string thanks = "Hmm, que delícia! Muito obrigada!";
        [TextArea] public string wrongItem = "Hmm, isso não serve...";
        public string wantedTag = "comida";
        public string[] wantedIds = Array.Empty<string>();
        public float talkRange = 4.5f;
        public GameObject[] activateOnComplete = Array.Empty<GameObject>();

        public bool Completed { get; private set; }
        public string Speech { get; private set; }
        public event Action<QuestGiver> Done;

        Animator animator;
        float nextScan;
        float speechUntil;

        void Start()
        {
            animator = GetComponentInChildren<Animator>();
            foreach (var go in activateOnComplete) if (go != null) go.SetActive(false);
        }

        void Update()
        {
            var player = PlayerController.Instance;
            bool near = player != null && Vector3.Distance(player.transform.position, transform.position) < talkRange;
            if (Time.time > speechUntil) Speech = near ? (Completed ? thanks : request) : null;
            if (player != null)
            {
                float side = Mathf.Sign(player.transform.position.x - transform.position.x);
                var look = Quaternion.Euler(0, near ? (side > 0 ? 125f : 235f) : 180f, 0);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 4f * Time.deltaTime);
            }

            if (Completed || Time.time < nextScan) return;
            nextScan = Time.time + 0.3f;
            foreach (var t in ObjectTraits.All)
            {
                if (t.IsCarried || Vector3.Distance(t.transform.position, transform.position) > 1.6f) continue;
                if (Wants(t)) { Receive(t); break; }
            }
        }

        public bool Wants(ObjectTraits item) =>
            !Completed && item != null && ((!string.IsNullOrEmpty(wantedTag) && item.HasTag(wantedTag)) || Array.IndexOf(wantedIds, item.Id) >= 0);

        public string GiveLabel(ObjectTraits item) => $"Entregar {item.DisplayName.ToLowerInvariant()}";

        public void Receive(ObjectTraits item)
        {
            Completed = true;
            Effects.Sparkle(item.transform.position + Vector3.up * 0.3f);
            item.Vanish();
            Say(thanks, 5f);
            if (animator != null) animator.SetTrigger("Happy");
            foreach (var go in activateOnComplete)
            {
                if (go == null) continue;
                go.SetActive(true);
                Effects.Sparkle(go.transform.position);
            }
            Done?.Invoke(this);
        }

        public void Say(string text, float seconds)
        {
            Speech = text;
            speechUntil = Time.time + seconds;
        }
    }
}
