using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static Mech.EditorTools.MechPrototypeSceneBuilder;
using static Mech.EditorTools.MechLobbySceneBuilder;

namespace Mech.EditorTools
{
    /// <summary>
    /// Builds what the main screen shows: a hangar bay behind a pair of doors, with the pilot's mech on a lift
    /// in the middle of it, and the screen's controls around the mech. Along the top are the store and its
    /// kin, along the bottom the hangar's own pages, on the left the mech's card, the daily missions and the
    /// button that starts a game.
    /// <para>
    /// The bay is one object, "Bay", with nothing in it the game logic depends on beyond what
    /// <see cref="MechHangarIntro"/> moves, so another bay can be put in its place as a hangar skin.
    /// </para>
    /// </summary>
    public static class MechHomeBuilder
    {
        const string Lit = "Universal Render Pipeline/Lit";
        const string Unlit = "Universal Render Pipeline/Unlit";

        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 TopCentre = new Vector2(0.5f, 1f);
        static readonly Vector2 TopRight = new Vector2(1f, 1f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        static readonly Vector2 BottomCentre = new Vector2(0.5f, 0f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);

        static readonly Color Idle = new Color(1f, 1f, 1f, 0.1f);
        static readonly Color Muted = new Color(1f, 1f, 1f, 0.6f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
        static readonly Color Plate = new Color(0.02f, 0.025f, 0.045f, 0.82f);
        static readonly Color Dark = new Color(0.03f, 0.035f, 0.055f);

        /// <summary>What the screen needs of the bay.</summary>
        public sealed class Bay
        {
            public GameObject mech;
            public MechHangarIntro intro;
        }

        // ---- The bay ----

        static GameObject Box(string name, Transform parent, Material material, Vector3 position, Vector3 size)
        {
            GameObject box = Visual(PrimitiveType.Cube, name, parent, material);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            return box;
        }

        static Transform Group(string name, Transform parent, Vector3 position)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            return group;
        }

        static Light Lamp(string name, Transform parent, LightType type, Color color, float intensity, Vector3 position,
            Vector3 euler, float range = 12f)
        {
            var lampObject = new GameObject(name);
            lampObject.transform.SetParent(parent, false);
            lampObject.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
            var lamp = lampObject.AddComponent<Light>();
            lamp.type = type;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.range = range;
            lamp.shadows = LightShadows.None;
            return lamp;
        }

        /// <summary>
        /// The bay, seen from in front of its doors. The camera looks down the -z axis, so the right of the
        /// screen is the world's -x.
        /// </summary>
        public static Bay BuildBay(GameObject playerPrefab)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.29f, 0.37f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Dark;
            RenderSettings.fogStartDistance = 9f;
            RenderSettings.fogEndDistance = 24f;

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Dark;
            camera.fieldOfView = 34f;
            MechAtmosphere.Apply(camera, "Look_Hangar", MechAtmosphere.Hangar);
            cameraObject.AddComponent<AudioListener>();
            // Level with the middle of the mech, which stands in the middle of the picture.
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 1.2f, 6.4f), Quaternion.Euler(2f, 180f, 0f));

            Material deck = Materials.Create("Home_Deck", Lit, new Color(0.085f, 0.095f, 0.12f));
            Material wall = Materials.Create("Home_Wall", Lit, new Color(0.12f, 0.135f, 0.17f));
            Material steel = Materials.Create("Home_Steel", Lit, new Color(0.3f, 0.33f, 0.4f));
            Material frame = Materials.Create("Home_Frame", Lit, new Color(0.55f, 0.42f, 0.12f));
            Material door = Materials.Create("Home_Door", Lit, new Color(0.16f, 0.18f, 0.23f));
            Material hazard = Materials.Create("Home_Hazard", Unlit, new Color(0.95f, 0.72f, 0.1f));
            Material glow = Materials.Create("Home_Glow", Unlit, new Color(0.35f, 0.75f, 1f));
            Material lampGlow = Materials.Create("Home_Lamp", Unlit, new Color(1f, 0.95f, 0.85f));

            Transform bay = new GameObject("Bay").transform;

