using Redline.Core;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Redline.Game
{
    /// <summary>
    /// The story's teaching pop-ups (they replace the old tutorial level): a framed card in the middle of the screen with
    /// the mechanic's name, a short explanation with the player's own keys, and "PRESS ANY KEY". The game stops while it is
    /// up; any key or gamepad button closes it (after a short moment, so a held key cannot skip it unread).
    /// </summary>
    /// <example><code>
    /// _tips = gameObject.AddComponent&lt;StoryTips&gt;(); _tips.Init();
    /// _tips.Show(StoryTip.Lever);      // the sim does not step while _tips.Visible
    /// </code></example>
    public sealed class StoryTips : MonoBehaviour
    {
        private const float MinShowTime = 0.6f;

        private VisualElement _root;
        private Label _title, _body, _prompt;
        private float _shownFor;

        /// <summary>True while a pop-up is up (the game does not step).</summary>
        public bool Visible { get; private set; }

        public void Init()
        {
            var settings = MenuKit.CreatePanel("StoryTipsPanelSettings", 120f);
            _root = MenuKit.CreateRoot(transform, settings, "StoryTips", UiTheme.WithAlpha(UiTheme.Ground, 0.55f));
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = Justify.Center;
            var card = MenuKit.Panel(560f, UiTheme.Blood);
            card.style.paddingLeft = card.style.paddingRight = 28f;
            card.style.paddingTop = card.style.paddingBottom = 22f;
            card.style.backgroundColor = UiTheme.WithAlpha(UiTheme.Ground, 0.96f);
            MenuKit.Border(card, 3f, UiTheme.Blood);
            card.style.alignItems = Align.Center;
            _title = MenuKit.Text("", MenuKit.Black, MenuKit.Label + 8, UiTheme.BloodBright);
            _title.style.marginBottom = 12f;
            _body = MenuKit.Text("", MenuKit.Bold, MenuKit.Label - 6, UiTheme.Bone);
            _body.style.whiteSpace = WhiteSpace.Normal;
            _body.style.unityTextAlign = TextAnchor.MiddleCenter;
            _body.style.marginBottom = 16f;
            _prompt = MenuKit.Text("PRESS ANY KEY", MenuKit.Bold, MenuKit.Label - 10, MenuKit.Dim);
            card.Add(_title);
            card.Add(_body);
            card.Add(_prompt);
            _root.Add(card);
            Hide();
        }

        /// <summary>Shows the pop-up for <paramref name="tip"/> (texts use the current key bindings).</summary>
        public void Show(StoryTip tip)
        {
            var (title, body) = Text(tip);
            _title.text = title;
            _body.text = body;
            _root.style.display = DisplayStyle.Flex;
            _shownFor = 0f;
            Visible = true;
        }

        public void Hide()
        {
            if (_root != null) _root.style.display = DisplayStyle.None;
            Visible = false;
        }

        private void Update()
        {
            if (!Visible) return;
            _shownFor += Time.unscaledDeltaTime;
            _prompt.style.opacity = _shownFor < MinShowTime ? 0.25f : 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(_shownFor * 3f));
            if (_shownFor >= MinShowTime && AnyPress()) Hide();
        }

        private static bool AnyPress()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) return true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
            return false;
#else
            return Input.anyKeyDown;
#endif
        }

        private static string K(GameAction a) => ControlLabels.Get(a);

        /// <summary>Title and body of each tip, with the player's keys.</summary>
        public static (string title, string body) Text(StoryTip tip)
        {
            switch (tip)
            {
                case StoryTip.Move:
                    return ("MOVEMENT", $"RUN WITH {K(GameAction.MoveLeft)} / {K(GameAction.MoveRight)}.  JUMP WITH {K(GameAction.Jump)} - PRESS IT AGAIN IN THE AIR FOR A DOUBLE JUMP.\nJUMP AT A WALL, THEN JUMP AGAIN TO KICK OFF IT.");
                case StoryTip.Attack:
                    return ("ATTACK", $"STRIKE WITH {K(GameAction.Attack)}.\nTHE FASTER YOU MOVE, THE HARDER YOU HIT - KEEP YOUR SPEED UP.");
                case StoryTip.Slide:
                    return ("SLIDE", $"SLIDE WITH {K(GameAction.Slide)} - UNDER ATTACKS AND THROUGH LOW GAPS.\nA SLIDE INTO AN ENEMY HITS IT TOO.");
                case StoryTip.Spikes:
                    return ("SPIKES", "SPIKES HURT AND THROW YOU UP.\nDOUBLE JUMP OR KICK OFF A WALL TO GET OVER THEM.");
                case StoryTip.Checkpoint:
                    return ("CHECKPOINT  -  HOOK", $"STONE LANTERNS ARE CHECKPOINTS: IF YOU DIE, YOU COME BACK TO THE LAST ONE (THE ENEMIES DO TOO).\nYOU HAVE THE HOOK NOW: HOLD {K(GameAction.Hook)} TO THROW IT UP AHEAD, SWING, LET GO TO FLY.");
                case StoryTip.Lever:
                    return ("LEVER", "LEVERS OPEN GATES - JUST RUN INTO ONE.");
                case StoryTip.Fire:
                    return ("FIRE", "FIRE BURSTS OUT OF THE WALL AND DIES DOWN AGAIN.\nWAIT FOR THE FLAMES TO GO OUT, THEN PASS.");
                case StoryTip.Bridge:
                    return ("OLD BRIDGE", "THIS BRIDGE GIVES WAY UNDER YOUR FEET - DON'T STOP ON IT.");
                case StoryTip.Lift:
                    return ("LIFT", "STAND ON THE LIFT: IT CARRIES YOU UP AND DOWN.");
                case StoryTip.Boss:
                    return (StoryBoss.Name, "CUT OFF HIS 7 TENTACLES (3 HITS EACH) - ONLY THEN CAN YOU HURT HIS BODY.\nSTRIKE HIS MUD BACK AT HIM.  JUMP OVER THE SHOCKWAVES.");
                default:
                    return ("", "");
            }
        }
    }
}
