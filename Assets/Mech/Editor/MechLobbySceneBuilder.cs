using System.IO;
using TMPro;
using UnityEditor;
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
    /// pilot picks its type, skin, weapons and special move, and then the two teams, before launching. Rebuilt together with the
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

        internal static GameObject BuildHangar(GameObject playerPrefab)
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
            MechAtmosphere.Apply(camera, "Look_Lobby", MechAtmosphere.Hangar);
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

            // Music for the hangar, and a click for every button.
            BuildMusic("Music_Suspenseful", 0.3f);
            lobby.uiAudio = BuildUiAudio();
            lobby.clickSound = Sound("Ui_Click");

            Transform root = canvasObject.transform;
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var centre = new Vector2(0.5f, 0.5f);
            var bottomRight = new Vector2(1f, 0f);
            var backing = new Color(0.02f, 0.025f, 0.045f, 0.82f);
            var muted = new Color(1f, 1f, 1f, 0.6f);

            lobby.title = Label("Title", root, topLeft, new Vector2(340f, -66f), new Vector2(560f, 70f),
                "HANGAR", 56f, TextAlignmentOptions.Left);
            lobby.title.fontStyle = FontStyles.Bold;
            lobby.subtitle = Label("Subtitle", root, topLeft, new Vector2(400f, -112f), new Vector2(680f, 30f),
                "Build your mech, then pick the teams.", 20f, TextAlignmentOptions.Left);
            lobby.subtitle.color = muted;

            // The way out, top right on the hangar page: back to the main menu.
            Button ToMenu(Transform page)
            {
                Button button = Choice("ToMenu", page, topRight, new Vector2(-156f, -66f), new Vector2(232f, 52f),
                    "<  MAIN MENU", 22f, Color.clear, lobby.idleColor);
                Label("ToMenuHint", page, topRight, new Vector2(-356f, -66f), new Vector2(140f, 26f),
                    "or press Esc", 18f, TextAlignmentOptions.Right).color = muted;
                return button;
            }

            // The two pages. Each fills the screen, so what is on it is placed as if it sat on the screen itself.
            RectTransform Page(string name)
            {
                var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                page.SetParent(root, false);
                page.anchorMin = Vector2.zero;
                page.anchorMax = Vector2.one;
                page.offsetMin = page.offsetMax = Vector2.zero;
                return page;
            }

            Transform hangar = Page("Hangar");
            Transform teams = Page("Teams");
            lobby.hangarPage = hangar.gameObject;
            lobby.teamsPage = teams.gameObject;
            lobby.menuButton = ToMenu(hangar);

            Panel("ChoicesBacking", hangar, topLeft, new Vector2(400f, -583f), new Vector2(720f, 866f), backing);

            void Section(string name, string text, float y)
            {
                TMP_Text label = Label(name, hangar, topLeft, new Vector2(380f, y), new Vector2(600f, 28f), text, 20f,
                    TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = muted;
            }

            // Character: one button each, with its name over its mech type, underlined in the type's colour. More
            // than four go in two rows, in the same space.
            Section("CharacterLabel", "CHARACTER", -178f);
            MechBodyEntry[] bodies = lobby.body.bodies;
            lobby.bodyButtons = new Button[bodies.Length];
            int rows = bodies.Length > 4 ? 2 : 1;
            int columns = (bodies.Length + rows - 1) / rows;
            float bodyWidth = (648f - (columns - 1) * 12f) / columns;
            float bodyHeight = (156f - (rows - 1) * 10f) / rows;
            for (int i = 0; i < bodies.Length; i++)
            {
                MechType type = MechCharacters.TypeOf(bodies[i].id);
                int row = i / columns, column = i % columns;
                float y = -278f + 78f - bodyHeight * 0.5f - row * (bodyHeight + 10f);
                lobby.bodyButtons[i] = Choice($"Body_{bodies[i].name}", hangar, topLeft,
                    new Vector2(80f + bodyWidth * 0.5f + column * (bodyWidth + 12f), y), new Vector2(bodyWidth, bodyHeight),
                    bodies[i].name.ToUpperInvariant(), 22f, MechTypes.Colour(type), lobby.idleColor);
                Transform button = lobby.bodyButtons[i].transform;
                float spread = bodyHeight * 0.13f;
                ((RectTransform)button.Find("Label")).anchoredPosition = new Vector2(0f, spread);
                TMP_Text typeName = Label("Type", button, centre, new Vector2(0f, -spread - 6f), new Vector2(bodyWidth - 12f, 26f),
                    MechTypes.Label(type), 17f, TextAlignmentOptions.Center);
                typeName.fontStyle = FontStyles.Bold;
                typeName.color = MechTypes.Colour(type);
                typeName.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // Skin: one button per paint job, underlined in its armour colour.
            Section("SkinLabel", "SKIN", -386f);
            MechSkinEntry[] skins = lobby.skinner.skins;
            lobby.skinButtons = new Button[skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                lobby.skinButtons[i] = Choice($"Skin_{skins[i].name}", hangar, topLeft,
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
            lobby.slotIcons = new Image[slots];
            for (int i = 0; i < slots; i++)
            {
                float y = -536f - i * 56f;
                Label($"Slot{i + 1}_Key", hangar, topLeft, new Vector2(104f, y), new Vector2(48f, 48f),
                    (i + 1).ToString(), 26f, TextAlignmentOptions.Center).color = muted;
                lobby.slotPrevious[i] = Choice($"Slot{i + 1}_Previous", hangar, topLeft, new Vector2(168f, y),
                    new Vector2(56f, 48f), "<", 28f, Color.clear, lobby.idleColor);
                lobby.slotPlates[i] = Choice($"Slot{i + 1}_Plate", hangar, topLeft, new Vector2(428f, y),
                    new Vector2(440f, 48f), "EMPTY", 24f, Color.white, lobby.idleColor);
                lobby.slotNext[i] = Choice($"Slot{i + 1}_Next", hangar, topLeft, new Vector2(692f, y),
                    new Vector2(56f, 48f), ">", 28f, Color.clear, lobby.idleColor);
                lobby.slotNames[i] = lobby.slotPlates[i].GetComponentInChildren<TMP_Text>();
                lobby.slotColours[i] = lobby.slotPlates[i].transform.Find("Colour").GetComponent<Image>();
                // The picture of the weapon, at the left end of its plate.
                // On a dark plate of its own, so a pale weapon shows on the bright plate of the picked slot.
                Panel("IconPlate", lobby.slotPlates[i].transform, new Vector2(0f, 0.5f), new Vector2(50f, 2f),
                    new Vector2(84f, 34f), new Color(0.04f, 0.06f, 0.1f, 0.85f));
                lobby.slotIcons[i] = Panel("Icon", lobby.slotPlates[i].transform, new Vector2(0f, 0.5f),
                    new Vector2(50f, 2f), new Vector2(72f, 30f), Color.white);
                lobby.slotIcons[i].preserveAspect = true;
                lobby.slotIcons[i].enabled = false;
            }

            // Special move: the character's own, named here. Clicking it shows what it does.
            Section("SpecialLabel", "SPECIAL MOVE  -  COMES WITH THE CHARACTER", -814f);
            lobby.specialButton = Choice("Special", hangar, topLeft, new Vector2(404f, -862f), new Vector2(648f, 52f),
                SpecialMoves.Label(SpecialMoves.Of(lobby.body.startingBody, MechType.Shooter)), 21f,
                new Color(1f, 0.8f, 0.25f), lobby.idleColor);
            lobby.specialName = lobby.specialButton.GetComponentInChildren<TMP_Text>();

            // Special item: only one kind is carried, so picking one puts the other back.
            Section("ItemLabel", "SPECIAL ITEM  -  CARRY ONE", -918f);
            ItemSlot[] items = lobby.items.arsenal;
            lobby.itemButtons = new Button[items.Length];
            float itemWidth = (648f - (items.Length - 1) * 12f) / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                lobby.itemButtons[i] = Choice($"Item_{items[i].name}", hangar, topLeft,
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

            // Under the details, on the hangar page: the numbers of the picked type or weapon as bars, each a
            // share of the best in the game, so two choices can be compared at a glance.
            Image stats = Panel("StatsBacking", hangar, topRight, new Vector2(-260f, -631f), new Vector2(440f, 150f), backing);
            lobby.statsGroup = stats.gameObject;
            const int StatRows = 5;
            lobby.statRows = new GameObject[StatRows];
            lobby.statNames = new TMP_Text[StatRows];
            lobby.statFills = new RectTransform[StatRows];
            lobby.statValues = new TMP_Text[StatRows];
            for (int i = 0; i < StatRows; i++)
            {
                RectTransform row = Rect($"Stat{i + 1}", stats.transform, centre, new Vector2(0f, 52f - i * 26f),
                    new Vector2(400f, 24f));
                lobby.statRows[i] = row.gameObject;
                lobby.statNames[i] = Label("Name", row, centre, new Vector2(-132f, 0f), new Vector2(136f, 24f),
                    string.Empty, 16f, TextAlignmentOptions.Left);
                lobby.statNames[i].fontStyle = FontStyles.Bold;
                lobby.statNames[i].color = muted;
                lobby.statNames[i].textWrappingMode = TextWrappingModes.NoWrap;
                lobby.statFills[i] = Bar("Bar", row, centre, new Vector2(12f, 0f), new Vector2(128f, 8f),
                    new Color(1f, 1f, 1f, 0.15f), Color.white, out _);
                lobby.statValues[i] = Label("Value", row, centre, new Vector2(140f, 0f), new Vector2(120f, 24f),
                    string.Empty, 16f, TextAlignmentOptions.Right);
                lobby.statValues[i].textWrappingMode = TextWrappingModes.NoWrap;
            }

            // Under that: the triangle of the three types. An arrow goes from each type to the one it beats.
            Transform triangle = Panel("TriangleBacking", hangar, topRight, new Vector2(-260f, -806f),
                new Vector2(440f, 180f), backing).transform;
            Vector2[] corners = { new Vector2(0f, 54f), new Vector2(140f, -24f), new Vector2(-140f, -24f) };
            // Where each arrow leaves its own type and where it reaches the type it beats.
            Vector2[] starts = { new Vector2(68f, 42f), new Vector2(72f, -24f), new Vector2(-116f, 0f) };
            Vector2[] ends = { new Vector2(116f, 0f), new Vector2(-72f, -24f), new Vector2(-68f, 42f) };
            int types = MechTypes.Playable.Length;
            lobby.triangleNodes = new Image[types];
            lobby.triangleLabels = new TMP_Text[types];
            lobby.triangleArrows = new GameObject[types];
            for (int i = 0; i < types; i++)
            {
                MechType type = MechTypes.Playable[i];
                Vector2 along = ends[i] - starts[i];
                RectTransform arrow = Rect($"Arrow_{type}", triangle, centre, (starts[i] + ends[i]) * 0.5f,
                    new Vector2(along.magnitude, 20f));
                arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
                Panel("Line", arrow, centre, Vector2.zero, new Vector2(along.magnitude, 3f), lobby.arrowColor);
                // The head: two strokes that meet at the far end.
                float tip = along.magnitude * 0.5f - 6f;
                Panel("Head_Up", arrow, centre, new Vector2(tip, 4f), new Vector2(15f, 3f), lobby.arrowColor)
                    .rectTransform.localRotation = Quaternion.Euler(0f, 0f, -35f);
                Panel("Head_Down", arrow, centre, new Vector2(tip, -4f), new Vector2(15f, 3f), lobby.arrowColor)
                    .rectTransform.localRotation = Quaternion.Euler(0f, 0f, 35f);
                lobby.triangleArrows[i] = arrow.gameObject;
            }

            for (int i = 0; i < types; i++)
            {
                MechType type = MechTypes.Playable[i];
                lobby.triangleNodes[i] = Panel($"Node_{type}", triangle, centre, corners[i], new Vector2(128f, 36f),
                    MechTypes.Colour(type));
                lobby.triangleLabels[i] = Label("Name", lobby.triangleNodes[i].transform, centre, Vector2.zero,
                    new Vector2(120f, 28f), MechTypes.Label(type), 18f, TextAlignmentOptions.Center);
                lobby.triangleLabels[i].fontStyle = FontStyles.Bold;
                lobby.triangleLabels[i].textWrappingMode = TextWrappingModes.NoWrap;
                lobby.triangleLabels[i].enableAutoSizing = true;
                lobby.triangleLabels[i].fontSizeMin = 12f;
                lobby.triangleLabels[i].fontSizeMax = 18f;
            }

            lobby.triangleCaption = Label("Caption", triangle, centre, new Vector2(0f, -68f), new Vector2(410f, 24f),
                string.Empty, 15f, TextAlignmentOptions.Center);
            lobby.triangleCaption.color = muted;
            lobby.triangleCaption.textWrappingMode = TextWrappingModes.NoWrap;
            lobby.triangleCaption.enableAutoSizing = true;
            lobby.triangleCaption.fontSizeMin = 11f;
            lobby.triangleCaption.fontSizeMax = 15f;

            // The way forward sits in the same place on both pages: on to the teams, then into the battle.
            var gold = new Color(1f, 0.8f, 0.25f);
            Button Forward(string name, Transform page, string text)
            {
                Button button = Choice(name, page, bottomRight, new Vector2(-260f, 120f), new Vector2(440f, 96f),
                    text, 44f, Color.clear, gold);
                button.GetComponentInChildren<TMP_Text>().color = Color.black;
                Label(name + "Hint", page, bottomRight, new Vector2(-260f, 52f), new Vector2(440f, 26f),
                    "or press Enter", 18f, TextAlignmentOptions.Center).color = muted;
                return button;
            }

            lobby.teamsButton = Forward("ToTeams", hangar, "TEAMS  >");
            lobby.launchButton = Forward("Launch", teams, "LAUNCH");

            // The teams page: three seats a side. The pilot's own seat is taken, the others take a bot each.
            var teamBlue = new Color(0.45f, 0.75f, 1f);
            var teamRed = new Color(1f, 0.4f, 0.35f);
            Panel("TeamsBacking", teams, topLeft, new Vector2(400f, -510f), new Vector2(720f, 720f), backing);

            void TeamHeading(string name, string text, float y)
            {
                TMP_Text label = Label(name, teams, topLeft, new Vector2(380f, y), new Vector2(600f, 28f), text, 20f,
                    TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = muted;
            }

            Button Seat(string name, float y, Color strip) => Choice(name, teams, topLeft, new Vector2(404f, y),
                new Vector2(648f, 56f), "EMPTY  -  CLICK TO ADD A BOT", 22f, strip, lobby.idleColor);

            TeamHeading("BlueLabel", "BLUE TEAM  -  YOUR SIDE", -178f);
            // The pilot's seat looks like a taken seat, and cannot be clicked.
            Image pilot = Panel("BlueSeat1", teams, topLeft, new Vector2(404f, -230f), new Vector2(648f, 56f),
                lobby.selectedColor);
            lobby.pilotSeat = Label("Label", pilot.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f),
                new Vector2(636f, 48f), "YOU", 22f, TextAlignmentOptions.Center);
            lobby.pilotSeat.fontStyle = FontStyles.Bold;
            lobby.pilotSeat.color = lobby.selectedTextColor;
            lobby.pilotSeat.textWrappingMode = TextWrappingModes.NoWrap;
            Panel("Colour", pilot.transform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(632f, 4f), teamBlue);
            lobby.blueSeats = new Button[MechTeams.SeatsPerTeam - 1];
            for (int i = 0; i < lobby.blueSeats.Length; i++)
                lobby.blueSeats[i] = Seat($"BlueSeat{i + 2}", -294f - i * 64f, teamBlue);

            TeamHeading("RedLabel", "RED TEAM  -  THE ENEMY", -424f);
            lobby.redSeats = new Button[MechTeams.SeatsPerTeam];
            for (int i = 0; i < lobby.redSeats.Length; i++)
                lobby.redSeats[i] = Seat($"RedSeat{i + 1}", -476f - i * 64f, teamRed);

            // Where the fight is: one button per map.
            TeamHeading("MapLabel", "MAP", -670f);
            lobby.mapButtons = new Button[MechMaps.All.Length];
            float mapWidth = (648f - (MechMaps.All.Length - 1) * 12f) / MechMaps.All.Length;
            for (int i = 0; i < MechMaps.All.Length; i++)
            {
                lobby.mapButtons[i] = Choice($"Map_{MechMaps.All[i].name}", teams, topLeft,
                    new Vector2(80f + mapWidth * 0.5f + i * (mapWidth + 12f), -722f), new Vector2(mapWidth, 52f),
                    MechMaps.All[i].name.ToUpperInvariant(), 22f, Color.clear, lobby.idleColor);
            }

            // The picked map from above, in a frame on the right, where the hangar page has its triangle.
            Panel("MapPreviewFrame", teams, topRight, new Vector2(-260f, -724f), new Vector2(308f, 308f),
                new Color(0.55f, 0.8f, 1f, 0.9f));
            lobby.mapPreview = Panel("MapPreview", teams, topRight, new Vector2(-260f, -724f), new Vector2(300f, 300f), Color.white);
            lobby.mapPictures = new Sprite[MechMaps.All.Length];
            for (int i = 0; i < MechMaps.All.Length; i++)
                lobby.mapPictures[i] = MechIconBuilder.Load(MechMaps.All[i].picture);
            lobby.mapPreview.sprite = lobby.mapPictures[0];

            // How long the fight is: one button per length.
            TeamHeading("LengthLabel", "MATCH", -774f);
            lobby.lengthButtons = new Button[MechMatchLengths.All.Length];
            float lengthWidth = (648f - (MechMatchLengths.All.Length - 1) * 12f) / MechMatchLengths.All.Length;
            for (int i = 0; i < MechMatchLengths.All.Length; i++)
            {
                MechMatchLength length = MechMatchLengths.All[i];
                lobby.lengthButtons[i] = Choice($"Length_{length.name}", teams, topLeft,
                    new Vector2(80f + lengthWidth * 0.5f + i * (lengthWidth + 12f), -826f), new Vector2(lengthWidth, 52f),
                    $"{length.name.ToUpperInvariant()}  -  {length.scoreLimit}", 22f, Color.clear, lobby.idleColor);
            }

            // A raid runs on its own clock: this line stands where the lengths are.
            lobby.raidLength = Label("RaidLength", teams, topLeft, new Vector2(404f, -826f), new Vector2(648f, 52f),
                string.Empty, 22f, TextAlignmentOptions.Center);
            lobby.raidLength.fontStyle = FontStyles.Bold;
            lobby.raidLength.textWrappingMode = TextWrappingModes.NoWrap;
            lobby.raidLength.gameObject.SetActive(false);

            lobby.backButton = Choice("Back", teams, topLeft, new Vector2(196f, -922f), new Vector2(232f, 52f),
                "<  HANGAR", 22f, Color.clear, lobby.idleColor);
            Label("BackHint", teams, topLeft, new Vector2(426f, -922f), new Vector2(200f, 26f),
                "or press Esc", 18f, TextAlignmentOptions.Left).color = muted;

            BuildOnline(lobby, Page("Online"), backing, muted, teamBlue, teamRed, gold);
            // Last, so the question and the drawing cover everything else.
            lobby.fortuneTeller = BuildFortune(lobby, Page("Fortune"), backing, muted, gold);

            // The lobby opens in the hangar.
            teams.gameObject.SetActive(false);

            return lobby;
        }

        /// <summary>
        /// The online page. On the left, out of a room: the pilot's name, making a room and joining one by its
        /// code. In a room: its code and the two teams of three seats, with the host's choices under them. On
        /// the right, under the details, the map and the length; and the launch where the other pages go
        /// forward.
        /// </summary>
        static void BuildOnline(MechLobby lobby, Transform page, Color backing, Color muted, Color teamBlue, Color teamRed,
            Color gold)
        {
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var bottomRight = new Vector2(1f, 0f);
            var online = page.gameObject.AddComponent<MechOnlinePage>();
            lobby.online = online;
            online.lobby = lobby;
            online.teamA = teamBlue;
            online.teamB = teamRed;

            Panel("OnlineBacking", page, topLeft, new Vector2(400f, -510f), new Vector2(720f, 720f), backing);

            void Heading(Transform parent, string name, string text, float y, Color colour)
            {
                TMP_Text label = Label(name, parent, topLeft, new Vector2(380f, y), new Vector2(600f, 28f), text, 20f,
                    TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = colour;
            }

            Button Wide(Transform parent, string name, float y, string text, Color strip) => Choice(name, parent, topLeft,
                new Vector2(404f, y), new Vector2(648f, 56f), text, 22f, strip, lobby.idleColor);

            // ---- Out of a room ----
            var outside = Fill("Outside", page);
            online.outside = outside.gameObject;
            Heading(outside, "NameLabel", "PILOT NAME", -178f, muted);
            online.nameField = Field("Name", outside, topLeft, new Vector2(404f, -230f), new Vector2(648f, 56f),
                "Your name", MechNet.MaxNameLength, lobby.idleColor);
            Heading(outside, "CreateLabel", "MAKE A ROOM", -310f, muted);
            online.createButton = Wide(outside, "Create", -362f, "CREATE ROOM", gold);
            Heading(outside, "JoinLabel", "JOIN A ROOM", -442f, muted);
            online.codeField = Field("Code", outside, topLeft, new Vector2(290f, -494f), new Vector2(420f, 56f),
                "Room code", 12, lobby.idleColor);
            online.joinButton = Choice("Join", outside, topLeft, new Vector2(620f, -494f), new Vector2(216f, 56f),
                "JOIN", 22f, Color.clear, lobby.idleColor);
            online.status = Label("Status", outside, topLeft, new Vector2(404f, -640f), new Vector2(648f, 150f), "",
                20f, TextAlignmentOptions.TopLeft);
            online.status.color = muted;

            // ---- In a room ----
            var inside = Fill("Inside", page);
            online.inside = inside.gameObject;
            Heading(inside, "CodeLabel", "ROOM CODE", -178f, muted);
            online.code = Label("Code", inside, topLeft, new Vector2(404f, -226f), new Vector2(648f, 56f), "LOCAL", 44f,
                TextAlignmentOptions.Left);
            online.code.fontStyle = FontStyles.Bold;
            online.code.characterSpacing = 12f;
            online.codeHint = Label("CodeHint", inside, topLeft, new Vector2(404f, -270f), new Vector2(648f, 26f),
                "Send this code to your friends.", 18f, TextAlignmentOptions.Left);
            online.codeHint.color = muted;

            online.seats = new Button[MechRoom.SeatCount];
            Heading(inside, "TeamALabel", "TEAM A", -316f, teamBlue);
            Heading(inside, "TeamBLabel", "TEAM B", -548f, teamRed);
            for (int seat = 0; seat < MechRoom.SeatCount; seat++)
            {
                int team = MechRoom.TeamOf(seat), slot = MechRoom.SlotOf(seat);
                float y = (team == 0 ? -366f : -598f) - slot * 62f;
                online.seats[seat] = Choice($"Seat{seat + 1}", inside, topLeft, new Vector2(404f, y), new Vector2(648f, 52f),
                    "OPEN", 20f, team == 0 ? teamBlue : teamRed, lobby.idleColor);
            }

            online.sizeButtons = new Button[MechRoom.SeatsPerTeam];
            float width = (648f - 3f * 12f) / 4f;
            for (int i = 0; i < online.sizeButtons.Length; i++)
            {
                online.sizeButtons[i] = Choice($"Size{i + 1}", inside, topLeft,
                    new Vector2(80f + width * 0.5f + i * (width + 12f), -810f), new Vector2(width, 52f),
                    $"{i + 1}  VS  {i + 1}", 20f, Color.clear, lobby.idleColor);
            }

            online.botsButton = Choice("Bots", inside, topLeft, new Vector2(80f + width * 3.5f + 36f, -810f),
                new Vector2(width, 52f), "BOTS  -  ON", 20f, Color.clear, lobby.idleColor);

            // The map and the length, on the right under the details.
            void RightHeading(string name, string text, float y)
            {
                TMP_Text label = Label(name, inside, topRight, new Vector2(-260f, y), new Vector2(440f, 28f), text, 20f,
                    TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = muted;
            }

            RightHeading("MapLabel", "MAP", -580f);
            online.mapButtons = new Button[MechMaps.Online.Length];
            float mapWidth = (440f - (MechMaps.Online.Length - 1) * 12f) / MechMaps.Online.Length;
            for (int i = 0; i < MechMaps.Online.Length; i++)
            {
                online.mapButtons[i] = Choice($"Map_{MechMaps.Online[i].name}", inside, topRight,
                    new Vector2(-480f + mapWidth * 0.5f + i * (mapWidth + 12f), -628f), new Vector2(mapWidth, 52f),
                    MechMaps.Online[i].name.ToUpperInvariant(), 20f, Color.clear, lobby.idleColor);
            }

            RightHeading("LengthLabel", "MATCH", -690f);
            online.lengthButtons = new Button[MechMatchLengths.All.Length];
            float lengthWidth = (440f - (MechMatchLengths.All.Length - 1) * 12f) / MechMatchLengths.All.Length;
            for (int i = 0; i < MechMatchLengths.All.Length; i++)
            {
                MechMatchLength length = MechMatchLengths.All[i];
                online.lengthButtons[i] = Choice($"Length_{length.name}", inside, topRight,
                    new Vector2(-480f + lengthWidth * 0.5f + i * (lengthWidth + 12f), -738f), new Vector2(lengthWidth, 52f),
                    $"{length.name.ToUpperInvariant()}  -  {length.scoreLimit}", 16f, Color.clear, lobby.idleColor);
                // The narrow buttons share one size of text, not each the largest that fits.
                TMP_Text label = online.lengthButtons[i].GetComponentInChildren<TMP_Text>();
                label.enableAutoSizing = false;
                label.fontSize = 15f;
                label.characterSpacing = 0f;
            }

            online.mechButton = Choice("ChangeMech", inside, topLeft, new Vector2(466f, -922f), new Vector2(280f, 52f),
                "CHANGE MECH", 22f, Color.clear, lobby.idleColor);

            // ---- Both ----
            online.launchButton = Choice("Launch", page, bottomRight, new Vector2(-260f, 120f), new Vector2(440f, 96f),
                "LAUNCH", 44f, Color.clear, gold);
            online.launchButton.GetComponentInChildren<TMP_Text>().color = Color.black;
            ColorBlock colors = online.launchButton.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            online.launchButton.colors = colors;
            online.backButton = Choice("Back", page, topLeft, new Vector2(196f, -922f), new Vector2(232f, 52f),
                "<  MAIN MENU", 22f, Color.clear, lobby.idleColor);

            page.gameObject.SetActive(false);
        }

        const string FortuneFolder = "Assets/Mech/Textures/Fortune";

        /// <summary>
        /// One of the fortune pictures drawn by Art/Fortune/build_fortune_slips.py, imported as a sprite.
        /// </summary>
        internal static Sprite FortuneSprite(string name)
        {
            string path = $"{FortuneFolder}/{name}.png";
            if (!File.Exists(path))
                throw new FileNotFoundException(
                    $"{path} is missing. Run python3 Art/Fortune/build_fortune_slips.py to draw it.", path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>
        /// The fortune slips over the lobby. The question: whether to draw a slip before the battle, with an
        /// upper and a lower slip either side of it. The drawing: a dark stage with the bamboo cylinder, the stick
        /// that leaps out of it, the slip on its cord and the glow behind it, and what the slip does on the right.
        /// </summary>
        static MechFortuneTeller BuildFortune(MechLobby lobby, RectTransform page, Color backing, Color muted, Color gold)
        {
            var teller = page.gameObject.AddComponent<MechFortuneTeller>();
            teller.lobby = lobby;
            var centre = new Vector2(0.5f, 0.5f);
            Sprite upper = FortuneSprite("Fortune_Upper"), lower = FortuneSprite("Fortune_Lower");
            teller.upperSlip = upper;
            teller.lowerSlip = lower;

            // ---- The question ----
            RectTransform question = Fill("Question", page);
            teller.question = question.gameObject;
            Image shade = question.gameObject.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, 0.62f);
            shade.raycastTarget = true; // nothing behind it can be clicked

            Image box = Panel("Box", question, centre, new Vector2(0f, 10f), new Vector2(820f, 400f),
                new Color(0.05f, 0.06f, 0.09f, 0.94f));
            Panel("Edge", box.transform, new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(820f, 6f), gold);
            // An upper and a lower slip either side, as at a temple.
            Panel("UpperSlip", question, centre, new Vector2(-560f, 10f), new Vector2(150f, 400f), Color.white).sprite = upper;
            Panel("LowerSlip", question, centre, new Vector2(560f, 10f), new Vector2(150f, 400f), Color.white).sprite = lower;

            TMP_Text title = Label("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0f, -66f),
                new Vector2(760f, 50f), "DRAW A FORTUNE BEFORE THE BATTLE?", 36f, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            TMP_Text upperLine = Label("UpperLine", box.transform, new Vector2(0.5f, 1f), new Vector2(0f, -132f),
                new Vector2(760f, 34f), "Upper slip: base stats +10% for the battle", 24f, TextAlignmentOptions.Center);
            upperLine.color = MechFortunes.Colour(Fortune.Upper);
            TMP_Text lowerLine = Label("LowerLine", box.transform, new Vector2(0.5f, 1f), new Vector2(0f, -170f),
                new Vector2(760f, 34f), "Lower slip: base stats -10% for the battle", 24f, TextAlignmentOptions.Center);
            lowerLine.color = MechFortunes.Colour(Fortune.Lower);
            TMP_Text odds = Label("Odds", box.transform, new Vector2(0.5f, 1f), new Vector2(0f, -208f),
                new Vector2(760f, 28f), "Even odds. Armour, damage, speed and thrusters.", 19f, TextAlignmentOptions.Center);
            odds.color = muted;

            teller.drawButton = Choice("Draw", box.transform, new Vector2(0.5f, 0f), new Vector2(-180f, 104f),
                new Vector2(320f, 80f), "DRAW A SLIP", 30f, Color.clear, gold);
            teller.drawButton.GetComponentInChildren<TMP_Text>().color = Color.black;
            teller.withoutButton = Choice("Without", box.transform, new Vector2(0.5f, 0f), new Vector2(180f, 104f),
                new Vector2(320f, 80f), "LAUNCH WITHOUT", 26f, Color.clear, new Color(1f, 1f, 1f, 0.16f));
            teller.cancelButton = Choice("Cancel", box.transform, new Vector2(0f, 0f), new Vector2(84f, 34f),
                new Vector2(120f, 40f), "BACK", 18f, Color.clear, Color.clear);
            teller.cancelButton.GetComponentInChildren<TMP_Text>().color = muted;
            TMP_Text keys = Label("Keys", box.transform, new Vector2(0.5f, 0f), new Vector2(0f, 34f),
                new Vector2(460f, 26f), "Enter draws  -  Esc goes back", 18f, TextAlignmentOptions.Center);
            keys.color = muted;

            // ---- The drawing ----
            RectTransform stage = Fill("Drawing", page);
            teller.stage = stage.gameObject;
            teller.dim = stage.gameObject.AddComponent<Image>();
            teller.dim.color = new Color(0.02f, 0.015f, 0.01f, 0.95f);
            teller.dim.raycastTarget = true;
            teller.skipArea = stage.gameObject.AddComponent<Button>();
            teller.skipArea.transition = Selectable.Transition.None;
            teller.skipArea.navigation = new Navigation { mode = Navigation.Mode.None };

            var slipCentre = new Vector2(-170f, 0f);
            teller.glow = Panel("Glow", stage, centre, slipCentre + new Vector2(0f, 60f), new Vector2(860f, 860f), Color.clear);
            teller.glow.sprite = FortuneSprite("Fortune_Glow");

            // The stick sits behind the cylinder's front, at its mouth, until it leaps out.
            teller.stick = Panel("Stick", stage, centre, slipCentre + new Vector2(0f, 60f), new Vector2(36f, 378f),
                Color.white).rectTransform;
            teller.stick.GetComponent<Image>().sprite = FortuneSprite("Fortune_Stick");
            teller.cylinder = Panel("Cylinder", stage, centre, slipCentre + new Vector2(0f, -290f), new Vector2(380f, 659f),
                Color.white).rectTransform;
            teller.cylinder.GetComponent<Image>().sprite = FortuneSprite("Fortune_Cylinder");
            // It shakes about a point low in the tube, as it would in a hand.
            teller.cylinder.pivot = new Vector2(0.5f, 0.2f);

            // The slip hangs from the top of its cord.
            teller.slipPivot = Rect("SlipPivot", stage, centre, slipCentre + new Vector2(0f, 500f), Vector2.zero);
            teller.slip = Panel("Slip", teller.slipPivot, new Vector2(0.5f, 0.5f), new Vector2(0f, -390f),
                new Vector2(292.5f, 780f), Color.white);
            teller.slip.sprite = upper;

            var resultRect = Rect("Result", stage, centre, new Vector2(470f, 0f), new Vector2(620f, 520f));
            teller.result = resultRect.gameObject.AddComponent<CanvasGroup>();
            teller.resultTitle = Label("Title", resultRect, new Vector2(0.5f, 1f), new Vector2(0f, -60f),
                new Vector2(620f, 80f), string.Empty, 64f, TextAlignmentOptions.Left);
            teller.resultTitle.fontStyle = FontStyles.Bold;
            teller.resultEffect = Label("Effect", resultRect, new Vector2(0.5f, 1f), new Vector2(0f, -136f),
                new Vector2(620f, 56f), string.Empty, 42f, TextAlignmentOptions.Left);
            teller.resultEffect.fontStyle = FontStyles.Bold;
            teller.resultDetail = Label("Detail", resultRect, new Vector2(0.5f, 1f), new Vector2(0f, -214f),
                new Vector2(620f, 80f), string.Empty, 24f, TextAlignmentOptions.TopLeft);
            teller.resultDetail.color = new Color(1f, 1f, 1f, 0.85f);
            // The texts are set when the slip is drawn, in the pilot's language.
            foreach (TMP_Text text in new[] { teller.resultTitle, teller.resultEffect, teller.resultDetail })
                UnityEngine.Object.DestroyImmediate(text.GetComponent<MechLabel>());
            teller.launchButton = Choice("Launch", resultRect, new Vector2(0f, 0f), new Vector2(220f, 150f),
                new Vector2(440f, 96f), "LAUNCH", 44f, Color.clear, gold);
            teller.launchButton.GetComponentInChildren<TMP_Text>().color = Color.black;
            Label("LaunchHint", resultRect, new Vector2(0f, 0f), new Vector2(220f, 82f), new Vector2(440f, 26f),
                "or press Enter", 18f, TextAlignmentOptions.Center).color = muted;

            teller.skipHint = Label("SkipHint", stage, new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(600f, 28f),
                "Click or press Enter to skip", 18f, TextAlignmentOptions.Center);
            teller.skipHint.color = muted;

            // Its own speaker, so a button's click does not cut the rattle short.
            var speaker = page.gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0f;
            page.gameObject.AddComponent<MechVolume>().channel = VolumeChannel.Effects;
            teller.audioSource = speaker;
            teller.rattleSound = Sound("Fortune_Rattle");
            teller.stickSound = Sound("Fortune_Stick");
            teller.upperSound = Sound("Fortune_Upper");
            teller.lowerSound = Sound("Fortune_Lower");

            question.gameObject.SetActive(false);
            stage.gameObject.SetActive(false);
            return teller;
        }

        static RectTransform Fill(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>A box to type in, one line, with a grey hint while it is empty.</summary>
        static TMP_InputField Field(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            string hint, int limit, Color boxColor)
        {
            Image box = Panel(name, parent, anchor, position, size, boxColor);
            box.raycastTarget = true;
            var centre = new Vector2(0.5f, 0.5f);
            Vector2 inner = size - new Vector2(32f, 8f);
            RectTransform area = Rect("TextArea", box.transform, centre, Vector2.zero, inner);
            area.gameObject.AddComponent<RectMask2D>();

            TMP_Text placeholder = Label("Placeholder", area, centre, Vector2.zero, inner, hint, 22f,
                TextAlignmentOptions.Left);
            placeholder.color = new Color(1f, 1f, 1f, 0.35f);
            placeholder.textWrappingMode = TextWrappingModes.NoWrap;

            var text = Rect("Text", area, centre, Vector2.zero, inner).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = 24f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Left;
            text.color = Color.white;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = limit;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.targetGraphic = box;
            field.caretColor = Color.white;
            field.customCaretColor = true;
            field.selectionColor = new Color(0.45f, 0.75f, 1f, 0.5f);
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = field.colors;
            colors.highlightedColor = new Color(0.82f, 0.9f, 1f);
            colors.selectedColor = new Color(0.9f, 0.95f, 1f);
            field.colors = colors;
            return field;
        }

        /// <summary>
        /// A button: a box that takes clicks, a bold label, and a strip along its bottom edge in a colour that
        /// says what the choice is. A clear strip colour leaves the strip out of sight.
        /// </summary>
        internal static Button Choice(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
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
