using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Mech.EditorTools.MechPrototypeSceneBuilder;
using static Mech.EditorTools.MechLobbySceneBuilder;

namespace Mech.EditorTools
{
    /// <summary>
    /// Builds what is around the fight: the main menu scene, the settings screen that the menu and the battles
    /// share, and the pause and result screens of a battle.
    /// </summary>
    public static class MechShellBuilder
    {
        public const string MenuScenePath = "Assets/Scenes/MechMenu.unity";

        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Color Idle = new Color(1f, 1f, 1f, 0.12f);
        static readonly Color Muted = new Color(1f, 1f, 1f, 0.6f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
        static readonly Color Backing = new Color(0.02f, 0.025f, 0.045f, 0.96f);

        // ---- Pieces ----

        /// <summary>A screen that takes clicks, laid out for 1920 by 1080 and scaled to whatever it is shown on.</summary>
        static Transform Screen(string name, int order)
        {
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("EventSystem");
                events.AddComponent<EventSystem>();
                events.AddComponent<InputSystemUIInputModule>();
            }

            var canvasObject = new GameObject(name, typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            // Every button on the screen clicks.
            var sounds = canvasObject.AddComponent<MechUiSounds>();
            sounds.source = BuildUiAudio();
            sounds.click = Sound("Ui_Click");
            return canvasObject.transform;
        }

        /// <summary>Something that fills its parent, so what is put in it is placed as if it sat in the parent.</summary>
        static RectTransform Fill(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>Darkens everything behind a screen and keeps clicks from reaching it.</summary>
        static RectTransform Dim(string name, Transform parent, float darkness)
        {
            RectTransform rect = Fill(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, darkness);
            image.raycastTarget = true;
            return rect;
        }

        /// <summary>The button that goes forward: gold, with black lettering.</summary>
        static Button Forward(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string text,
            float fontSize)
        {
            Button button = Choice(name, parent, anchor, position, size, text, fontSize, Color.clear, Gold);
            button.GetComponentInChildren<TMP_Text>().color = Color.black;
            return button;
        }

        static Slider SliderControl(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            float min, float max)
        {
            RectTransform rect = Rect(name, parent, anchor, position, size);
            // The whole box takes the pointer, not just the thin track.
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            RectTransform Strip(string stripName, Transform stripParent, Color color)
            {
                var strip = (RectTransform)new GameObject(stripName, typeof(RectTransform)).transform;
                strip.SetParent(stripParent, false);
                strip.anchorMin = new Vector2(0f, 0.5f);
                strip.anchorMax = new Vector2(1f, 0.5f);
                strip.sizeDelta = new Vector2(0f, 8f);
                var image = strip.gameObject.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                return strip;
            }

            // The slider stretches the fill over its parent, so the parent is the thin strip.
            RectTransform fillArea = Strip("Track", rect, new Color(1f, 1f, 1f, 0.2f));
            RectTransform fill = Fill("Fill", fillArea);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = new Color(1f, 1f, 1f, 0.9f);
            fillImage.raycastTarget = false;

            RectTransform handleArea = Fill("HandleArea", rect);
            handleArea.offsetMin = new Vector2(8f, 0f);
            handleArea.offsetMax = new Vector2(-8f, 0f);
            var handle = (RectTransform)new GameObject("Handle", typeof(RectTransform)).transform;
            handle.SetParent(handleArea, false);
            handle.sizeDelta = new Vector2(16f, 0f);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = Color.white;

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = max;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        // ---- Settings ----

        /// <summary>
        /// The settings screen: a panel in the middle of a darkened screen, with a tab each for graphics, audio
        /// and controls. Positions are measured from the panel's top left corner.
        /// </summary>
        internal static MechSettingsPanel BuildSettings(Transform root)
        {
            RectTransform overlay = Dim("Settings", root, 0.6f);
            var settings = overlay.gameObject.AddComponent<MechSettingsPanel>();
            Transform panel = Panel("Panel", overlay, Centre, Vector2.zero, new Vector2(1100f, 860f), Backing).transform;

            TMP_Text title = Label("Title", panel, TopLeft, new Vector2(260f, -58f), new Vector2(400f, 56f), "SETTINGS",
                40f, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;

            // Named in both languages, so it can be found by someone who cannot read the one in force.
            Label("LanguageName", panel, TopLeft, new Vector2(664f, -58f), new Vector2(300f, 34f), "LANGUAGE  语言",
                20f, TextAlignmentOptions.Right).color = Muted;
            settings.languageButton = Choice("Language", panel, TopLeft, new Vector2(940f, -58f),
                new Vector2(200f, 48f), MechText.OwnName(MechText.English), 22f, Color.clear, Idle);

            string[] tabs = { "GRAPHICS", "AUDIO", "CONTROLS" };
            settings.tabButtons = new Button[tabs.Length];
            settings.tabPages = new GameObject[tabs.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                settings.tabButtons[i] = Choice($"Tab_{tabs[i]}", panel, TopLeft, new Vector2(180f + i * 252f, -132f),
                    new Vector2(240f, 52f), tabs[i], 22f, Color.clear, Idle);
            }

            Panel("TabLine", panel, TopLeft, new Vector2(550f, -170f), new Vector2(980f, 2f), new Color(1f, 1f, 1f, 0.15f));
            for (int i = 0; i < tabs.Length; i++) settings.tabPages[i] = Fill($"Page_{tabs[i]}", panel).gameObject;
            Transform graphics = settings.tabPages[0].transform;
            Transform audio = settings.tabPages[1].transform;
            Transform controls = settings.tabPages[2].transform;

            // A row: what is set, on the left, and the control that sets it, on the right.
            Transform Row(Transform page, string name, string text, float y)
            {
                RectTransform row = Fill($"Row_{name}", page);
                Label("Name", row, TopLeft, new Vector2(260f, y), new Vector2(400f, 40f), text, 24f,
                    TextAlignmentOptions.Left);
                return row;
            }

            void Stepper(Transform row, float y, out Button previous, out Button next, out TMP_Text value)
            {
                previous = Choice("Previous", row, TopLeft, new Vector2(584f, y), new Vector2(48f, 48f), "<", 26f,
                    Color.clear, Idle);
                value = Label("Value", row, TopLeft, new Vector2(800f, y), new Vector2(360f, 40f), "-", 22f,
                    TextAlignmentOptions.Center);
                value.fontStyle = FontStyles.Bold;
                value.textWrappingMode = TextWrappingModes.NoWrap;
                next = Choice("Next", row, TopLeft, new Vector2(1016f, y), new Vector2(48f, 48f), ">", 26f,
                    Color.clear, Idle);
            }

            Button Toggle(Transform row, float y) => Choice("Toggle", row, TopLeft, new Vector2(800f, y),
                new Vector2(480f, 48f), "ON", 22f, Color.clear, Idle);

            Slider Slide(Transform row, float y, float min, float max, out TMP_Text value)
            {
                value = Label("Value", row, TopLeft, new Vector2(996f, y), new Vector2(88f, 36f), "100%", 22f,
                    TextAlignmentOptions.Right);
                value.fontStyle = FontStyles.Bold;
                return SliderControl("Slider", row, TopLeft, new Vector2(750f, y), new Vector2(380f, 32f), min, max);
            }

            void Note(Transform page, string text, float y)
            {
                Label("Note", page, TopLeft, new Vector2(550f, y), new Vector2(980f, 28f), text, 18f,
                    TextAlignmentOptions.Left).color = Muted;
            }

            // Graphics.
            Transform quality = Row(graphics, "Quality", "QUALITY", -226f);
            Stepper(quality, -226f, out settings.qualityPrevious, out settings.qualityNext, out settings.qualityLabel);
            Transform display = Row(graphics, "Display", "DISPLAY", -298f);
            settings.fullscreenButton = Toggle(display, -298f);
            Transform resolution = Row(graphics, "Resolution", "RESOLUTION", -370f);
            Stepper(resolution, -370f, out settings.resolutionPrevious, out settings.resolutionNext,
                out settings.resolutionLabel);
            Transform vsync = Row(graphics, "VSync", "VERTICAL SYNC", -442f);
            settings.vsyncButton = Toggle(vsync, -442f);
            settings.desktopOnly = new[] { display.gameObject, resolution.gameObject };
            Note(graphics, "Everything takes hold the moment it is set.", -510f);

            // Audio.
            settings.masterSlider = Slide(Row(audio, "Master", "MASTER VOLUME", -226f), -226f, 0f, 1f,
                out settings.masterLabel);
            settings.musicSlider = Slide(Row(audio, "Music", "MUSIC", -298f), -298f, 0f, 1f, out settings.musicLabel);
            settings.effectsSlider = Slide(Row(audio, "Effects", "EFFECTS", -370f), -370f, 0f, 1f,
                out settings.effectsLabel);
            Note(audio, "Effects are the sounds of the fight and of the buttons.", -438f);

            // Controls: how the view turns, then a key for every control, in two columns.
            settings.sensitivitySlider = Slide(Row(controls, "Sensitivity", "LOOK SENSITIVITY", -220f), -220f,
                MechSettings.MinSensitivity, MechSettings.MaxSensitivity, out settings.sensitivityLabel);
            settings.invertButton = Toggle(Row(controls, "Invert", "INVERT LOOKING UP AND DOWN", -282f), -282f);
            Note(controls, "KEYBOARD AND MOUSE  -  CLICK A KEY, THEN PRESS THE NEW ONE. ESC GIVES UP.", -336f);

            const int Rows = 9;
            settings.keyButtons = new Button[MechKeys.Count];
            for (int i = 0; i < MechKeys.Count; i++)
            {
                var key = (MechKey)i;
                float x = 60f + (i / Rows) * 500f;
                float y = -378f - (i % Rows) * 42f;
                TMP_Text name = Label($"Key_{key}_Name", controls, TopLeft, new Vector2(x + 120f, y),
                    new Vector2(240f, 34f), MechKeys.Name(key), 20f, TextAlignmentOptions.Left);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                settings.keyButtons[i] = Choice($"Key_{key}", controls, TopLeft, new Vector2(x + 360f, y),
                    new Vector2(220f, 36f), MechKeys.Label(MechKeys.Default(key)).ToUpperInvariant(), 18f, Color.clear,
                    Idle);
            }

            settings.resetKeysButton = Choice("ResetKeys", controls, TopLeft, new Vector2(910f, -806f),
                new Vector2(260f, 52f), "RESET KEYS", 20f, Color.clear, Idle);
            Label("PadNote", controls, TopLeft, new Vector2(630f, -806f), new Vector2(260f, 26f),
                "Gamepad buttons are fixed.", 18f, TextAlignmentOptions.Right).color = Muted;

            settings.closeButton = Choice("Close", panel, TopLeft, new Vector2(180f, -806f), new Vector2(240f, 52f),
                "<  BACK", 22f, Color.clear, Idle);
            Label("CloseHint", panel, TopLeft, new Vector2(380f, -806f), new Vector2(140f, 26f), "or press Esc", 18f,
                TextAlignmentOptions.Left).color = Muted;

            overlay.gameObject.SetActive(false);
            return settings;
        }

        // ---- Main menu ----

        /// <summary>The main menu: the game's name, play, settings and quit, in front of the mech in its hangar.</summary>
        public static void BuildMenuScene(GameObject playerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject mech = BuildHangar(playerPrefab);
            BuildMusic("Music_Suspenseful", 0.3f);

            Transform root = Screen("Menu", 0);
            var menu = root.gameObject.AddComponent<MechMenu>();
            menu.preview = mech.GetComponent<MechLoadoutApplier>();
            menu.turntable = mech.transform;

            RectTransform buttons = Fill("Buttons", root);
            menu.buttons = buttons.gameObject;
            TMP_Text title = Label("Title", buttons, TopLeft, new Vector2(480f, -300f), new Vector2(800f, 120f),
                PlayerSettings.productName.ToUpperInvariant(), 104f, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true;
            title.fontSizeMin = 48f;
            title.fontSizeMax = 104f;
            Label("Subtitle", buttons, TopLeft, new Vector2(480f, -384f), new Vector2(800f, 34f),
                "Team mech combat, up to three against three.", 24f, TextAlignmentOptions.Left).color = Muted;

            menu.playButton = Forward("Play", buttons, TopLeft, new Vector2(300f, -520f), new Vector2(440f, 84f),
                "PLAY", 40f);
            Label("PlayHint", buttons, TopLeft, new Vector2(630f, -520f), new Vector2(180f, 26f), "or press Enter",
                18f, TextAlignmentOptions.Left).color = Muted;
            menu.settingsButton = Choice("Settings", buttons, TopLeft, new Vector2(300f, -624f), new Vector2(440f, 84f),
                "SETTINGS", 32f, Color.clear, Idle);
            menu.quitButton = Choice("Quit", buttons, TopLeft, new Vector2(300f, -728f), new Vector2(440f, 84f),
                "QUIT", 32f, Color.clear, Idle);
            menu.version = Label("Version", buttons, Vector2.zero, new Vector2(260f, 44f), new Vector2(360f, 26f),
                "v0", 16f, TextAlignmentOptions.Left);
            menu.version.color = Muted;

            menu.settings = BuildSettings(root);
            EditorSceneManager.SaveScene(scene, MenuScenePath);
        }

        // ---- Battle ----

        /// <summary>The screens that stop a battle: pause, with the settings behind it, and the result.</summary>
        public static void BuildBattleMenu(MechMatch match, MechInput input)
        {
            // Over the HUD.
            Transform root = Screen("BattleMenu", 20);
            var menu = root.gameObject.AddComponent<MechBattleMenu>();
            menu.match = match;
            menu.input = input;

            Button Stacked(string name, Transform panel, float y, string text, bool forward)
            {
                var size = new Vector2(400f, 64f);
                return forward
                    ? Forward(name, panel, Centre, new Vector2(0f, y), size, text, 28f)
                    : Choice(name, panel, Centre, new Vector2(0f, y), size, text, 24f, Color.clear, Idle);
            }

            RectTransform pause = Dim("Pause", root, 0.6f);
            menu.pausePanel = pause.gameObject;
            // Two panels side by side: what to do on the left, the controls on the right.
            Transform pausePanel = Panel("Panel", pause, Centre, new Vector2(-240f, 0f), new Vector2(520f, 560f), Backing).transform;
            TMP_Text pauseTitle = Label("Title", pausePanel, Centre, new Vector2(0f, 204f), new Vector2(460f, 64f),
                "PAUSED", 48f, TextAlignmentOptions.Center);
            pauseTitle.fontStyle = FontStyles.Bold;
            menu.resumeButton = Stacked("Resume", pausePanel, 96f, "RESUME", true);
            menu.settingsButton = Stacked("Settings", pausePanel, 16f, "SETTINGS", false);
            menu.lobbyButton = Stacked("Lobby", pausePanel, -64f, "BACK TO THE LOBBY", false);
            menu.menuButton = Stacked("Menu", pausePanel, -144f, "MAIN MENU", false);
            Label("Hint", pausePanel, Centre, new Vector2(0f, -224f), new Vector2(460f, 26f), "Esc resumes", 18f,
                TextAlignmentOptions.Center).color = Muted;

            // The legend that the battle HUD only shows at the start. Written from the keys as they are set.
            Transform controlsPanel = Panel("ControlsPanel", pause, Centre, new Vector2(270f, 0f), new Vector2(460f, 560f), Backing).transform;
            TMP_Text controlsTitle = Label("Title", controlsPanel, Centre, new Vector2(0f, 220f), new Vector2(400f, 44f),
                "CONTROLS", 30f, TextAlignmentOptions.Left);
            controlsTitle.fontStyle = FontStyles.Bold;
            menu.pauseControls = Label("Controls", controlsPanel, Centre, new Vector2(0f, -34f), new Vector2(400f, 440f),
                MechKeys.Legend(), 19f, TextAlignmentOptions.TopLeft);
            menu.pauseControls.color = new Color(1f, 1f, 1f, 0.8f);
            menu.pauseControls.textWrappingMode = TextWrappingModes.NoWrap;
            menu.pauseControls.overflowMode = TextOverflowModes.Ellipsis;
            menu.pauseControls.lineSpacing = 18f;

            RectTransform result = Dim("Result", root, 0.7f);
            menu.resultPanel = result.gameObject;
            Transform resultPanel = Panel("Panel", result, Centre, Vector2.zero, new Vector2(760f, 620f), Backing).transform;
            menu.resultTitle = Label("Title", resultPanel, Centre, new Vector2(0f, 220f), new Vector2(700f, 104f),
                "VICTORY", 88f, TextAlignmentOptions.Center);
            menu.resultTitle.fontStyle = FontStyles.Bold;
            menu.resultTitle.textWrappingMode = TextWrappingModes.NoWrap;
            menu.resultScore = Label("Score", resultPanel, Centre, new Vector2(0f, 122f), new Vector2(700f, 70f),
                "0  -  0", 56f, TextAlignmentOptions.Center);
            menu.resultScore.fontStyle = FontStyles.Bold;
            menu.resultDetail = Label("Detail", resultPanel, Centre, new Vector2(0f, 62f), new Vector2(700f, 36f),
                string.Empty, 24f, TextAlignmentOptions.Center);
            menu.resultDetail.color = Muted;
            menu.rematchButton = Stacked("Rematch", resultPanel, -36f, "PLAY AGAIN", true);
            menu.resultLobbyButton = Stacked("Lobby", resultPanel, -116f, "BACK TO THE LOBBY", false);
            menu.resultMenuButton = Stacked("Menu", resultPanel, -196f, "MAIN MENU", false);
            Label("Hint", resultPanel, Centre, new Vector2(0f, -268f), new Vector2(460f, 26f), "Enter plays again",
                18f, TextAlignmentOptions.Center).color = Muted;

            menu.settings = BuildSettings(root);
            pause.gameObject.SetActive(false);
            result.gameObject.SetActive(false);
        }
    }
}
