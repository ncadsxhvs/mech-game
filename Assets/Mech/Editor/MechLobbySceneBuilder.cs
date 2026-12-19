using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Mech.EditorTools.MechPrototypeSceneBuilder;

namespace Mech.EditorTools
{
    /// <summary>
    /// Builds the lobby scene: the player's mech on a turntable in a dark hangar, and the screen on which the
    /// pilot picks its type, skin, weapons and special move before launching. Rebuilt together with the
    /// prototype scene, from the same mech prefab.
    /// </summary>
    public static class MechLobbySceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MechLobby.unity";

        const string LitShader = "Universal Render Pipeline/Lit";

        public static void Build(GameObject playerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject mech = BuildHangar(playerPrefab);
            MechLobby lobby = BuildScreen(mech);
            lobby.turntable = mech.transform;

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ---- The hangar ----

        static GameObject BuildHangar(GameObject playerPrefab)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.33f, 0.42f);
            // The deck fades into the dark instead of ending in a line across the screen.
            var dark = new Color(0.035f, 0.04f, 0.07f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = dark;
            RenderSettings.fogStartDistance = 5.5f;
            RenderSettings.fogEndDistance = 13f;

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = dark;
            camera.fieldOfView = 40f;
            cameraObject.AddComponent<AudioListener>();
            // Off to one side of the mech, so the mech stands right of the middle, between the menu and the
            // details. The camera looks down the -z axis, so its right is the world's -x.
            cameraObject.transform.SetPositionAndRotation(new Vector3(0.48f, 1.3f, 4.9f), Quaternion.Euler(3f, 180f, 0f));

            Light Lamp(string name, LightType type, Color color, float intensity, Vector3 position, Vector3 euler)
            {
                var lampObject = new GameObject(name);
                lampObject.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
                var lamp = lampObject.AddComponent<Light>();
                lamp.type = type;
                lamp.color = color;
                lamp.intensity = intensity;
                lamp.range = 12f;
                lamp.shadows = LightShadows.None;
                return lamp;
            }

            Lamp("KeyLight", LightType.Directional, new Color(1f, 0.96f, 0.9f), 1.4f, Vector3.up * 5f,
                new Vector3(35f, 150f, 0f));
            Lamp("RimLight_Cool", LightType.Point, new Color(0.3f, 0.6f, 1f), 12f, new Vector3(-2.6f, 2.2f, -2.4f),
                Vector3.zero);
            Lamp("RimLight_Warm", LightType.Point, new Color(1f, 0.55f, 0.25f), 8f, new Vector3(2.8f, 1f, -1.8f),
                Vector3.zero);

            Material deck = Materials.Create("Lobby_Deck", LitShader, new Color(0.07f, 0.08f, 0.11f));
            Material plate = Materials.Create("Lobby_Turntable", LitShader, new Color(0.22f, 0.24f, 0.3f));
            Material glow = Materials.Create("Lobby_Glow", "Universal Render Pipeline/Unlit", new Color(0.35f, 0.75f, 1f));

            // The floor is solid, the mech stands on it under its own controller.
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Deck";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(40f, 1f, 40f);
            floor.GetComponent<Renderer>().sharedMaterial = deck;

            GameObject turntable = Visual(PrimitiveType.Cylinder, "Turntable", null, plate);
            turntable.transform.position = new Vector3(0f, 0.02f, 0f);
            turntable.transform.localScale = new Vector3(2.1f, 0.02f, 2.1f);
            GameObject ring = Visual(PrimitiveType.Cylinder, "TurntableRing", null, glow);
            ring.transform.position = new Vector3(0f, 0.012f, 0f);
            ring.transform.localScale = new Vector3(2.2f, 0.012f, 2.2f);

            // The real player mech, with its controls switched off: nothing is read from the devices here.
            GameObject mech = PlaceMech(playerPrefab, new Vector3(0f, 0.08f, 0f), 150f);
            var input = mech.GetComponent<MechInput>();
            input.readFromDevices = false;
            input.captureCursor = false;
            return mech;
        }

        // ---- The screen ----

