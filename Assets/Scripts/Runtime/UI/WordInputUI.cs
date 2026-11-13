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

            var help = new Label("A/D: andar   ·   Espaço: pular   ·   W/S: subir escada   ·   Clique: pegar/entregar/montar   ·   Clique em você: soltar   ·   Enter: escrever   ·   Segurar e arrastar: mover objetos   ·   Delete: apagar objetos");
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

            if (spawner != null && spawner.TrySpawn(text, out var definition))
            {
                ShowFeedback($"{definition.displayName}!");
                field.value = string.Empty;
                field.Blur();
            }
            else
            {
                ShowFeedback($"Ainda não sei criar \"{text.Trim()}\".");
                field.SelectAll();
            }
        }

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

        public void ShowFeedback(string message)
        {
            feedback.text = message;
            feedbackUntil = Time.time + feedbackSeconds;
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
