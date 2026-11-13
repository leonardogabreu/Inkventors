using System.Collections.Generic;
using Inkventors.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Inkventors.UI
{
    /// <summary>
    /// Level title and objective, gameplay messages, the name under the cursor, NPC speech bubbles,
    /// the red X over an object that can't be placed, the object menu and the level-complete panel.
    /// Built in code on its own UIDocument.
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
        VisualElement menu, menuButtons;
        Label menuTitle, menuEmpty;
        Image menuPicture;
        RenderTexture snapshot;
        const float MenuWidth = 240f;
        static readonly Color PictureBackground = new Color(0.9f, 0.92f, 0.95f);

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            Build();
            GameMessages.Shown += AddMessage;
            ObjectMenu.Changed += ShowMenu;
            ObjectMenu.Covers = OverMenu;
        }

        void OnDisable()
        {
            GameMessages.Shown -= AddMessage;
            ObjectMenu.Changed -= ShowMenu;
            if (ObjectMenu.Covers == OverMenu) ObjectMenu.Covers = null;
            ObjectMenu.Close();
            if (snapshot != null) snapshot.Release();
        }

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

            BuildMenu();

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
            UpdateMenu();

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

        void BuildMenu()
        {
            menu = Card();
            menu.pickingMode = PickingMode.Position;
            menu.style.position = Position.Absolute;
            menu.style.width = MenuWidth;
            menu.style.paddingTop = 10; menu.style.paddingBottom = 14;
            menu.style.paddingLeft = 14; menu.style.paddingRight = 14;
            menu.style.alignItems = Align.Stretch;
            Border(menu, Ink, 2);
            menu.style.display = DisplayStyle.None;

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            menuTitle = Text(21, true);
            header.Add(menuTitle);
            var close = new Button(ObjectMenu.Close) { text = "X" };
            close.style.width = 30; close.style.height = 30;
            close.style.fontSize = 16;
            close.style.unityFontStyleAndWeight = FontStyle.Bold;
            close.style.color = Ink;
            close.style.backgroundColor = new Color(0f, 0f, 0f, 0.06f);
            Border(close, Color.clear, 0);
            Round(close, 15);
            close.style.marginRight = -4;
            header.Add(close);
            menu.Add(header);

            menuPicture = new Image { scaleMode = ScaleMode.ScaleToFit };
            menuPicture.style.height = 170;
            menuPicture.style.marginTop = 8; menuPicture.style.marginBottom = 10;
            menuPicture.style.backgroundColor = PictureBackground;
            Round(menuPicture, 10);
            menuPicture.style.overflow = Overflow.Hidden;
            menu.Add(menuPicture);

            menuButtons = new VisualElement();
            menu.Add(menuButtons);
            menuEmpty = Text(15, false);
            menuEmpty.text = "Nada para fazer com isso ainda.";
            menuEmpty.style.whiteSpace = WhiteSpace.Normal;
            menuEmpty.style.color = new Color(0.4f, 0.42f, 0.46f);
            menuEmpty.style.unityTextAlign = TextAnchor.MiddleCenter;
            menu.Add(menuEmpty);
            root.Add(menu);
        }

        /// <summary>Fills the menu for the object just clicked (or hides it).</summary>
        void ShowMenu()
        {
            bool open = ObjectMenu.IsOpen;
            menu.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open) return;
            menuTitle.text = ObjectMenu.Title;
            snapshot = ObjectSnapshot.Take(ObjectMenu.Subject, 340, PictureBackground, snapshot);
            menuPicture.image = snapshot;
            menuPicture.MarkDirtyRepaint();

            menuButtons.Clear();
            var options = ObjectMenu.Options;
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var button = new Button(() => ObjectMenu.Choose(index)) { text = options[i].Label };
                button.style.height = 40;
                button.style.marginLeft = 0; button.style.marginRight = 0;
                button.style.marginTop = 0; button.style.marginBottom = 6;
                button.style.fontSize = 18;
                button.style.unityFontStyleAndWeight = FontStyle.Bold;
                button.style.color = Color.white;
                button.style.backgroundColor = Ink;
                Border(button, Color.clear, 0);
                Round(button, 8);
                menuButtons.Add(button);
            }
            menuEmpty.style.display = options.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateMenu();
        }

        /// <summary>Keeps the menu beside its object; closes it when the object is gone.</summary>
        void UpdateMenu()
        {
            if (menu.style.display == DisplayStyle.None) return;
            var keyboard = Keyboard.current;
            if (!ObjectMenu.IsOpen || LevelManager.LevelComplete || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                ObjectMenu.Close();
                menu.style.display = DisplayStyle.None;
                return;
            }
            var camera = Camera.main;
            if (camera == null || root.panel == null) return;
            var bounds = ObjectSnapshot.BoundsOf(ObjectMenu.Subject);
            var right = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, new Vector3(bounds.max.x, bounds.center.y, bounds.center.z), camera);
            var left = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, new Vector3(bounds.min.x, bounds.center.y, bounds.center.z), camera);
            var size = root.layout.size;
            float height = float.IsNaN(menu.layout.height) ? 360f : menu.layout.height;
            // Beside the object, on the side with room, kept on screen.
            float x = right.x + 24f + MenuWidth < size.x ? right.x + 24f : left.x - 24f - MenuWidth;
            menu.style.left = Mathf.Clamp(x, 12f, Mathf.Max(12f, size.x - MenuWidth - 12f));
            menu.style.top = Mathf.Clamp(right.y - height * 0.5f, 12f, Mathf.Max(12f, size.y - height - 12f));
        }

        /// <summary>Whether a screen point (Input System coordinates, origin bottom left) is on the menu.</summary>
        bool OverMenu(Vector2 screen)
        {
            if (menu == null || root.panel == null || menu.style.display == DisplayStyle.None) return false;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            return menu.worldBound.Contains(point);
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
