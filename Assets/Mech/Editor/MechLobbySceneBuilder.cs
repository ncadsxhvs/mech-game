using System.IO;
using System.Linq;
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

            Stage stage = BuildHangar(playerPrefab);
            MechLobby lobby = BuildScreen(stage);
            lobby.turntable = stage.mech.transform;

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ---- The stage ----

        /// <summary>What the lobby's screen works with in the scene: the mech, the camera, the lights and the pedestal.</summary>
        internal sealed class Stage
        {
            public GameObject mech;
            public Camera camera;
            public Light key, fill;
            public Renderer top, rim;
        }

        /// <summary>
        /// The stage of the character page: the player's mech on a pedestal, lit from the front, with nothing
        /// around it. The painted backdrop of the picked character goes behind it, on the screen; the floor
        /// it stands on is not drawn.
        /// </summary>
        internal static Stage BuildHangar(GameObject playerPrefab)
        {
            var stage = new Stage();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = false;

            // The grade before the mech is placed: making its asset goes over the scene.
            VolumeProfile look = MechAtmosphere.Profile("Look_Lobby", MechAtmosphere.Showcase);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.04f, 0.07f);
            camera.fieldOfView = 26f;
            camera.farClipPlane = 100f;
            cameraObject.AddComponent<AudioListener>();
            // As the character page opens: the mech in the middle. MechShowcase moves it from here.
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 2.15f, 9.4f), Quaternion.Euler(6f, 180f, 0f));
            stage.camera = camera;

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

            // The key light from the front and above casts the mech's shadow on its pedestal.
            stage.key = Lamp("KeyLight", LightType.Directional, new Color(1f, 0.96f, 0.9f), 1.4f, Vector3.up * 5f,
                new Vector3(42f, 205f, 0f));
            stage.key.shadows = LightShadows.Soft;
            stage.key.shadowStrength = 0.7f;
            stage.fill = Lamp("FillLight", LightType.Point, new Color(0.3f, 0.6f, 1f), 10f, new Vector3(-2.6f, 2.2f, -2.4f),
                Vector3.zero);
            Lamp("RimLight_Warm", LightType.Point, new Color(1f, 0.55f, 0.25f), 6f, new Vector3(2.8f, 1f, -1.8f),
                Vector3.zero);

            Material deck = Materials.Create("Lobby_Deck", LitShader, new Color(0.07f, 0.08f, 0.11f));
            Material top = Materials.Create("Lobby_PedestalTop", LitShader, new Color(0.23f, 0.19f, 0.33f));
            Material rim = Materials.Create("Lobby_PedestalRim", LitShader, new Color(0.14f, 0.11f, 0.23f));

            // The floor is solid, the mech stands on it under its own controller, but only the pedestal is seen.
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Deck";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(40f, 1f, 40f);
            floor.GetComponent<Renderer>().sharedMaterial = deck;
            floor.GetComponent<Renderer>().enabled = false;

            // A round pedestal: a thin top the mech stands on, over a wider, darker rim.
            GameObject pedestal = Visual(PrimitiveType.Cylinder, "Pedestal", null, top);
            pedestal.transform.position = new Vector3(0f, -0.04f, 0f);
            pedestal.transform.localScale = new Vector3(2.2f, 0.08f, 2.2f);
            GameObject pedestalRim = Visual(PrimitiveType.Cylinder, "PedestalRim", null, rim);
            pedestalRim.transform.position = new Vector3(0f, -0.2f, 0f);
            pedestalRim.transform.localScale = new Vector3(2.4f, 0.12f, 2.4f);
            stage.top = pedestal.GetComponent<Renderer>();
            stage.rim = pedestalRim.GetComponent<Renderer>();

            // The real player mech, with its controls switched off: nothing is read from the devices here. It
            // stands turned a little to its right, so the camera sees it from the front and its left.
            GameObject mech = PlaceMech(playerPrefab, new Vector3(0f, 0.08f, 0f), 21.8f);
            var input = mech.GetComponent<MechInput>();
            input.readFromDevices = false;
            input.captureCursor = false;
            stage.mech = mech;
            MechAtmosphere.Attach(camera, look);
            return stage;
        }

        // ---- The screen ----

        static MechLobby BuildScreen(Stage stage)
        {
            GameObject mech = stage.mech;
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
            Color backing = MechTheme.Panel;
            Color muted = MechTheme.Muted;

            lobby.title = Label("Title", root, topLeft, new Vector2(340f, -66f), new Vector2(560f, 70f),
                "HANGAR", 56f, TextAlignmentOptions.Left);
            Titled(lobby.title);
            lobby.subtitle = Label("Subtitle", root, topLeft, new Vector2(400f, -112f), new Vector2(680f, 30f),
                "Build your mech, then pick the teams.", 20f, TextAlignmentOptions.Left);
            lobby.subtitle.color = muted;

            // The way back, top right on the loadout page: to the characters.
            Button ToCharacters(Transform page)
            {
                Button button = Choice("ToCharacters", page, topRight, new Vector2(-156f, -66f), new Vector2(232f, 52f),
                    "<  CHARACTERS", 22f, Color.clear);
                Label("ToCharactersHint", page, topRight, new Vector2(-356f, -66f), new Vector2(140f, 26f),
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

            // The character page's backdrop, behind the mech: on a screen of its own that the camera draws far
            // away, behind everything in the scene.
            RawImage backdrop = BuildBackdrop(stage.camera);

            Transform showcasePage = Page("Showcase");
            showcasePage.SetAsFirstSibling();
            Transform hangar = Page("Hangar");
            Transform teams = Page("Teams");
            lobby.showcasePage = showcasePage.gameObject;
            lobby.hangarPage = hangar.gameObject;
            lobby.teamsPage = teams.gameObject;
            lobby.loadoutBackButton = ToCharacters(hangar);
            BuildShowcase(lobby, showcasePage, stage, backdrop);

            // Everything on the loadout page sits this much higher than it did when the characters were on it.
            const float Up = 208f;
            // The backing runs from the top of the choices down past the special items, which follow the last
            // weapon slot.
            int slots = MechWeapons.SlotCount;
            float lastRow = -536f + Up - (slots - 1) * 56f;
            const float BackingTop = -150f;
            float backingBottom = lastRow - 256f;
            Panel("ChoicesBacking", hangar, topLeft, new Vector2(400f, (BackingTop + backingBottom) * 0.5f),
                new Vector2(720f, BackingTop - backingBottom), backing);

            void Section(string name, string text, float y)
            {
                TMP_Text label = Label(name, hangar, topLeft, new Vector2(380f, y), new Vector2(600f, 28f), text, 20f,
                    TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = muted;
            }

            // Skin: one button per paint job, underlined in its armour colour, in a row as wide as the weapon rows.
            Section("SkinLabel", "SKIN", -386f + Up);
            MechSkinEntry[] skins = lobby.skinner.skins;
            lobby.skinButtons = new Button[skins.Length];
            const float SkinRow = 648f, SkinGap = 12f;
            float skinWidth = (SkinRow - SkinGap * (skins.Length - 1)) / skins.Length;
            for (int i = 0; i < skins.Length; i++)
            {
                lobby.skinButtons[i] = Choice($"Skin_{skins[i].name}", hangar, topLeft,
                    new Vector2(80f + skinWidth * 0.5f + i * (skinWidth + SkinGap), -434f + Up), new Vector2(skinWidth, 52f),
                    skins[i].name.ToUpperInvariant(), 17f, skins[i].swatch);
            }

            // Weapons: one row per slot, with its number key, arrows to change the weapon and a name plate.
            Section("WeaponsLabel", "WEAPONS  -  CLICK A NAME TO HOLD IT", -490f + Up);
            lobby.slotPrevious = new Button[slots];
            lobby.slotNext = new Button[slots];
            lobby.slotPlates = new Button[slots];
            lobby.slotNames = new TMP_Text[slots];
            lobby.slotColours = new Image[slots];
            lobby.slotIcons = new Image[slots];
            for (int i = 0; i < slots; i++)
            {
                float y = -536f + Up - i * 56f;
                Label($"Slot{i + 1}_Key", hangar, topLeft, new Vector2(104f, y), new Vector2(48f, 48f),
                    (i + 1).ToString(), 26f, TextAlignmentOptions.Center).color = muted;
                lobby.slotPrevious[i] = Choice($"Slot{i + 1}_Previous", hangar, topLeft, new Vector2(168f, y),
                    new Vector2(56f, 48f), "<", 28f, Color.clear);
                lobby.slotPlates[i] = Choice($"Slot{i + 1}_Plate", hangar, topLeft, new Vector2(428f, y),
                    new Vector2(440f, 48f), "EMPTY", 24f, Color.white);
                lobby.slotNext[i] = Choice($"Slot{i + 1}_Next", hangar, topLeft, new Vector2(692f, y),
                    new Vector2(56f, 48f), ">", 28f, Color.clear);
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
            Section("SpecialLabel", "SPECIAL MOVE  -  COMES WITH THE CHARACTER", lastRow - 54f);
            lobby.specialButton = Choice("Special", hangar, topLeft, new Vector2(404f, lastRow - 102f), new Vector2(648f, 52f),
                SpecialMoves.Label(SpecialMoves.Of(lobby.body.startingBody, MechType.Shooter)), 21f,
                MechTheme.Gold);
            lobby.specialName = lobby.specialButton.GetComponentInChildren<TMP_Text>();

            // Special item: only one kind is carried, so picking one puts the other back.
            Section("ItemLabel", "SPECIAL ITEM  -  CARRY ONE", lastRow - 158f);
            ItemSlot[] items = lobby.items.arsenal;
            lobby.itemButtons = new Button[items.Length];
            float itemWidth = (648f - (items.Length - 1) * 12f) / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                lobby.itemButtons[i] = Choice($"Item_{items[i].name}", hangar, topLeft,
                    new Vector2(80f + itemWidth * 0.5f + i * (itemWidth + 12f), lastRow - 206f), new Vector2(itemWidth, 52f),
                    items[i].name.ToUpperInvariant(), 19f, items[i].color);
            }

            // Details of whatever was picked last, on the loadout and teams pages.
            RectTransform details = Page("Details");
            lobby.detailsGroup = details.gameObject;
            Panel("DetailsBacking", details, topRight, new Vector2(-260f, -330f), new Vector2(440f, 420f), backing);
            lobby.detailTitle = Label("DetailsTitle", details, topRight, new Vector2(-260f, -156f), new Vector2(400f, 40f),
                string.Empty, 28f, TextAlignmentOptions.Left);
            Titled(lobby.detailTitle);
            lobby.detailTitle.enableAutoSizing = true;
            lobby.detailTitle.fontSizeMin = 18f;
            lobby.detailTitle.fontSizeMax = 28f;
            lobby.detailTitle.textWrappingMode = TextWrappingModes.NoWrap;
            lobby.detailBody = Label("DetailsBody", details, topRight, new Vector2(-260f, -356f), new Vector2(400f, 340f),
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
            Color gold = MechTheme.Gold;
            Button Forward(string name, Transform page, string text)
            {
                Button button = Choice(name, page, bottomRight, new Vector2(-260f, 120f), new Vector2(440f, 96f),
                    text, 44f, Color.clear, true);
                Label(name + "Hint", page, bottomRight, new Vector2(-260f, 52f), new Vector2(440f, 26f),
                    "or press Enter", 18f, TextAlignmentOptions.Center).color = muted;
                return button;
            }

            lobby.teamsButton = Forward("ToTeams", hangar, "TEAMS  >");
            lobby.launchButton = Forward("Launch", teams, "LAUNCH");

            // The teams page: five seats a side. The pilot's own seat is taken, the others take a bot each.
            var teamBlue = new Color(0.45f, 0.75f, 1f);
            var teamRed = new Color(1f, 0.4f, 0.35f);
            Panel("TeamsBacking", teams, topLeft, new Vector2(400f, -510f), new Vector2(720f, 720f), backing);

            TMP_Text TeamHeading(string name, string text, float y)
            {
                TMP_Text label = Label(name, teams, topLeft, new Vector2(380f, y), new Vector2(600f, 28f), text, 20f,
                    TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = muted;
                return label;
            }

            Button Seat(string name, float y, Color strip) => Choice(name, teams, topLeft, new Vector2(404f, y),
                new Vector2(648f, 56f), "EMPTY  -  CLICK TO ADD A BOT", 22f, strip);

            // Five seats a side, on every map. The lobby lays them out; the pilot sits in the first blue one when
            // alone, and it cannot be clicked.
            lobby.blueHeading = TeamHeading("BlueLabel", "BLUE TEAM  -  YOUR SIDE", -178f);
            lobby.redHeading = TeamHeading("RedLabel", "RED TEAM  -  THE ENEMY", -424f);
            lobby.seats = new Button[MechRoom.SeatCount];
            for (int seat = 0; seat < MechRoom.SeatCount; seat++)
            {
                int team = MechRoom.TeamOf(seat), slot = MechRoom.SlotOf(seat);
                lobby.seats[seat] = Seat($"{(team == 0 ? "Blue" : "Red")}Seat{slot + 1}",
                    (team == 0 ? -230f : -476f) - slot * 64f, team == 0 ? teamBlue : teamRed);
                // A seat that cannot be clicked keeps its colours: the pilot's own, or a raid's bots.
                ColorBlock colors = lobby.seats[seat].colors;
                colors.disabledColor = Color.white;
                lobby.seats[seat].colors = colors;
            }

            // Where the fight is: one button per map.
            TeamHeading("MapLabel", "MAP", -670f);
            lobby.mapButtons = new Button[MechMaps.All.Length];
            float mapWidth = (648f - (MechMaps.All.Length - 1) * 12f) / MechMaps.All.Length;
            for (int i = 0; i < MechMaps.All.Length; i++)
            {
                lobby.mapButtons[i] = Choice($"Map_{MechMaps.All[i].name}", teams, topLeft,
                    new Vector2(80f + mapWidth * 0.5f + i * (mapWidth + 12f), -722f), new Vector2(mapWidth, 52f),
                    MechMaps.All[i].name.ToUpperInvariant(), 22f, Color.clear);
            }

            // The map names share one size, the largest at which the longest still fits, so the row reads evenly
            // instead of each name shrinking to its own size.
            TMP_Text[] mapLabels = lobby.mapButtons.Select(button => button.GetComponentInChildren<TMP_Text>()).ToArray();
            float mapLabelSize = 22f;
            bool Overflows(TMP_Text label)
            {
                label.enableAutoSizing = false;
                label.fontSize = mapLabelSize;
                return label.GetPreferredValues(label.text).x > label.rectTransform.rect.width;
            }

            while (mapLabelSize > 12f && mapLabels.Any(Overflows)) mapLabelSize -= 0.5f;
            foreach (TMP_Text label in mapLabels) label.fontSize = mapLabelSize;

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
                    $"{length.name.ToUpperInvariant()}  -  {length.scoreLimit}", 22f, Color.clear);
            }

            // A raid runs on its own clock: this line stands where the lengths are.
            lobby.raidLength = Label("RaidLength", teams, topLeft, new Vector2(404f, -826f), new Vector2(648f, 52f),
                string.Empty, 22f, TextAlignmentOptions.Center);
            lobby.raidLength.fontStyle = FontStyles.Bold;
            lobby.raidLength.textWrappingMode = TextWrappingModes.NoWrap;
            lobby.raidLength.gameObject.SetActive(false);

            // Back sits top right as on the loadout page, one step back.
            lobby.backButton = Choice("Back", teams, topRight, new Vector2(-156f, -66f), new Vector2(232f, 52f),
                "<  CHARACTERS", 22f, Color.clear);
            Label("BackHint", teams, topRight, new Vector2(-356f, -66f), new Vector2(140f, 26f),
                "or press Esc", 18f, TextAlignmentOptions.Right).color = muted;

            BuildOnline(lobby, teams, backing, muted, gold);
            // Last, so the question and the drawing cover everything else.
            lobby.fortuneTeller = BuildFortune(lobby, Page("Fortune"), backing, muted, gold);

            // The lobby opens in the hangar.
            teams.gameObject.SetActive(false);

            return lobby;
        }

        /// <summary>
        /// The teams page's way online, above the mech, between the page's title and the details: out of a
        /// room the pilot's name, making a room and joining one by its code; in a room its code, the move to the
        /// other team and the way out.
        /// </summary>
        static void BuildOnline(MechLobby lobby, Transform teams, Color backing, Color muted, Color gold)
        {
            var topLeft = new Vector2(0f, 1f);
            var bar = new GameObject("Online", typeof(RectTransform));
            bar.transform.SetParent(teams, false);
            var rect = (RectTransform)bar.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var online = bar.AddComponent<MechOnlineBar>();
            lobby.online = online;
            online.lobby = lobby;

            // Between the page's title and the details panel, over the mech's head.
            const float Left = 780f, Width = 620f;
            Panel("OnlineBacking", bar.transform, topLeft, new Vector2(Left + Width * 0.5f, -86f),
                new Vector2(Width + 40f, 132f), backing);

            void Heading(Transform parent, string name, string text)
            {
                TMP_Text label = Label(name, parent, topLeft, new Vector2(Left + Width * 0.5f, -40f),
                    new Vector2(Width, 28f), text, 20f, TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.Bold;
                label.color = muted;
            }

            // A row of boxes and buttons from the left, each the given width, 12 apart.
            float x = Left;
            Vector2 Next(float width)
            {
                var centre = new Vector2(x + width * 0.5f, -90f);
                x += width + 12f;
                return centre;
            }

            // ---- Out of a room ----
            var outside = Fill("Outside", bar.transform);
            online.outside = outside.gameObject;
            Heading(outside, "Heading", "PLAY WITH FRIENDS");
            online.nameField = Field("Name", outside, topLeft, Next(180f), new Vector2(180f, 52f), "Your name",
                MechNet.MaxNameLength);
            online.createButton = Choice("Create", outside, topLeft, Next(170f), new Vector2(170f, 52f), "MAKE ROOM",
                20f, Color.clear);
            online.codeField = Field("Code", outside, topLeft, Next(150f), new Vector2(150f, 52f), "Room code", 12);
            online.joinButton = Choice("Join", outside, topLeft, Next(84f), new Vector2(84f, 52f), "JOIN", 20f,
                Color.clear);

            // ---- In a room ----
            var inside = Fill("Inside", bar.transform);
            online.inside = inside.gameObject;
            Heading(inside, "Heading", "ROOM CODE");
            online.code = Label("Code", inside, topLeft, new Vector2(Left + 140f, -90f), new Vector2(280f, 52f), "LOCAL",
                38f, TextAlignmentOptions.Left);
            online.code.fontStyle = FontStyles.Bold;
            online.code.characterSpacing = 10f;
            online.code.textWrappingMode = TextWrappingModes.NoWrap;
            online.switchButton = Choice("SwitchSide", inside, topLeft, new Vector2(Left + Width - 170f - 12f - 85f, -90f),
                new Vector2(170f, 52f), "SWITCH SIDE", 20f, Color.clear);
            online.leaveButton = Choice("Leave", inside, topLeft, new Vector2(Left + Width - 85f, -90f),
                new Vector2(170f, 52f), "LEAVE ROOM", 20f, Color.clear);

            // ---- Both ----
            online.status = Label("Status", bar.transform, topLeft, new Vector2(Left + Width * 0.5f, -134f),
                new Vector2(Width, 24f), string.Empty, 17f, TextAlignmentOptions.Left);
            online.status.color = muted;
            online.status.textWrappingMode = TextWrappingModes.NoWrap;
            online.status.enableAutoSizing = true;
            online.status.fontSizeMin = 12f;
            online.status.fontSizeMax = 17f;
            inside.gameObject.SetActive(false);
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
                MechTheme.Sheet);
            Panel("Edge", box.transform, new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(820f, 6f), gold);
            // An upper and a lower slip either side, as at a temple.
            Panel("UpperSlip", question, centre, new Vector2(-560f, 10f), new Vector2(150f, 400f), Color.white).sprite = upper;
            Panel("LowerSlip", question, centre, new Vector2(560f, 10f), new Vector2(150f, 400f), Color.white).sprite = lower;

            TMP_Text title = Label("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0f, -66f),
                new Vector2(760f, 50f), "DRAW A FORTUNE BEFORE THE BATTLE?", 36f, TextAlignmentOptions.Center);
            Titled(title);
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
                new Vector2(320f, 80f), "DRAW A SLIP", 30f, Color.clear, true);
            teller.withoutButton = Choice("Without", box.transform, new Vector2(0.5f, 0f), new Vector2(180f, 104f),
                new Vector2(320f, 80f), "LAUNCH WITHOUT", 26f, Color.clear);
            teller.cancelButton = Choice("Cancel", box.transform, new Vector2(0f, 0f), new Vector2(84f, 34f),
                new Vector2(120f, 40f), "BACK", 18f, Color.clear);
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
            Titled(teller.resultTitle);
            teller.resultEffect = Label("Effect", resultRect, new Vector2(0.5f, 1f), new Vector2(0f, -136f),
                new Vector2(620f, 56f), string.Empty, 42f, TextAlignmentOptions.Left);
            teller.resultEffect.fontStyle = FontStyles.Bold;
            teller.resultDetail = Label("Detail", resultRect, new Vector2(0.5f, 1f), new Vector2(0f, -214f),
                new Vector2(620f, 80f), string.Empty, 24f, TextAlignmentOptions.TopLeft);
            teller.resultDetail.color = MechTheme.Ink;
            // The texts are set when the slip is drawn, in the pilot's language.
            foreach (TMP_Text text in new[] { teller.resultTitle, teller.resultEffect, teller.resultDetail })
                UnityEngine.Object.DestroyImmediate(text.GetComponent<MechLabel>());
            teller.launchButton = Choice("Launch", resultRect, new Vector2(0f, 0f), new Vector2(220f, 150f),
                new Vector2(440f, 96f), "LAUNCH", 44f, Color.clear, true);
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
            string hint, int limit)
        {
            // Framed like a button that is not picked, so it reads as something to fill in.
            Image box = Outline(Panel(name, parent, anchor, position, size, MechTheme.Ink));
            box.raycastTarget = true;
            var centre = new Vector2(0.5f, 0.5f);
            float edge = MechTheme.Frame * 2f;
            Panel("Pane", box.transform, centre, Vector2.zero, size - new Vector2(edge, edge), MechTheme.Pane);
            Vector2 inner = size - new Vector2(32f, 8f);
            RectTransform area = Rect("TextArea", box.transform, centre, Vector2.zero, inner);
            area.gameObject.AddComponent<RectMask2D>();

            TMP_Text placeholder = Label("Placeholder", area, centre, Vector2.zero, inner, hint, 22f,
                TextAlignmentOptions.Left);
            placeholder.color = MechTheme.Muted;
            placeholder.textWrappingMode = TextWrappingModes.NoWrap;

            var text = Rect("Text", area, centre, Vector2.zero, inner).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = 24f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Left;
            text.color = MechTheme.Ink;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = limit;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.targetGraphic = box;
            field.caretColor = MechTheme.Gold;
            field.customCaretColor = true;
            field.selectionColor = new Color(MechTheme.Gold.r, MechTheme.Gold.g, MechTheme.Gold.b, 0.4f);
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.transition = Selectable.Transition.None;
            return field;
        }

        // ---- The character page ----

        const string BackdropFolder = "Assets/Mech/Textures/Showcase";

        /// <summary>
        /// A screen of its own for the painted backdrop, drawn by the camera at the far end of the stage, so the
        /// mech stands in front of it and the lobby's controls over both.
        /// </summary>
        static RawImage BuildBackdrop(Camera camera)
        {
            var canvasObject = new GameObject("Backdrop", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 60f;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var picture = (RectTransform)new GameObject("Picture", typeof(RectTransform)).transform;
            picture.SetParent(canvasObject.transform, false);
            picture.anchorMin = Vector2.zero;
            picture.anchorMax = Vector2.one;
            picture.offsetMin = picture.offsetMax = Vector2.zero;
            var image = picture.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            // Kept at the painting's shape on a screen of another shape, cut at the sides or the top.
            picture.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            picture.GetComponent<AspectRatioFitter>().aspectRatio = 16f / 9f;
            return image;
        }

        static Texture BackdropOf(string bodyId)
        {
            string name = bodyId.StartsWith("body.") ? bodyId.Substring(5) : bodyId;
            string path = $"{BackdropFolder}/Backdrop_{name}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) Debug.LogError($"No backdrop for {bodyId} at {path}. Run Art/Showcase/build_backdrops.py.");
            return texture;
        }

        /// <summary>
        /// The character page, laid out on a 1920 x 1080 screen as the style sheet it copies is: the name, kind,
        /// story and three notes at the top left, three views, the colours and the buttons down the right, and
        /// every character as a picture in a row along the bottom. MechShowcase fills it in and colours it.
        /// </summary>
        static void BuildShowcase(MechLobby lobby, Transform page, Stage stage, RawImage backdrop)
        {
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var bottomCentre = new Vector2(0.5f, 0f);
            var centre = new Vector2(0.5f, 0.5f);

            MechShowcase showcase = lobby.gameObject.AddComponent<MechShowcase>();
            showcase.lobby = lobby;
            lobby.showcase = showcase;
            showcase.backdrop = backdrop;
            showcase.view = stage.camera;
            showcase.keyLight = stage.key;
            showcase.fillLight = stage.fill;
            showcase.pedestalTops = new[] { stage.top };
            showcase.pedestalRims = new[] { stage.rim };
            showcase.plainMaterial = Materials.Create("Lobby_Plain", LitShader, new Color(0.85f, 0.84f, 0.88f));
            MechBodyEntry[] bodies = lobby.body.bodies;
            showcase.backdrops = new Texture[bodies.Length];
            for (int i = 0; i < bodies.Length; i++) showcase.backdrops[i] = BackdropOf(bodies[i].id);

            // The empty screen turns the mech when dragged. It lies under everything else on the page.
            Image drag = Panel("TurnArea", page, centre, Vector2.zero, Vector2.zero, Color.clear);
            drag.rectTransform.anchorMin = Vector2.zero;
            drag.rectTransform.anchorMax = Vector2.one;
            drag.raycastTarget = true;
            drag.gameObject.AddComponent<MechTurnDrag>().showcase = showcase;

            // ---- Words, top left: 3vw from the left, 26 px down, 300 px wide ----
            var words = (RectTransform)new GameObject("Words", typeof(RectTransform)).transform;
            words.SetParent(page, false);
            words.anchorMin = words.anchorMax = topLeft;
            words.pivot = topLeft;
            words.anchoredPosition = new Vector2(57.6f, -26f);
            words.sizeDelta = new Vector2(300f, 600f);
            var stack = words.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.childControlWidth = false;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = false;
            stack.childForceExpandHeight = false;
            stack.spacing = 0f;
            words.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_Text Line(string name, float width, float size, bool bold, float spacing)
            {
                TMP_Text line = Label(name, words, topLeft, Vector2.zero, new Vector2(width, 20f), string.Empty, size,
                    TextAlignmentOptions.TopLeft);
                line.rectTransform.pivot = topLeft;
                line.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
                line.lineSpacing = spacing;
                return line;
            }

            void Gap(float height)
            {
                var gap = new GameObject("Gap", typeof(RectTransform));
                gap.transform.SetParent(words, false);
                gap.AddComponent<LayoutElement>().minHeight = height;
            }

            // The name in the heavy serif, as big as 96 px; a long one is set smaller to stay on one line.
            showcase.nameLabel = Line("Name", 620f, 96f, false, 0f);
            showcase.nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            showcase.nameLabel.enableAutoSizing = true;
            showcase.nameLabel.fontSizeMin = 48f;
            showcase.nameLabel.fontSizeMax = 96f;
            Gap(6f);
            showcase.kindLabel = Line("Kind", 600f, 20f, true, 0f);
            showcase.kindLabel.textWrappingMode = TextWrappingModes.NoWrap;
            Gap(14f);
            // 16 px at a line height of 1.6, as the sheet sets its text.
            showcase.descriptionLabel = Line("Story", 300f, 16f, false, 40f);
            Gap(14f);
            const int Notes = 3;
            showcase.termLabels = new TMP_Text[Notes];
            showcase.termTexts = new TMP_Text[Notes];
            for (int i = 0; i < Notes; i++)
            {
                if (i > 0) Gap(10f);
                showcase.termLabels[i] = Line($"Term{i + 1}", 300f, 15f, true, 0f);
                showcase.termTexts[i] = Line($"Note{i + 1}", 300f, 15f, false, 34f);
            }

            // ---- Down the right: 2.4vw from the right edge, 240 px wide ----
            const float SideWidth = 240f, SideX = -46f - SideWidth * 0.5f;
            const float Figure = 190f, FigureGap = 6f;
            showcase.views = new RawImage[3];
            showcase.viewCaptions = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform figure = Rect($"View{i + 1}", page, topRight,
                    new Vector2(SideX, -26f - Figure * 0.5f - i * (Figure + FigureGap)), new Vector2(SideWidth, Figure));
                var picture = Rect("Picture", figure, centre, Vector2.zero, new Vector2(Figure, Figure)).gameObject
                    .AddComponent<RawImage>();
                picture.raycastTarget = false;
                showcase.views[i] = picture;
                TMP_Text caption = Label("Caption", figure, new Vector2(0f, 0f), new Vector2(60f, 4f + 11f),
                    new Vector2(120f, 22f), string.Empty, 14f, TextAlignmentOptions.BottomLeft);
                caption.textWrappingMode = TextWrappingModes.NoWrap;
                showcase.viewCaptions[i] = caption;
            }

            float below = 26f + 3f * Figure + 2f * FigureGap;
            const int Swatches = 6;
            showcase.palette = new Image[Swatches];
            for (int i = 0; i < Swatches; i++)
            {
                float width = SideWidth / Swatches;
                showcase.palette[i] = Panel($"Swatch{i + 1}", page, topRight,
                    new Vector2(SideX - SideWidth * 0.5f + width * (i + 0.5f), -below - 12f - 11f), new Vector2(width, 22f),
                    Color.white);
            }

            const float ButtonHeight = 44f, ButtonGap = 8f, HalfWidth = (SideWidth - ButtonGap) * 0.5f;
            float rowTop = below + 12f + 22f + 10f;
            float Row(int row) => -rowTop - ButtonHeight * 0.5f - row * (ButtonHeight + ButtonGap);
            float left = SideX - (HalfWidth + ButtonGap) * 0.5f, right = SideX + (HalfWidth + ButtonGap) * 0.5f;
            showcase.strikeButton = SheetButton("Strike", page, topRight, new Vector2(left, Row(0)), new Vector2(HalfWidth, ButtonHeight));
            showcase.plainButton = SheetButton("Plain", page, topRight, new Vector2(right, Row(0)), new Vector2(HalfWidth, ButtonHeight));
            showcase.loadoutButton = SheetButton("Loadout", page, topRight, new Vector2(left, Row(1)), new Vector2(HalfWidth, ButtonHeight));
            showcase.teamsButton = SheetButton("Teams", page, topRight, new Vector2(right, Row(1)), new Vector2(HalfWidth, ButtonHeight));
            showcase.teamsButton.main = true;
            showcase.menuButton = SheetButton("ToMenu", page, topRight, new Vector2(SideX, Row(2)), new Vector2(SideWidth, ButtonHeight));
            showcase.menuButton.label.text = "<  MAIN MENU";
            lobby.menuButton = showcase.menuButton.Button;

            // ---- Every character along the bottom: 122 px pictures, 8 px apart, 14 px off the bottom ----
            const float Tile = 122f, TileGap = 8f, Border = 2f;
            lobby.bodyButtons = new Button[bodies.Length];
            showcase.portraitBackdrops = new RawImage[bodies.Length];
            showcase.portraits = new RawImage[bodies.Length];
            showcase.portraitStrips = new Image[bodies.Length];
            showcase.portraitNames = new TMP_Text[bodies.Length];
            showcase.portraitFrames = new GameObject[bodies.Length];
            float firstX = -(bodies.Length - 1) * (Tile + TileGap) * 0.5f;
            // The middle of the painting, cut square, behind each picture.
            const float Square = 1080f / 1920f;
            var squareCut = new Rect((1f - Square) * 0.5f, 0f, Square, 1f);
            for (int i = 0; i < bodies.Length; i++)
            {
                Image tile = Panel($"Body_{bodies[i].name}", page, bottomCentre,
                    new Vector2(firstX + i * (Tile + TileGap), 14f + Tile * 0.5f), new Vector2(Tile, Tile),
                    new Color(0f, 0f, 0f, 0.6f));
                tile.raycastTarget = true;
                var button = tile.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                lobby.bodyButtons[i] = button;

                RawImage Fill(string name)
                {
                    var rect = Rect(name, tile.transform, centre, Vector2.zero, Vector2.zero);
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = new Vector2(Border, Border);
                    rect.offsetMax = new Vector2(-Border, -Border);
                    var image = rect.gameObject.AddComponent<RawImage>();
                    image.raycastTarget = false;
                    return image;
                }

                showcase.portraitBackdrops[i] = Fill("Backdrop");
                showcase.portraitBackdrops[i].texture = showcase.backdrops[i];
                showcase.portraitBackdrops[i].uvRect = squareCut;
                showcase.portraits[i] = Fill("Portrait");

                Image strip = Panel("Strip", tile.transform, new Vector2(0.5f, 0f), new Vector2(0f, Border + 12.5f),
                    new Vector2(Tile - Border * 2f, 25f), new Color(0f, 0f, 0f, 0.8f));
                showcase.portraitStrips[i] = strip;
                TMP_Text name = Label("Name", strip.transform, centre, Vector2.zero, new Vector2(Tile - 10f, 22f),
                    string.Empty, 14f, TextAlignmentOptions.Center);
                name.fontStyle = FontStyles.Bold;
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.enableAutoSizing = true;
                name.fontSizeMin = 10f;
                name.fontSizeMax = 14f;
                showcase.portraitNames[i] = name;

                // A frame in the page's accent around the picked one.
                RectTransform frame = Rect("Frame", tile.transform, centre, Vector2.zero, new Vector2(Tile, Tile));
                Panel("Top", frame, new Vector2(0.5f, 1f), new Vector2(0f, -Border * 0.5f), new Vector2(Tile, Border), Color.white);
                Panel("Bottom", frame, new Vector2(0.5f, 0f), new Vector2(0f, Border * 0.5f), new Vector2(Tile, Border), Color.white);
                Panel("Left", frame, new Vector2(0f, 0.5f), new Vector2(Border * 0.5f, 0f), new Vector2(Border, Tile), Color.white);
                Panel("Right", frame, new Vector2(1f, 0.5f), new Vector2(-Border * 0.5f, 0f), new Vector2(Border, Tile), Color.white);
                showcase.portraitFrames[i] = frame.gameObject;
                frame.gameObject.SetActive(false);
            }
        }

        /// <summary>A button of the character page, in the page's colours: its label in bold 15 px.</summary>
        static MechButton SheetButton(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            Button button = Choice(name, parent, anchor, position, size, string.Empty, 15f, Color.clear);
            TMP_Text label = button.GetComponent<MechButton>().label;
            label.fontSizeMin = 11f;
            return button.GetComponent<MechButton>();
        }

        const string FramePath = "Assets/Mech/Textures/UI_Frame.png";
        static Sprite s_Frame;

        /// <summary>
        /// A hollow square with a 2 px edge, sliced so it stretches to any size and keeps its edge: the frame of a
        /// button, drawn round its see-through pane rather than under it. Made once, kept in the project.
        /// </summary>
        internal static Sprite FrameSprite()
        {
            if (s_Frame != null) return s_Frame;
            const int Size = 8;
            const int Edge = (int)MechTheme.Frame;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool edge = x < Edge || y < Edge || x >= Size - Edge || y >= Size - Edge;
                texture.SetPixel(x, y, edge ? Color.white : Color.clear);
            }
            System.IO.File.WriteAllBytes(FramePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(FramePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(FramePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = new Vector4(Edge, Edge, Edge, Edge);
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            s_Frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
            return s_Frame;
        }

        /// <summary>A frame round its parent's edge: the outline of a button or a text field.</summary>
        static Image Outline(Image box)
        {
            box.sprite = FrameSprite();
            box.type = Image.Type.Sliced;
            box.fillCenter = false;
            return box;
        }

        /// <summary>
        /// A button in the game's one look (see <see cref="MechButton"/>): a frame around a dark pane, its label in
        /// bold. A strip of colour along the bottom tells a weapon, skin or seat apart; main makes it the gold way
        /// forward.
        /// </summary>
        internal static Button Choice(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            string text, float fontSize, Color strip, bool main = false)
        {
            Image frame = Outline(Panel(name, parent, anchor, position, size, MechTheme.Ink));
            frame.raycastTarget = true;
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            // The button paints itself; Unity's tint would fight it.
            button.transition = Selectable.Transition.None;
            // Keyboard focus would leave a choice looking pressed after a click.
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            float edge = MechTheme.Frame * 2f;
            Image pane = Panel("Pane", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(edge, edge),
                MechTheme.Pane);
            TMP_Text label = Label("Label", frame.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, strip.a > 0f ? 2f : 0f),
                size - new Vector2(16f, 8f), text, fontSize, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = fontSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            Image colour = Panel("Colour", frame.transform, new Vector2(0.5f, 0f), new Vector2(0f, edge + 2f),
                new Vector2(size.x - 16f, 4f), strip);
            colour.enabled = strip.a > 0f;

            var styled = frame.gameObject.AddComponent<MechButton>();
            styled.frame = frame;
            styled.pane = pane;
            styled.label = label;
            styled.main = main;
            return button;
        }
    }
}
