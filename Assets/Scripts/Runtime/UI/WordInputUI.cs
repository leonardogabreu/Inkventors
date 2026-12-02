using Inkventors.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Inkventors.UI
{
    /// <summary>
    /// The "notebook": a text field where the player writes a noun. Enter opens it,
    /// Enter again creates the object, Esc closes it. Delete removes created objects.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class WordInputUI : MonoBehaviour
    {
        public ObjectSpawner spawner;
        public PlayerController player;
        public float feedbackSeconds = 2.5f;
        [Tooltip("How long spelling hints stay up.")]
        public float hintSeconds = 5f;

        TextField field;
        Label feedback;
        float feedbackUntil;
        bool typing;
        bool submittedThisFrame;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            BuildLayout(root);
        }

        void BuildLayout(VisualElement root)
        {
            root.style.flexGrow = 1;
            root.style.justifyContent = Justify.SpaceBetween;
            root.pickingMode = PickingMode.Ignore;

            var help = new Label("A/D: andar   ·   Espaço: pular   ·   W/S: subir escada   ·   Clique: menu do objeto   ·   Enter: escrever   ·   Segurar e arrastar: mover objetos   ·   Delete: apagar objetos");
            help.style.color = new Color(0.25f, 0.27f, 0.3f);
            help.style.fontSize = 16;
            help.style.marginLeft = 24;
            help.style.marginTop = 16;
            help.pickingMode = PickingMode.Ignore;
            root.Add(help);

            var bottom = new VisualElement();
            bottom.style.alignItems = Align.Center;
            bottom.style.marginBottom = 32;
            bottom.pickingMode = PickingMode.Ignore;
            root.Add(bottom);

            feedback = new Label();
            feedback.style.fontSize = 26;
            feedback.style.unityFontStyleAndWeight = FontStyle.Bold;
            feedback.style.color = new Color(0.15f, 0.17f, 0.2f);
            feedback.style.marginBottom = 10;
            feedback.style.unityTextAlign = TextAnchor.MiddleCenter;
            // A light card, so the colored letters of spelling hints read over any ground.
            feedback.style.backgroundColor = new Color(1f, 1f, 1f, 0.9f);
            feedback.style.paddingLeft = 18;
            feedback.style.paddingRight = 18;
            feedback.style.paddingTop = 6;
            feedback.style.paddingBottom = 6;
            SetRadius(feedback, 10);
            feedback.style.display = DisplayStyle.None;
            feedback.pickingMode = PickingMode.Ignore;
            bottom.Add(feedback);

            field = new TextField { maxLength = 40 };
            field.textEdition.placeholder = "Escreva um substantivo e aperte Enter";
            field.textEdition.hidePlaceholderOnFocus = true;
            field.style.width = 560;
            field.style.fontSize = 24;
            bottom.Add(field);

            var input = field.Q(TextField.textInputUssName);
            if (input != null)
            {
                input.style.backgroundColor = new Color(1f, 1f, 1f, 0.92f);
                input.style.paddingLeft = 14;
                input.style.paddingTop = 8;
                input.style.paddingBottom = 8;
                SetRadius(input, 10);
                SetBorder(input, new Color(0.2f, 0.22f, 0.26f), 2);
            }

            // Not focusable while playing: the UI navigation (bound to WASD/arrows) would
            // otherwise move focus into the field and the walking keys would be typed.
            field.focusable = false;
            field.RegisterCallback<PointerDownEvent>(_ => OpenField(), TrickleDown.TrickleDown);
            field.RegisterCallback<FocusInEvent>(_ => SetTyping(true));
            field.RegisterCallback<FocusOutEvent>(_ =>
            {
                SetTyping(false);
                field.focusable = false;
            });
            field.RegisterCallback<KeyDownEvent>(OnFieldKeyDown, TrickleDown.TrickleDown);
        }

        void OnFieldKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                Submit(field.value);
                submittedThisFrame = true;
                evt.StopImmediatePropagation();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                field.Blur();
                evt.StopImmediatePropagation();
            }
        }

        void Submit(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            var spelling = spawner != null && spawner.library != null ? spawner.library.Spelling : null;
            if (spawner != null && spawner.TrySpawn(text, out var definition))
            {
                // Written without its accents: it still works, and the right spelling is shown.
                string corrected = spelling?.Corrected(text);
                if (corrected != null)
                    ShowFeedback($"{definition.displayName}!\n<size=20>Se escreve {Highlight(text.Trim().ToLowerInvariant(), corrected)}</size>",
                        hintSeconds);
                else
                    ShowFeedback($"{definition.displayName}!");
                field.value = string.Empty;
                field.Blur();
                return;
            }

            // Almost right: the player has to write it correctly to create it.
            string suggestion = spelling?.Suggest(text);
            if (suggestion != null)
                ShowFeedback($"Quase! Você quis dizer {Highlight(text.Trim().ToLowerInvariant(), suggestion)}?", hintSeconds);
            else
                ShowFeedback($"Ainda não sei criar \"{text.Trim()}\".");
            field.SelectAll();
        }

        /// <summary>
        /// <paramref name="right"/> in bold, with the letters that differ from <paramref name="typed"/>
        /// colored (the whole word when the lengths differ).
        /// </summary>
        static string Highlight(string typed, string right)
        {
            var typedWords = typed.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            var rightWords = right.Split(' ');
            var sb = new System.Text.StringBuilder("<b>");
            // Lined up from the end, so a typed article ("o caxorro") is skipped.
            int offset = typedWords.Length - rightWords.Length;
            for (int w = 0; w < rightWords.Length; w++)
            {
                if (w > 0) sb.Append(' ');
                string word = rightWords[w];
                string mine = w + offset >= 0 && w + offset < typedWords.Length ? typedWords[w + offset] : "";
                if (mine == word) { sb.Append(word); continue; }
                if (mine.Length != word.Length)
                {
                    sb.Append(HintColor).Append(word).Append("</color>");
                    continue;
                }
                for (int i = 0; i < word.Length; i++)
                {
                    if (word[i] == mine[i]) sb.Append(word[i]);
                    else sb.Append(HintColor).Append(word[i]).Append("</color>");
                }
            }
            return sb.Append("</b>").ToString();
        }

        const string HintColor = "<color=#D9480F>";

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && !typing && !submittedThisFrame && !LevelManager.LevelComplete)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                    OpenField();
                else if (keyboard.deleteKey.wasPressedThisFrame && spawner != null)
                    spawner.ClearAll();
            }
            submittedThisFrame = false;

            if (feedback != null && feedbackUntil > 0 && Time.time > feedbackUntil)
            {
                feedback.text = string.Empty;
                feedback.style.display = DisplayStyle.None;
                feedbackUntil = 0;
            }
        }

        void OpenField()
        {
            if (typing) return;
            field.focusable = true;
            field.Focus();
        }

        void SetTyping(bool value)
        {
            typing = value;
            if (player != null) player.InputBlocked = value;
        }

        public void ShowFeedback(string message) => ShowFeedback(message, feedbackSeconds);

        public void ShowFeedback(string message, float seconds)
        {
            feedback.text = message;
            feedback.style.display = DisplayStyle.Flex;
            feedbackUntil = Time.time + seconds;
        }

        static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r;
            e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r;
            e.style.borderBottomRightRadius = r;
        }

        static void SetBorder(VisualElement e, Color color, float width)
        {
            e.style.borderTopColor = color;
            e.style.borderBottomColor = color;
            e.style.borderLeftColor = color;
            e.style.borderRightColor = color;
            e.style.borderTopWidth = width;
            e.style.borderBottomWidth = width;
            e.style.borderLeftWidth = width;
            e.style.borderRightWidth = width;
        }
    }
}