            // ---- Light: a key from the front, a pool of light from above, a cool and a warm rim.
            Lamp("KeyLight", bay, LightType.Directional, new Color(1f, 0.96f, 0.9f), 1.25f, Vector3.up * 5f,
                new Vector3(32f, 160f, 0f));
            Light pool = Lamp("PoolLight", bay, LightType.Spot, new Color(0.85f, 0.92f, 1f), 60f, new Vector3(0f, 6.5f, 0.6f),
                new Vector3(84f, 180f, 0f), 14f);
            pool.spotAngle = 46f;
            Lamp("RimLight_Cool", bay, LightType.Point, new Color(0.3f, 0.6f, 1f), 14f, new Vector3(-2.8f, 2.2f, -2.4f), Vector3.zero);
            Lamp("RimLight_Warm", bay, LightType.Point, new Color(1f, 0.55f, 0.25f), 7f, new Vector3(3.1f, 2.6f, -1.8f), Vector3.zero);

            // ---- The deck, with the shaft of the lift in the middle of it.
            const float Hole = 1.35f;      // half the width of the shaft
            const float Half = 9f;         // half the width of the bay
            const float Back = -8f, Front = 3.2f;
            Transform floor = Group("Deck", bay, Vector3.zero);
            Box("Deck_Left", floor, deck, new Vector3((Half + Hole) * 0.5f, -0.25f, (Back + Front) * 0.5f),
                new Vector3(Half - Hole, 0.5f, Front - Back));
            Box("Deck_Right", floor, deck, new Vector3(-(Half + Hole) * 0.5f, -0.25f, (Back + Front) * 0.5f),
                new Vector3(Half - Hole, 0.5f, Front - Back));
            Box("Deck_Behind", floor, deck, new Vector3(0f, -0.25f, (Back - Hole) * 0.5f), new Vector3(Hole * 2f, 0.5f, -Hole - Back));
            Box("Deck_Ahead", floor, deck, new Vector3(0f, -0.25f, (Front + Hole) * 0.5f), new Vector3(Hole * 2f, 0.5f, Front - Hole));
            // The shaft itself, so the lift comes up out of something.
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Shaft_Side", floor, wall, new Vector3(side * (Hole + 0.05f), -2.5f, 0f), new Vector3(0.1f, 4f, Hole * 2f));
                Box("Shaft_End", floor, wall, new Vector3(0f, -2.5f, side * (Hole + 0.05f)), new Vector3(Hole * 2f, 4f, 0.1f));
            }
            // Hazard edging round the shaft.
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Edge_Side", floor, hazard, new Vector3(side * (Hole + 0.06f), 0.005f, 0f), new Vector3(0.08f, 0.01f, Hole * 2f + 0.2f));
                Box("Edge_End", floor, hazard, new Vector3(0f, 0.005f, side * (Hole + 0.06f)), new Vector3(Hole * 2f + 0.2f, 0.01f, 0.08f));
            }
            // The rails a mech is moved along, from the back of the bay to the lift and on to the doors.
            foreach (float side in new[] { -0.8f, 0.8f })
            {
                Box("Rail_Back", floor, steel, new Vector3(side, 0.03f, (Back - Hole) * 0.5f - 0.1f), new Vector3(0.1f, 0.06f, -Hole - Back - 0.2f));
                Box("Rail_Front", floor, steel, new Vector3(side, 0.03f, (Front + Hole) * 0.5f + 0.1f), new Vector3(0.1f, 0.06f, Front - Hole - 0.2f));
            }
            for (float z = Back + 0.8f; z < Front; z += 0.9f)
                if (Mathf.Abs(z) > Hole + 0.3f) Box("Tie", floor, wall, new Vector3(0f, 0.012f, z), new Vector3(2f, 0.024f, 0.16f));

            // ---- Walls, ribbed, with light strips, and beams overhead.
            Transform shell = Group("Shell", bay, Vector3.zero);
            Box("Wall_Back", shell, wall, new Vector3(0f, 3.5f, Back), new Vector3(Half * 2f, 7f, 0.4f));
            foreach (float side in new[] { -1f, 1f })
                Box("Wall_Side", shell, wall, new Vector3(side * Half, 3.5f, (Back + Front) * 0.5f), new Vector3(0.4f, 7f, Front - Back));
            for (int i = -4; i <= 4; i++)
            {
                Box("Rib", shell, steel, new Vector3(i * 2f, 3.5f, Back + 0.3f), new Vector3(0.3f, 7f, 0.3f));
                if (i % 2 != 0) Box("Strip", shell, glow, new Vector3(i * 2f, 2.6f, Back + 0.47f), new Vector3(0.06f, 2.4f, 0.04f));
            }
            Box("Band", shell, frame, new Vector3(0f, 1.1f, Back + 0.26f), new Vector3(Half * 2f, 0.16f, 0.12f));
            for (int i = 0; i < 4; i++)
            {
                float z = Back + 1.6f + i * 3f;
                Box("Beam", shell, steel, new Vector3(0f, 6.4f, z), new Vector3(Half * 2f, 0.4f, 0.4f));
                foreach (float x in new[] { -3.2f, 0f, 3.2f })
                    Box("BeamLamp", shell, lampGlow, new Vector3(x, 6.18f, z), new Vector3(1.4f, 0.05f, 0.14f));
            }
            // Walkways along the sides, and stores stacked under them.
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Walkway", shell, steel, new Vector3(side * (Half - 1.1f), 2.6f, -2.5f), new Vector3(1.8f, 0.1f, 9f));
                Box("Rail_Top", shell, frame, new Vector3(side * (Half - 2f), 3.4f, -2.5f), new Vector3(0.06f, 0.06f, 9f));
                for (float z = -6.5f; z <= 1.5f; z += 2f)
                {
                    Box("Rail_Post", shell, frame, new Vector3(side * (Half - 2f), 3f, z), new Vector3(0.06f, 0.8f, 0.06f));
                    Box("Walkway_Leg", shell, steel, new Vector3(side * (Half - 2f), 1.3f, z), new Vector3(0.14f, 2.6f, 0.14f));
                }
                Box("Crate_A", shell, frame, new Vector3(side * 5.6f, 0.45f, -4.6f), new Vector3(1.2f, 0.9f, 1.2f));
                Box("Crate_B", shell, steel, new Vector3(side * 5.9f, 0.35f, -3.1f), new Vector3(0.9f, 0.7f, 0.9f));
                Box("Crate_C", shell, steel, new Vector3(side * 5.5f, 1.2f, -4.7f), new Vector3(0.8f, 0.6f, 0.8f));
            }

            // ---- The lift: a plate on a ram, with the mech on it. It is built where it ends up.
            Transform lift = Group("Lift", bay, Vector3.zero);
            Box("Plate", lift, steel, new Vector3(0f, -0.07f, 0f), new Vector3(Hole * 2f - 0.06f, 0.26f, Hole * 2f - 0.06f));
            Box("Ram", lift, wall, new Vector3(0f, -2.7f, 0f), new Vector3(0.9f, 5f, 0.9f));
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Trim_Side", lift, glow, new Vector3(side * (Hole - 0.14f), 0.062f, 0f), new Vector3(0.05f, 0.012f, Hole * 2f - 0.3f));
                Box("Trim_End", lift, glow, new Vector3(0f, 0.062f, side * (Hole - 0.14f)), new Vector3(Hole * 2f - 0.3f, 0.012f, 0.05f));
            }
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
                Box("Marker", lift, lampGlow, new Vector3(corner.x * (Hole - 0.3f), 0.09f, corner.y * (Hole - 0.3f)), new Vector3(0.1f, 0.06f, 0.1f));

            // The real player mech, with its controls switched off: nothing is read from the devices here.
            GameObject mech = PlaceMech(playerPrefab, new Vector3(0f, 0.07f, 0f), 14f);
            mech.transform.SetParent(lift, true);
            var input = mech.GetComponent<MechInput>();
            input.readFromDevices = false;
            input.captureCursor = false;

            // ---- The gantries that hold the mech on its way up: one to each side and one behind.
            Transform GantrySide(string name, float side)
            {
                Transform gantry = Group(name, bay, new Vector3(side * 1.75f, 0f, 0f));
                Box("Foot", gantry, steel, new Vector3(0f, 0.06f, 0f), new Vector3(0.7f, 0.12f, 1.1f));
                Box("Tower", gantry, frame, new Vector3(0f, 1.25f, 0f), new Vector3(0.24f, 2.5f, 0.3f));
                Box("Head", gantry, steel, new Vector3(0f, 2.55f, 0f), new Vector3(0.4f, 0.14f, 0.5f));
                foreach (float height in new[] { 0.78f, 1.28f })
                {
                    // Reaches in toward the mech, with a pad at the end.
                    Box("Arm", gantry, steel, new Vector3(-side * 0.5f, height, 0f), new Vector3(1f, 0.09f, 0.14f));
                    Box("Pad", gantry, frame, new Vector3(-side * 1.03f, height, 0f), new Vector3(0.08f, 0.22f, 0.3f));
                }
                Box("Lamp", gantry, lampGlow, new Vector3(-side * 0.13f, 2.3f, 0.16f), new Vector3(0.05f, 0.3f, 0.05f));
                return gantry;
            }

            Transform left = GantrySide("Gantry_Left", 1f);
            Transform right = GantrySide("Gantry_Right", -1f);
            Transform behind = Group("Gantry_Behind", bay, new Vector3(0f, 0f, -1.75f));
            foreach (float side in new[] { -1f, 1f })
                Box("Tower", behind, frame, new Vector3(side * 0.95f, 1.3f, 0f), new Vector3(0.22f, 2.6f, 0.26f));
            Box("Beam_Top", behind, steel, new Vector3(0f, 2.55f, 0f), new Vector3(2.3f, 0.16f, 0.3f));
            Box("Beam_Mid", behind, steel, new Vector3(0f, 1.25f, 0f), new Vector3(2.1f, 0.1f, 0.16f));
            Box("Rest", behind, frame, new Vector3(0f, 1.25f, 0.55f), new Vector3(0.5f, 0.4f, 1f));
            Box("Foot", behind, steel, new Vector3(0f, 0.06f, 0f), new Vector3(2.5f, 0.12f, 0.7f));

            // ---- The doors, close in front of the camera. Each is far wider than half the picture.
            Transform DoorLeaf(string name, float side)
            {
                Transform leaf = Group(name, bay, new Vector3(side * 2.2f, 1.3f, Front + 0.3f));
                Box("Slab", leaf, door, Vector3.zero, new Vector3(4.4f, 5.2f, 0.3f));
                for (int i = -3; i <= 3; i++)
                    // Stops short of the hazard edge, so the two never share a surface.
                    Box("Rib", leaf, steel, new Vector3(side * 0.13f, i * 0.55f, 0.17f), new Vector3(4.14f, 0.07f, 0.06f));
                // Where the two leaves meet: a hazard edge and a lit seam.
                Box("Edge", leaf, hazard, new Vector3(-side * 2.08f, 0f, 0.17f), new Vector3(0.2f, 5.2f, 0.05f));
                Box("Seam", leaf, glow, new Vector3(-side * 2.19f, 0f, 0.18f), new Vector3(0.025f, 5.2f, 0.04f));
                Box("Lock", leaf, frame, new Vector3(-side * 1.6f, -0.1f, 0.2f), new Vector3(0.6f, 0.5f, 0.1f));
                return leaf;
            }

            Transform doorLeft = DoorLeaf("Door_Left", 1f);
            Transform doorRight = DoorLeaf("Door_Right", -1f);
            // Lit from the camera's side, or the doors would be a black wall.
            Lamp("DoorLight", bay, LightType.Point, new Color(0.8f, 0.88f, 1f), 9f, new Vector3(0f, 1.6f, 5.6f), Vector3.zero, 6f);

            var intro = bay.gameObject.AddComponent<MechHangarIntro>();
            // The left of the screen is the world's +x.
            intro.doorLeft = doorRight;
            intro.doorRight = doorLeft;
            // Close to the camera, a leaf is out of the picture after less than two metres.
            intro.doorTravel = 2.1f;
            intro.doorDelay = 0.4f;
            intro.doorSeconds = 1.9f;
            intro.liftDelay = 1.6f;
            intro.lift = lift;
            intro.gantries = new[] { left, right, behind };
            intro.gantryRetreat = new[] { new Vector3(3.6f, 0f, 0f), new Vector3(-3.6f, 0f, 0f), new Vector3(0f, 0f, -5.6f) };
            return new Bay { mech = mech, intro = intro };
        }

        // ---- The screen ----

        /// <summary>A band across the whole width of the screen, along its top or its bottom.</summary>
        static RectTransform Band(string name, Transform parent, bool top, float height, Color color)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rect.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rect.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return rect;
        }

        static TMP_Text Caption(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string text,
            float fontSize, TextAlignmentOptions alignment, Color color)
        {
            TMP_Text label = Label(name, parent, anchor, position, size, text, fontSize, alignment);
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10f;
            label.fontSizeMax = fontSize;
            return label;
        }

        /// <summary>Lays the controls of the main screen out on its canvas and wires them to the menu.</summary>
        public static void BuildScreen(Transform root, MechMenu menu, Bay bay)
        {
            menu.preview = bay.mech.GetComponent<MechLoadoutApplier>();
            menu.turntable = bay.mech.transform;
            menu.intro = bay.intro;

            RectTransform all = FillParent("Buttons", root);
            menu.buttons = all.gameObject;
            bay.intro.screen = all.gameObject.AddComponent<CanvasGroup>();

            // ---- Top: the game's name, the store and its kin, the credits, settings and quit.
            RectTransform top = Band("TopBar", all, true, 72f, Plate);
            TMP_Text title = Caption("Title", all, TopLeft, new Vector2(230f, -36f), new Vector2(380f, 44f),
                PlayerSettings_ProductName().ToUpperInvariant(), 34f, TextAlignmentOptions.Left, Color.white);
            title.fontStyle = FontStyles.Bold;

            string[] store = { "SEASON PASS", "STORE", "SUPPLY" };
            var closed = new Button[store.Length + 1];
            for (int i = 0; i < store.Length; i++)
                closed[i] = Choice($"Tab_{store[i].Replace(" ", string.Empty)}", top, TopCentre,
                    new Vector2((i - 1) * 212f, -36f), new Vector2(200f, 48f), store[i], 22f, Color.clear, Idle);

            Image purse = Panel("Credits", top, TopRight, new Vector2(-470f, -36f), new Vector2(220f, 48f), Idle);
            Caption("Name", purse.transform, Centre, new Vector2(-58f, 0f), new Vector2(90f, 30f), "CREDITS", 16f,
                TextAlignmentOptions.Left, Muted);
            menu.credits = Caption("Amount", purse.transform, Centre, new Vector2(42f, 0f), new Vector2(110f, 34f), "0", 26f,
                TextAlignmentOptions.Right, Gold);
            menu.credits.fontStyle = FontStyles.Bold;
            menu.settingsButton = Choice("Settings", top, TopRight, new Vector2(-250f, -36f), new Vector2(190f, 48f),
                "SETTINGS", 20f, Color.clear, Idle);
            menu.quitButton = Choice("Quit", top, TopRight, new Vector2(-88f, -36f), new Vector2(120f, 48f),
                "QUIT", 20f, Color.clear, Idle);

            menu.notice = Caption("Notice", all, TopCentre, new Vector2(0f, -118f), new Vector2(420f, 44f), "Not open yet", 24f,
                TextAlignmentOptions.Center, Gold);
            menu.notice.fontStyle = FontStyles.Bold;

            // ---- Left: the mech's card, the daily missions and the button that starts a game.
            Image card = Panel("MechCard", all, TopLeft, new Vector2(250f, -172f), new Vector2(420f, 152f), Plate);
            Caption("Caption", card.transform, TopLeft, new Vector2(206f, -22f), new Vector2(380f, 22f), "CHARACTER", 15f,
                TextAlignmentOptions.Left, Muted);
            menu.mechName = Caption("Name", card.transform, TopLeft, new Vector2(140f, -64f), new Vector2(248f, 46f), "VANGUARD", 36f,
                TextAlignmentOptions.Left, Color.white);
            menu.mechName.fontStyle = FontStyles.Bold;
            menu.mechType = Caption("Type", card.transform, TopLeft, new Vector2(330f, -64f), new Vector2(140f, 34f), "SHOOTER", 22f,
                TextAlignmentOptions.Right, Color.white);
            menu.mechType.fontStyle = FontStyles.Bold;
            Panel("Rule", card.transform, TopLeft, new Vector2(210f, -100f), new Vector2(380f, 2f), new Color(1f, 1f, 1f, 0.12f));
            Caption("WeaponCaption", card.transform, TopLeft, new Vector2(80f, -124f), new Vector2(120f, 22f), "WEAPON", 15f,
                TextAlignmentOptions.Left, Muted);
            menu.mechWeapon = Caption("Weapon", card.transform, TopLeft, new Vector2(270f, -124f), new Vector2(260f, 30f), "BEAM RIFLE",
                22f, TextAlignmentOptions.Right, Color.white);
            menu.mechWeapon.fontStyle = FontStyles.Bold;

            int count = MechMissions.All.Length;
            Image missions = Panel("Missions", all, TopLeft, new Vector2(250f, -416f), new Vector2(420f, 300f), Plate);
            Caption("Caption", missions.transform, TopLeft, new Vector2(130f, -30f), new Vector2(220f, 30f), "DAILY MISSIONS", 22f,
                TextAlignmentOptions.Left, Color.white).fontStyle = FontStyles.Bold;
            menu.missionsDone = Caption("Done", missions.transform, TopLeft, new Vector2(320f, -30f), new Vector2(160f, 26f), "0 / 3 done",
                18f, TextAlignmentOptions.Right, Muted);
            menu.missionTitles = new TMP_Text[count];
            menu.missionCounts = new TMP_Text[count];
            menu.missionFills = new RectTransform[count];
            for (int i = 0; i < count; i++)
            {
                float y = -86f - i * 62f;
                menu.missionTitles[i] = Caption($"Mission{i + 1}", missions.transform, TopLeft, new Vector2(160f, y),
                    new Vector2(280f, 28f), MechMissions.All[i].title, 20f, TextAlignmentOptions.Left, Color.white);
                menu.missionCounts[i] = Caption($"Count{i + 1}", missions.transform, TopLeft, new Vector2(350f, y),
                    new Vector2(100f, 28f), "0 / 0", 20f, TextAlignmentOptions.Right, menu.missionColor);
                menu.missionCounts[i].fontStyle = FontStyles.Bold;
                menu.missionFills[i] = Bar($"Bar{i + 1}", missions.transform, TopLeft, new Vector2(210f, y - 24f),
                    new Vector2(380f, 6f), new Color(1f, 1f, 1f, 0.12f), menu.missionColor, out _);
            }
            menu.missionsReset = Caption("Reset", missions.transform, TopLeft, new Vector2(210f, -274f), new Vector2(380f, 24f),
                "New missions in 0 h 0 min", 16f, TextAlignmentOptions.Left, Muted);

            menu.playButton = Choice("Play", all, BottomLeft, new Vector2(250f, 168f), new Vector2(420f, 100f), "PLAY", 46f,
                Color.clear, new Color(0.92f, 0.42f, 0.14f));
            Caption("PlayHint", all, BottomLeft, new Vector2(250f, 100f), new Vector2(420f, 24f), "or press Enter", 16f,
                TextAlignmentOptions.Center, Muted);
            // Rooms with friends, above the game against bots.
            menu.onlineButton = Choice("Online", all, BottomLeft, new Vector2(250f, 268f), new Vector2(420f, 72f),
                "PLAY ONLINE", 30f, Color.clear, new Color(0.18f, 0.42f, 0.72f));

            // ---- Bottom: the hangar's own pages.
            RectTransform bottom = Band("BottomBar", all, false, 72f, Plate);
            Image here = Panel("Tab_Hangar", bottom, BottomCentre, new Vector2(-212f, 36f), new Vector2(200f, 48f),
                new Color(1f, 1f, 1f, 0.92f));
            Caption("Label", here.transform, Centre, new Vector2(0f, 2f), new Vector2(188f, 40f), "HANGAR", 22f,
                TextAlignmentOptions.Center, Color.black).fontStyle = FontStyles.Bold;
            menu.modifyButton = Choice("Tab_Modify", bottom, BottomCentre, new Vector2(0f, 36f), new Vector2(200f, 48f),
                "MODIFY", 22f, Color.clear, Idle);
            closed[store.Length] = Choice("Tab_Exchange", bottom, BottomCentre, new Vector2(212f, 36f), new Vector2(200f, 48f),
                "EXCHANGE", 22f, Color.clear, Idle);
            menu.closedButtons = closed;

            menu.version = Caption("Version", bottom, BottomLeft, new Vector2(220f, 36f), new Vector2(360f, 24f), "v0", 16f,
                TextAlignmentOptions.Left, Muted);
            Caption("TurnHint", bottom, BottomRight, new Vector2(-220f, 36f), new Vector2(360f, 24f), "Drag the mech to turn it", 16f,
                TextAlignmentOptions.Right, Muted);
        }

        static RectTransform FillParent(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        static string PlayerSettings_ProductName() => UnityEditor.PlayerSettings.productName;
    }
}
