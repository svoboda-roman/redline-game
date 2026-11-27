using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Redline.Game
{
    /// <summary>
    /// Cutscene speech: a dark box across the bottom of the screen with the speaker's name and the line typed out letter
    /// by letter. A key or pad button first finishes the line, then closes it. With <see cref="AutoAdvance"/> set (evidence
    /// captures) a finished line closes itself after that many seconds.
    /// </summary>
    /// <example><code>
    /// _dialogue = gameObject.AddComponent&lt;StoryDialogue&gt;(); _dialogue.Init();
    /// _dialogue.Say("ANGEL OF DEATH", "So. My disciple has fallen.", UiTheme.BloodBright);
    /// // wait while _dialogue.Visible
    /// </code></example>
    public sealed class StoryDialogue : MonoBehaviour
    {
        private const float CharsPerSecond = 38f;
        private const float MinShowTime = 0.35f;

        private VisualElement _root;
        private Label _speaker, _line, _prompt, _skip;
        private string _full = "";
        private float _shownFor, _typed;
        private float _doneFor;

        /// <summary>True while a line is up.</summary>
        public bool Visible { get; private set; }

        /// <summary>Seconds a finished line stays before it closes by itself (0 = wait for a press).</summary>
        public float AutoAdvance;

        /// <summary>A small hint in the top-right corner while lines show (the intro: "ESC  SKIP"); null hides it.</summary>
        public string SkipHint
        {
            get => _skipHint;
            set
            {
                _skipHint = value;
                if (_skip == null) return;
                _skip.text = value ?? "";
                _skip.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }
        private string _skipHint;

        /// <summary>True while the game is paused: the line waits and ignores presses (they belong to the pause menu).</summary>
        public bool Held;

        public void Init()
        {
            var settings = MenuKit.CreatePanel("StoryDialoguePanelSettings", 115f);
            _root = MenuKit.CreateRoot(transform, settings, "StoryDialogue", Color.clear);
            _root.pickingMode = PickingMode.Ignore;
            _root.style.justifyContent = Justify.FlexEnd;
            _root.style.alignItems = Align.Center;
            _root.style.paddingBottom = 34f;
            var box = new VisualElement();
            box.style.width = new Length(72f, LengthUnit.Percent);
            box.style.maxWidth = 1100f;
            box.style.paddingLeft = box.style.paddingRight = 26f;
            box.style.paddingTop = 14f;
            box.style.paddingBottom = 16f;
            box.style.backgroundColor = UiTheme.WithAlpha(UiTheme.Ground, 0.88f);
            MenuKit.Border(box, 2f, UiTheme.Blood);
            box.style.borderLeftWidth = 6f;
            _speaker = MenuKit.Text("", MenuKit.Black, MenuKit.Label + 2, UiTheme.BloodBright);
            _speaker.style.marginBottom = 6f;
            _line = MenuKit.Text("", MenuKit.Bold, MenuKit.Label - 2, UiTheme.Bone);
            _line.style.whiteSpace = WhiteSpace.Normal;
            _prompt = MenuKit.Text("PRESS ANY KEY", MenuKit.Bold, MenuKit.Label - 12, MenuKit.Dim);
            _prompt.style.alignSelf = Align.FlexEnd;
            box.Add(_speaker);
            box.Add(_line);
            box.Add(_prompt);
            _root.Add(box);
            _skip = MenuKit.Text("", MenuKit.Bold, MenuKit.Label - 12, MenuKit.Dim);
            _skip.style.position = Position.Absolute;
            _skip.style.right = 34f;
            _skip.style.top = 26f;
            _skip.style.display = DisplayStyle.None;
            _root.Add(_skip);
            Hide();
        }

        /// <summary>
        /// Shows one line from <paramref name="speaker"/> (name drawn in <paramref name="nameColor"/>); an empty speaker is
        /// the narrator (no name line).
        /// </summary>
        public void Say(string speaker, string line, Color nameColor)
        {
            _speaker.text = speaker ?? "";
            _speaker.style.display = string.IsNullOrEmpty(speaker) ? DisplayStyle.None : DisplayStyle.Flex;
            _speaker.style.color = nameColor;
            _full = line ?? "";
            _line.text = "";
            _typed = 0f;
            _shownFor = 0f;
            _doneFor = 0f;
            _root.style.display = DisplayStyle.Flex;
            Visible = true;
        }

        public void Hide()
        {
            if (_root != null) _root.style.display = DisplayStyle.None;
            Visible = false;
        }

        private void Update()
        {
            if (!Visible || Held) return;
            float dt = Time.unscaledDeltaTime;
            _shownFor += dt;
            bool typed = _typed >= _full.Length;
            if (!typed)
            {
                _typed = Mathf.Min(_full.Length, _typed + dt * CharsPerSecond);
                _line.text = _full.Substring(0, Mathf.FloorToInt(_typed));
            }
            else _doneFor += dt;
            _prompt.style.opacity = typed ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(_shownFor * 3f)) : 0f;
            if (AutoAdvance > 0f && typed && _doneFor >= AutoAdvance)
            {
                Hide();
                return;
            }
            if (_shownFor < MinShowTime || !AnyPress()) return;
            if (!typed)
            {
                _typed = _full.Length;
                _line.text = _full;
            }
            else Hide();
        }

        private static bool AnyPress()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame && !kb.escapeKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame)) return true;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
#else
            return Input.anyKeyDown && !Input.GetKeyDown(KeyCode.Escape);
#endif
        }
    }
}
