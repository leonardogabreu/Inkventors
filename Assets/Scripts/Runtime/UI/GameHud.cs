using System.Collections.Generic;
using Inkventors.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Inkventors.UI
{
    /// <summary>
    /// Level title and objective, gameplay messages, the click prompt, NPC speech bubbles, the red X
    /// over an object that can't be placed and the level-complete panel. Built in code on its own UIDocument.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameHud : MonoBehaviour
    {
        static readonly Color Ink = new Color(0.13f, 0.15f, 0.19f);
        static readonly Color Paper = new Color(1f, 1f, 1f, 0.93f);

        VisualElement root;
        Label title, objective, prompt;
        VisualElement messages, bubbles, completePanel, blockedMark;
        Label completeText;
        readonly List<(Label label, float until)> activeMessages = new();
        readonly Dictionary<QuestGiver, Label> bubbleLabels = new();
        QuestGiver[] npcs = System.Array.Empty<QuestGiver>();
        PlayerHands hands;

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            Build();
            GameMessages.Shown += AddMessage;
        }

        void OnDisable() => GameMessages.Shown -= AddMessage;

        void Start()
        {
            npcs = FindObjectsByType<QuestGiver>(FindObjectsSortMode.None);
            if (PlayerController.Instance != null) hands = PlayerController.Instance.GetComponent<PlayerHands>();
            var level = LevelManager.Instance;
            if (level != null)
            {
                title.text = $"Fase {level.levelNumber} · {level.title}";
                objective.text = level.objective;
            }
        }

        void Build()
        {
            bubbles = Layer();
            root.Add(bubbles);
            blockedMark = Cross(new Color(0.9f, 0.1f, 0.1f));
            root.Add(blockedMark);

            var top = new VisualElement();
            top.style.position = Position.Absolute;
            top.style.top = 44; top.style.left = 0; top.style.right = 0;
            top.style.alignItems = Align.Center;
            top.pickingMode = PickingMode.Ignore;
            root.Add(top);

            var card = Card();
            card.style.alignItems = Align.Center;
            top.Add(card);
            title = Text(24, true);
            objective = Text(18, false);
            objective.style.marginTop = 2;
            card.Add(title);
            card.Add(objective);

            messages = new VisualElement();
            messages.style.marginTop = 12;
            messages.style.alignItems = Align.Center;
            messages.pickingMode = PickingMode.Ignore;
            top.Add(messages);

            // Centered pill above the word field, readable over any scenery.
            var promptRow = new VisualElement();
            promptRow.pickingMode = PickingMode.Ignore;
            promptRow.style.position = Position.Absolute;
            promptRow.style.bottom = 165; promptRow.style.left = 0; promptRow.style.right = 0;
            promptRow.style.alignItems = Align.Center;
            prompt = Text(19, true);
            prompt.style.color = Color.white;
            prompt.style.backgroundColor = new Color(0.1f, 0.12f, 0.16f, 0.72f);
            prompt.style.paddingLeft = 14; prompt.style.paddingRight = 14;
            prompt.style.paddingTop = 5; prompt.style.paddingBottom = 5;
            Round(prompt, 8);
            promptRow.Add(prompt);
            root.Add(promptRow);

            var restart = Text(15, false);
            restart.text = "R: recomeçar fase";
            restart.style.position = Position.Absolute;
            restart.style.top = 16; restart.style.right = 24;
            restart.style.color = new Color(0.25f, 0.27f, 0.3f);
            root.Add(restart);

            completePanel = Layer();
            completePanel.style.backgroundColor = new Color(0.1f, 0.12f, 0.16f, 0.55f);
            completePanel.style.alignItems = Align.Center;
            completePanel.style.justifyContent = Justify.Center;
            completePanel.style.display = DisplayStyle.None;
            var panelCard = Card();
            panelCard.style.alignItems = Align.Center;
            panelCard.style.paddingLeft = 48; panelCard.style.paddingRight = 48;
            panelCard.style.paddingTop = 28; panelCard.style.paddingBottom = 28;
            var done = Text(36, true);
            done.text = "Fase concluída!";
            completeText = Text(20, false);
            completeText.style.marginTop = 8;
            panelCard.Add(done);
            panelCard.Add(completeText);
            completePanel.Add(panelCard);
            root.Add(completePanel);
        }

        void Update()
        {
            for (int i = activeMessages.Count - 1; i >= 0; i--)
                if (Time.time > activeMessages[i].until)
                {
                    activeMessages[i].label.RemoveFromHierarchy();
                    activeMessages.RemoveAt(i);
                }

            var placer = ObjectPlacer.Instance;
            string promptText = LevelManager.LevelComplete ? null
                : placer != null && placer.PlacingNew ? "Clique: colocar   ·   Esc: desfazer"
                : hands != null ? hands.Prompt : null;
            prompt.text = promptText ?? string.Empty;
            prompt.style.display = string.IsNullOrEmpty(promptText) ? DisplayStyle.None : DisplayStyle.Flex;
            UpdateBubbles();
            UpdateBlockedMark(placer);

            bool complete = LevelManager.LevelComplete;
            completePanel.style.display = complete ? DisplayStyle.Flex : DisplayStyle.None;
            if (complete)
                completeText.text = LevelManager.Instance != null && LevelManager.Instance.HasNextLevel
                    ? "Enter: próxima fase   ·   R: jogar de novo"
                    : "Você completou todas as fases!   Enter: voltar ao início";
        }

        void AddMessage(string text, float seconds)
        {
            if (messages == null) return;
            if (activeMessages.Count >= 3)
            {
                activeMessages[0].label.RemoveFromHierarchy();
                activeMessages.RemoveAt(0);
            }
            var label = Text(20, true);
            label.text = text;
            label.style.backgroundColor = Paper;
            label.style.paddingLeft = 14; label.style.paddingRight = 14;
            label.style.paddingTop = 4; label.style.paddingBottom = 4;
            label.style.marginBottom = 4;
            Round(label, 8);
            messages.Add(label);
            activeMessages.Add((label, Time.time + seconds));
        }

        void UpdateBubbles()
        {
            var camera = Camera.main;
            foreach (var npc in npcs)
            {
                if (npc == null) continue;
                if (!bubbleLabels.TryGetValue(npc, out var label))
                {
                    label = Text(18, false);
                    label.style.position = Position.Absolute;
                    label.style.maxWidth = 320;
                    label.style.whiteSpace = WhiteSpace.Normal;
                    label.style.backgroundColor = Paper;
                    label.style.paddingLeft = 12; label.style.paddingRight = 12;
                    label.style.paddingTop = 8; label.style.paddingBottom = 8;
                    Round(label, 12);
                    Border(label, Ink, 2);
                    bubbles.Add(label);
                    bubbleLabels[npc] = label;
                }
                bool show = npc.Speech != null && camera != null && !LevelManager.LevelComplete;
                label.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                label.text = $"<b>{npc.npcName}:</b> {npc.Speech}";
                var head = npc.transform.position + Vector3.up * 2.3f;
                var p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, head, camera);
                label.style.left = p.x - 160;
                label.style.top = p.y - 70;
            }
        }

        /// <summary>Red X centered on a held object that doesn't fit where it is.</summary>
        void UpdateBlockedMark(ObjectPlacer placer)
        {
            var camera = Camera.main;
            bool show = placer != null && placer.Placing && placer.Blocked && camera != null && root.panel != null;
            blockedMark.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            var b = placer.HeldBounds;
            var min = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, new Vector3(b.min.x, b.min.y, b.center.z), camera);
            var max = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, new Vector3(b.max.x, b.max.y, b.center.z), camera);
            var center = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, b.center, camera);
            float size = Mathf.Clamp(Mathf.Min(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y)) * 0.8f, 40f, 150f);
            blockedMark.style.width = size;
            blockedMark.style.height = size;
            blockedMark.style.left = center.x - size * 0.5f;
            blockedMark.style.top = center.y - size * 0.5f;
        }

        static VisualElement Cross(Color color)
        {
            var cross = new VisualElement();
            cross.style.position = Position.Absolute;
            cross.pickingMode = PickingMode.Ignore;
            foreach (float angle in new[] { 45f, -45f })
            {
                // A bar as long as the diagonal, turned around the cross's center.
                var bar = new VisualElement();
                bar.pickingMode = PickingMode.Ignore;
                bar.style.position = Position.Absolute;
                bar.style.left = Length.Percent(-20); bar.style.width = Length.Percent(140);
                bar.style.top = Length.Percent(42); bar.style.height = Length.Percent(16);
                bar.style.backgroundColor = color;
                Round(bar, 6);
                Border(bar, new Color(0.35f, 0f, 0f), 2);
                bar.style.rotate = new Rotate(angle);
                cross.Add(bar);
            }
            return cross;
        }

        static VisualElement Layer()
        {
            var e = new VisualElement();
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        static VisualElement Card()
        {
            var e = new VisualElement();
            e.style.backgroundColor = Paper;
            e.style.paddingLeft = 20; e.style.paddingRight = 20;
            e.style.paddingTop = 8; e.style.paddingBottom = 10;
            Round(e, 12);
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        static Label Text(int size, bool bold)
        {
            var l = new Label();
            l.style.fontSize = size;
            l.style.color = Ink;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        static void Round(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r;
        }

        static void Border(VisualElement e, Color c, float w)
        {
            e.style.borderTopColor = c; e.style.borderBottomColor = c;
            e.style.borderLeftColor = c; e.style.borderRightColor = c;
            e.style.borderTopWidth = w; e.style.borderBottomWidth = w;
            e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
        }
    }
}