        static MechLobby BuildScreen(GameObject mech)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            var canvasObject = new GameObject("Lobby", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var lobby = canvasObject.AddComponent<MechLobby>();
            lobby.preview = mech.GetComponent<MechLoadoutApplier>();
            lobby.kit = mech.GetComponent<MechTypeKit>();
            lobby.skinner = mech.GetComponent<MechSkinner>();
            lobby.body = mech.GetComponent<MechBody>();
            lobby.weapons = mech.GetComponent<MechWeapons>();
            lobby.special = mech.GetComponent<MechSpecial>();
            lobby.items = mech.GetComponent<MechItems>();

            Transform root = canvasObject.transform;
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var bottomRight = new Vector2(1f, 0f);
            var backing = new Color(0.02f, 0.025f, 0.045f, 0.82f);
            var muted = new Color(1f, 1f, 1f, 0.6f);

            TMP_Text title = Label("Title", root, topLeft, new Vector2(340f, -66f), new Vector2(560f, 70f),
                "HANGAR", 56f, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            Label("Subtitle", root, topLeft, new Vector2(340f, -112f), new Vector2(560f, 30f),
                "Build your mech, then launch.", 20f, TextAlignmentOptions.Left).color = muted;

            Panel("ChoicesBacking", root, topLeft, new Vector2(400f, -583f), new Vector2(720f, 866f), backing);

            void Section(string name, string text, float y)
            {
                TMP_Text label = Label(name, root, topLeft, new Vector2(380f, y), new Vector2(600f, 28f), text, 20f,
                    TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = muted;
            }

            // Mech type: three buttons, each underlined in the colour of its type.
            Section("TypeLabel", "MECH TYPE", -178f);
            lobby.typeButtons = new Button[MechTypes.Playable.Length];
            for (int i = 0; i < MechTypes.Playable.Length; i++)
            {
                MechType type = MechTypes.Playable[i];
                lobby.typeButtons[i] = Choice($"Type_{type}", root, topLeft, new Vector2(184f + i * 220f, -226f),
                    new Vector2(208f, 52f), MechTypes.Label(type), 24f, MechTypes.Colour(type), lobby.idleColor);
            }

            // Body: one button per shape the mech can wear.
            Section("BodyLabel", "BODY", -282f);
            MechBodyEntry[] bodies = lobby.body.bodies;
            lobby.bodyButtons = new Button[bodies.Length];
            float bodyWidth = (648f - (bodies.Length - 1) * 12f) / bodies.Length;
            for (int i = 0; i < bodies.Length; i++)
            {
                lobby.bodyButtons[i] = Choice($"Body_{bodies[i].name}", root, topLeft,
                    new Vector2(80f + bodyWidth * 0.5f + i * (bodyWidth + 12f), -330f), new Vector2(bodyWidth, 52f),
                    bodies[i].name.ToUpperInvariant(), 19f, Color.clear, lobby.idleColor);
            }

            // Skin: one button per paint job, underlined in its armour colour.
            Section("SkinLabel", "SKIN", -386f);
            MechSkinEntry[] skins = lobby.skinner.skins;
            lobby.skinButtons = new Button[skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                lobby.skinButtons[i] = Choice($"Skin_{skins[i].name}", root, topLeft,
                    new Vector2(156.5f + i * 165f, -434f), new Vector2(153f, 52f), skins[i].name.ToUpperInvariant(),
                    19f, skins[i].swatch, lobby.idleColor);
            }

            // Weapons: one row per slot, with its number key, arrows to change the weapon and a name plate.
            Section("WeaponsLabel", "WEAPONS  -  CLICK A NAME TO HOLD IT", -490f);
            int slots = MechWeapons.SlotCount;
            lobby.slotPrevious = new Button[slots];
            lobby.slotNext = new Button[slots];
            lobby.slotPlates = new Button[slots];
            lobby.slotNames = new TMP_Text[slots];
            lobby.slotColours = new Image[slots];
            for (int i = 0; i < slots; i++)
            {
                float y = -536f - i * 56f;
                Label($"Slot{i + 1}_Key", root, topLeft, new Vector2(104f, y), new Vector2(48f, 48f),
                    (i + 1).ToString(), 26f, TextAlignmentOptions.Center).color = muted;
                lobby.slotPrevious[i] = Choice($"Slot{i + 1}_Previous", root, topLeft, new Vector2(168f, y),
                    new Vector2(56f, 48f), "<", 28f, Color.clear, lobby.idleColor);
                lobby.slotPlates[i] = Choice($"Slot{i + 1}_Plate", root, topLeft, new Vector2(428f, y),
                    new Vector2(440f, 48f), "EMPTY", 24f, Color.white, lobby.idleColor);
                lobby.slotNext[i] = Choice($"Slot{i + 1}_Next", root, topLeft, new Vector2(692f, y),
                    new Vector2(56f, 48f), ">", 28f, Color.clear, lobby.idleColor);
                lobby.slotNames[i] = lobby.slotPlates[i].GetComponentInChildren<TMP_Text>();
                lobby.slotColours[i] = lobby.slotPlates[i].transform.Find("Colour").GetComponent<Image>();
            }

            // Special move.
            Section("SpecialLabel", "SPECIAL MOVE", -814f);
            lobby.specialButtons = new Button[SpecialMoves.All.Length];
            for (int i = 0; i < SpecialMoves.All.Length; i++)
            {
                SpecialMove move = SpecialMoves.All[i];
                lobby.specialButtons[i] = Choice($"Special_{move}", root, topLeft, new Vector2(184f + i * 220f, -862f),
                    new Vector2(208f, 52f), SpecialMoves.Label(move), 19f, new Color(1f, 0.8f, 0.25f), lobby.idleColor);
            }

            // Special item: only one kind is carried, so picking one puts the other back.
            Section("ItemLabel", "SPECIAL ITEM  -  CARRY ONE", -918f);
            ItemSlot[] items = lobby.items.arsenal;
            lobby.itemButtons = new Button[items.Length];
            float itemWidth = (648f - (items.Length - 1) * 12f) / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                lobby.itemButtons[i] = Choice($"Item_{items[i].name}", root, topLeft,
                    new Vector2(80f + itemWidth * 0.5f + i * (itemWidth + 12f), -966f), new Vector2(itemWidth, 52f),
                    items[i].name.ToUpperInvariant(), 19f, items[i].color, lobby.idleColor);
            }

            // Details of whatever was picked last.
            Panel("DetailsBacking", root, topRight, new Vector2(-260f, -330f), new Vector2(440f, 420f), backing);
            lobby.detailTitle = Label("DetailsTitle", root, topRight, new Vector2(-260f, -156f), new Vector2(400f, 40f),
                string.Empty, 28f, TextAlignmentOptions.Left);
            lobby.detailTitle.fontStyle = FontStyles.Bold;
            lobby.detailTitle.enableAutoSizing = true;
            lobby.detailTitle.fontSizeMin = 18f;
            lobby.detailTitle.fontSizeMax = 28f;
            lobby.detailTitle.textWrappingMode = TextWrappingModes.NoWrap;
            lobby.detailBody = Label("DetailsBody", root, topRight, new Vector2(-260f, -356f), new Vector2(400f, 340f),
                string.Empty, 19f, TextAlignmentOptions.TopLeft);

            // Launch.
            lobby.launchButton = Choice("Launch", root, bottomRight, new Vector2(-260f, 120f), new Vector2(440f, 96f),
                "LAUNCH", 44f, Color.clear, new Color(1f, 0.8f, 0.25f));
            lobby.launchButton.GetComponentInChildren<TMP_Text>().color = Color.black;
            Label("LaunchHint", root, bottomRight, new Vector2(-260f, 52f), new Vector2(440f, 26f),
                "or press Enter", 18f, TextAlignmentOptions.Center).color = muted;

            return lobby;
        }

        /// <summary>
        /// A button: a box that takes clicks, a bold label, and a strip along its bottom edge in a colour that
        /// says what the choice is. A clear strip colour leaves the strip out of sight.
        /// </summary>
        static Button Choice(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            string text, float fontSize, Color strip, Color boxColor)
        {
            Image box = Panel(name, parent, anchor, position, size, boxColor);
            box.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box;
            // The lobby colours the box itself to show what is picked, the tint only answers the pointer.
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.82f, 0.9f, 1f);
            colors.pressedColor = new Color(0.65f, 0.75f, 0.9f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            // Keyboard focus would leave a choice looking pressed after a click.
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            TMP_Text label = Label("Label", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f),
                size - new Vector2(12f, 8f), text, fontSize, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = fontSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            Image colour = Panel("Colour", box.transform, new Vector2(0.5f, 0f), new Vector2(0f, 4f),
                new Vector2(size.x - 16f, 4f), strip);
            colour.enabled = strip.a > 0f;
            return button;
        }
    }
}
