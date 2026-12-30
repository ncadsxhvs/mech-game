using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// The character page of the hangar, laid out like a character sheet: the picked character's name, kind
    /// and story at the top left, the mech in the middle of a painted scene of its own, three views of it and
    /// its colours at the right, and every character as a picture along the bottom. Each character brings
    /// its own backdrop, colours, pedestal and light. The mech turns when the empty screen is dragged.
    /// </summary>
    public sealed class MechShowcase : MonoBehaviour
    {
        /// <summary>How the page looks for one character.</summary>
        [Serializable]
        public struct Look
        {
            public string body;
            [Tooltip("The page's background, behind panes and on turned-over buttons' labels.")]
            public Color background;
            [Tooltip("Text and frames.")]
            public Color ink;
            [Tooltip("Headings of the notes and the frame of the picked character.")]
            public Color accent;
            [Tooltip("The pedestal's top and its rim.")]
            public Color top, rim;
            public Color key, fill;
            public float keyIntensity, fillIntensity;
            [Tooltip("The ambient light from above and from below.")]
            public Color sky, ground;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color colour) ? colour : Color.magenta;

        static Look L(string body, string background, string ink, string accent, string top, string rim, string key,
            float keyIntensity, string fill, float fillIntensity, string sky, string ground) => new Look
        {
            body = body, background = Hex(background), ink = Hex(ink), accent = Hex(accent), top = Hex(top),
            rim = Hex(rim), key = Hex(key), keyIntensity = keyIntensity, fill = Hex(fill), fillIntensity = fillIntensity,
            sky = Hex(sky), ground = Hex(ground),
        };

        /// <summary>Every character's look, matched to its backdrop.</summary>
        public static readonly Look[] Looks =
        {
            L("body.vanguard", "#0f1a30", "#eef4ff", "#ffc066", "#2b3a58", "#141e36", "#fff1dc", 1.45f, "#6fa8ff", 10f, "#a9bde8", "#3a3040"),
            L("body.nocturne", "#0a0e1c", "#e9edf7", "#ffd23f", "#262c40", "#11141f", "#e8ecff", 1.3f, "#5f7bff", 10f, "#8f9bc8", "#20243a"),
            L("body.seraph", "#fff3d6", "#3b2a10", "#b8650f", "#f2dfb4", "#c49b5c", "#fffaf0", 1.55f, "#ffd27a", 8f, "#fff4dc", "#c9a86b"),
            L("body.reaper", "#1a0607", "#ffe8e2", "#ff6a4a", "#3a1416", "#1c0909", "#ffd6c8", 1.35f, "#ff4a2e", 10f, "#c98a86", "#3a1214"),
            L("body.ironclad", "#1c1109", "#fff0e0", "#ffb347", "#3d2b1d", "#1f140b", "#ffe2c0", 1.4f, "#ff8a2a", 10f, "#c8a184", "#3b2414"),
            L("body.magus", "#0c0f30", "#eef0ff", "#7fe3ff", "#262a5e", "#121433", "#eef0ff", 1.35f, "#7f6bff", 10f, "#9fa8e8", "#2a2050"),
            L("body.warlock", "#07120d", "#e6ffee", "#8cff6a", "#1f3328", "#0d1812", "#e8ffe8", 1.3f, "#6aff8c", 9f, "#8fb8a0", "#1c3024"),
            L("body.oracle", "#e3f1f2", "#10313a", "#0c7e8d", "#cfe5e7", "#7aa6ab", "#ffffff", 1.5f, "#7fe8f0", 7f, "#f0fbfb", "#8fb8bc"),
            L("body.dirge", "#1b1530", "#f1ecff", "#a6fff0", "#3a3155", "#241d3a", "#fff0d8", 1.45f, "#5f7bff", 10f, "#a99cd8", "#4a3050"),
        };

        /// <summary>The look of a character, or the first one for a character that has none.</summary>
        public static Look LookOf(string body)
        {
            foreach (Look look in Looks)
                if (look.body == body) return look;
            return Looks[0];
        }

        public MechLobby lobby;

        [Header("Words")]
        public TMP_Text nameLabel;
        public TMP_Text kindLabel;
        public TMP_Text descriptionLabel;
        [Tooltip("The headings of the three notes under the story: play style, own weapon, special move.")]
        public TMP_Text[] termLabels = Array.Empty<TMP_Text>();
        public TMP_Text[] termTexts = Array.Empty<TMP_Text>();

        [Header("Backdrop")]
        public RawImage backdrop;
        [Tooltip("One per character, in the order of the mech's bodies.")]
        public Texture[] backdrops = Array.Empty<Texture>();

        [Header("Views and colours")]
        [Tooltip("Front, side and back.")]
        public RawImage[] views = Array.Empty<RawImage>();
        public TMP_Text[] viewCaptions = Array.Empty<TMP_Text>();
        public Image[] palette = Array.Empty<Image>();

        [Header("Buttons")]
        public MechShowcaseButton strikeButton;
        public MechShowcaseButton plainButton;
        public MechShowcaseButton loadoutButton;
        public MechShowcaseButton teamsButton;
        public MechShowcaseButton menuButton;

        [Header("Characters along the bottom")]
        public RawImage[] portraitBackdrops = Array.Empty<RawImage>();
        public RawImage[] portraits = Array.Empty<RawImage>();
        public Image[] portraitStrips = Array.Empty<Image>();
        public TMP_Text[] portraitNames = Array.Empty<TMP_Text>();
        [Tooltip("The frame around each picture, lit for the picked character.")]
        public GameObject[] portraitFrames = Array.Empty<GameObject>();

        [Header("Stage")]
        public Renderer[] pedestalTops = Array.Empty<Renderer>();
        public Renderer[] pedestalRims = Array.Empty<Renderer>();
        public Light keyLight;
        public Light fillLight;
        public Camera view;
        [Tooltip("Put on every part of the mech while the plain model is shown.")]
        public Material plainMaterial;

        [Header("Camera")]
        [Tooltip("Where the camera stands on the character page: the mech in the middle.")]
        public Vector3 centredPosition = new Vector3(0f, 2.15f, 9.4f);
        public Vector3 centredEuler = new Vector3(6f, 180f, 0f);
        public float centredFov = 26f;
        [Tooltip("Where it stands on the other pages, with the mech between their panels.")]
        public Vector3 asidePosition = new Vector3(0.56f, 1.35f, 5.7f);
        public Vector3 asideEuler = new Vector3(3f, 180f, 0f);
        public float asideFov = 40f;
        public float focusSeconds = 0.35f;
        public float minZoom = 0.7f, maxZoom = 2.6f;

        /// <summary>Whether the plain model is shown in place of the paint.</summary>
        public bool Plain { get; private set; }

        /// <summary>The look the page wears now.</summary>
        public Look Current { get; private set; }

        /// <summary>How close the wheel has brought the mech: 1 is as it opens.</summary>
        public float ZoomFactor { get; private set; } = 1f;

        /// <summary>The pictures of the views and the characters, as they were last taken.</summary>
        public RenderTexture[] ViewTextures => _viewTargets;
        public RenderTexture[] PortraitTextures => _portraitTargets;

        /// <summary>How many times the characters along the bottom have been pictured.</summary>
        public int PortraitRounds { get; private set; }

        /// <summary>How many times the three views have been taken.</summary>
        public int ViewRounds { get; private set; }

        const int ViewSize = 420, PortraitSize = 244;
        const float ViewPitch = 2.3f, PortraitPitch = 4.6f, PortraitYaw = -21.8f;
        static readonly float[] ViewYaws = { 0f, -90f, 180f };
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        RenderTexture[] _viewTargets = Array.Empty<RenderTexture>();
        RenderTexture[] _portraitTargets = Array.Empty<RenderTexture>();
        Camera _snap;
        bool _centred = true;
        float _focus = 1f;
        int _viewsDueAt = -1, _portraitsDueAt = -1;
        string _picturedSkin;
        MaterialPropertyBlock _block;
        Renderer[] _parts = Array.Empty<Renderer>();
        Material[][] _paint = Array.Empty<Material[]>();
        Coroutine _strike;

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            _viewTargets = new RenderTexture[views.Length];
            for (int i = 0; i < views.Length; i++)
            {
                _viewTargets[i] = Target($"View{i}", ViewSize);
                views[i].texture = _viewTargets[i];
            }

            _portraitTargets = new RenderTexture[portraits.Length];
            for (int i = 0; i < portraits.Length; i++)
            {
                _portraitTargets[i] = Target($"Portrait{i}", PortraitSize);
                portraits[i].texture = _portraitTargets[i];
                // Nothing to show until the first picture is taken.
                portraits[i].enabled = false;
            }

            var snapObject = new GameObject("SnapCamera");
            snapObject.transform.SetParent(transform, false);
            _snap = snapObject.AddComponent<Camera>();
            _snap.enabled = false;
            _snap.clearFlags = CameraClearFlags.SolidColor;
            _snap.backgroundColor = Color.clear;
            _snap.allowHDR = false;
            _snap.fieldOfView = 26f;
            _snap.nearClipPlane = 0.05f;
            _snap.farClipPlane = 60f;
            _snap.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));

            TMP_FontAsset face = MechFonts.Display;
            if (face != null && nameLabel != null) nameLabel.font = face;

            if (strikeButton != null) strikeButton.Button.onClick.AddListener(Strike);
            if (plainButton != null) plainButton.Button.onClick.AddListener(() => SetPlain(!Plain));
        }

        static RenderTexture Target(string name, int size)
        {
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32)
            {
                name = name,
                antiAliasing = 4,
            };
            target.Create();
            return target;
        }

        void OnDestroy()
        {
            foreach (RenderTexture target in _viewTargets)
                if (target != null) target.Release();
            foreach (RenderTexture target in _portraitTargets)
                if (target != null) target.Release();
        }

        // ---- The page ----

        /// <summary>
        /// Puts the picked character on the page: its words, backdrop, colours, stage and light. The views are
        /// taken again a moment later, once the mech has its new shape, and the pictures along the bottom when
        /// the paint has changed, since they wear it too.
        /// </summary>
        public void Show(MechLoadoutChoice choice)
        {
            if (lobby == null || choice == null) return;
            Look look = LookOf(choice.body);
            Current = look;
            ShowWords(choice);
            ShowColours(look, choice);
            LightStage(look);

            int index = BodyIndex(choice.body);
            if (backdrop != null && index >= 0 && index < backdrops.Length) backdrop.texture = backdrops[index];
            for (int i = 0; i < portraitFrames.Length; i++)
                if (portraitFrames[i] != null) portraitFrames[i].SetActive(i == index);

            if (strikeButton != null) strikeButton.SetInteractable(StrikeSlot(choice) >= 0);
            _viewsDueAt = Time.frameCount + 2;
            if (_picturedSkin != choice.skin) _portraitsDueAt = Time.frameCount + 2;
        }

        int BodyIndex(string id)
        {
            MechBodyEntry[] bodies = lobby.body.bodies;
            for (int i = 0; i < bodies.Length; i++)
                if (bodies[i].id == id) return i;
            return -1;
        }

        void ShowWords(MechLoadoutChoice choice)
        {
            MechBodyEntry entry = lobby.body.Find(choice.body);
            if (entry == null) return;
            if (nameLabel != null) nameLabel.text = MechText.T(entry.name);
            if (kindLabel != null)
                kindLabel.text = MechText.F("{0}  ·  {1}", MechTypes.Label(choice.Type), MechText.T(MechCharacters.ThemeOf(choice.body)));
            if (descriptionLabel != null) descriptionLabel.text = MechText.T(entry.description);

            WeaponSlot own = lobby.kit.FindWeapon(MechCharacters.SignatureOf(choice.body));
            SpecialMove move = SpecialMoves.Of(choice.body, choice.Type);
            string[] terms = { "Play style", "Own weapon", "Special move" };
            string[] texts =
            {
                MechText.T(MechCharacters.PlayStyleOf(choice.body)),
                own != null ? MechText.F("{0}: {1}", MechText.T(own.name), MechText.T(own.description)) : string.Empty,
                MechText.F("{0}: {1}", SpecialMoves.Label(move), SpecialMoves.Description(move)),
            };
            for (int i = 0; i < termLabels.Length && i < terms.Length; i++)
                if (termLabels[i] != null) termLabels[i].text = MechText.T(terms[i]);
            for (int i = 0; i < termTexts.Length && i < texts.Length; i++)
                if (termTexts[i] != null) termTexts[i].text = texts[i];

            string[] captions = { "Front view", "Side view", "Back view" };
            for (int i = 0; i < viewCaptions.Length && i < captions.Length; i++)
                if (viewCaptions[i] != null) viewCaptions[i].text = MechText.T(captions[i]);

            for (int i = 0; i < portraitNames.Length && i < lobby.body.bodies.Length; i++)
                if (portraitNames[i] != null) portraitNames[i].text = MechText.T(lobby.body.bodies[i].name);
            SetLabel(strikeButton, "Strike");
            SetLabel(plainButton, "Plain");
            SetLabel(loadoutButton, "Loadout");
            SetLabel(teamsButton, "TEAMS  >");
        }

        static void SetLabel(MechShowcaseButton button, string english)
        {
            if (button != null && button.label != null) button.label.text = MechText.T(english);
        }

        void ShowColours(Look look, MechLoadoutChoice choice)
        {
            var pane = new Color(look.background.r, look.background.g, look.background.b, 0.8f);
            foreach (TMP_Text text in new[] { nameLabel, kindLabel, descriptionLabel })
                if (text != null) text.color = look.ink;
            foreach (TMP_Text text in termLabels)
                if (text != null) text.color = look.accent;
            foreach (TMP_Text text in termTexts)
                if (text != null) text.color = look.ink;
            foreach (TMP_Text text in viewCaptions)
                if (text != null) text.color = look.ink;
            foreach (TMP_Text text in portraitNames)
                if (text != null) text.color = look.ink;
            foreach (Image strip in portraitStrips)
                if (strip != null) strip.color = pane;
            foreach (RawImage picture in portraitBackdrops)
                if (picture != null) picture.color = Color.white;
            foreach (GameObject frame in portraitFrames)
                if (frame != null)
                    foreach (Image side in frame.GetComponentsInChildren<Image>(true))
                        side.color = look.accent;
            foreach (MechShowcaseButton button in new[] { strikeButton, plainButton, loadoutButton, teamsButton, menuButton })
                if (button != null) button.Colour(look.ink, look.background, pane);

            Color[] colours = PaletteOf(choice.skin);
            for (int i = 0; i < palette.Length; i++)
                if (palette[i] != null) palette[i].color = i < colours.Length ? colours[i] : look.accent;
        }

        /// <summary>The colours of the mech in a skin: armour, trim, frame, accent, visor and the page's accent.</summary>
        Color[] PaletteOf(string skinId)
        {
            MechSkinEntry skin = lobby.skinner.Find(skinId);
            var colours = new List<Color>();
            if (skin != null)
            {
                colours.Add(ColourOf(skin.armor));
                colours.Add(ColourOf(skin.trim));
                colours.Add(ColourOf(FrameMaterial()));
                colours.Add(ColourOf(skin.accent));
                colours.Add(ColourOf(skin.visor));
            }

            colours.Add(Current.accent);
            return colours.ToArray();
        }

        Material _frame;

        Material FrameMaterial()
        {
            if (_frame != null) return _frame;
            foreach (Renderer part in lobby.preview.GetComponentsInChildren<Renderer>(true))
            foreach (Material material in part.sharedMaterials)
                if (material != null && material.name.StartsWith("Mech_Frame", StringComparison.Ordinal))
                    return _frame = material;
            return null;
        }

        static Color ColourOf(Material material)
        {
            if (material == null) return Color.gray;
            Color colour = material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : material.color;
            colour.a = 1f;
            return colour;
        }

        /// <summary>Lights the stage for a character and paints its pedestal.</summary>
        void LightStage(Look look)
        {
            if (keyLight != null)
            {
                keyLight.color = look.key;
                keyLight.intensity = look.keyIntensity;
            }

            if (fillLight != null)
            {
                fillLight.color = look.fill;
                fillLight.intensity = look.fillIntensity;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.sky * 0.85f;
            RenderSettings.ambientEquatorColor = Color.Lerp(look.sky, look.ground, 0.5f) * 0.7f;
            RenderSettings.ambientGroundColor = look.ground * 0.6f;
            Paint(pedestalTops, look.top);
            Paint(pedestalRims, look.rim);
        }

        void Paint(Renderer[] parts, Color colour)
        {
            foreach (Renderer part in parts)
            {
                if (part == null) continue;
                part.GetPropertyBlock(_block);
                _block.SetColor(BaseColor, colour);
                part.SetPropertyBlock(_block);
            }
        }

        // ---- The camera ----

        /// <summary>Sends the camera to the middle of the stage, for this page, or aside, for the others.</summary>
        public void Focus(bool centred, bool now = false)
        {
            _centred = centred;
            if (!centred) ZoomFactor = 1f;
            if (now) _focus = centred ? 1f : 0f;
            PlaceCamera();
        }

        /// <summary>Turns the mech on its pedestal, by degrees.</summary>
        public void Turn(float degrees)
        {
            if (lobby != null && lobby.turntable != null) lobby.turntable.Rotate(0f, degrees, 0f, Space.World);
        }

        /// <summary>Brings the mech closer (a positive step of the wheel) or sends it back.</summary>
        public void Zoom(float steps)
        {
            if (!_centred) return;
            ZoomFactor = Mathf.Clamp(ZoomFactor * (1f + steps * 0.1f), minZoom, maxZoom);
        }

        void PlaceCamera()
        {
            if (view == null) return;
            float t = Mathf.SmoothStep(0f, 1f, _focus);
            view.transform.SetPositionAndRotation(Vector3.Lerp(asidePosition, centredPosition, t),
                Quaternion.Slerp(Quaternion.Euler(asideEuler), Quaternion.Euler(centredEuler), t));
            view.fieldOfView = Mathf.Lerp(asideFov, centredFov / ZoomFactor, t);
        }

        // ---- Showing off ----

        /// <summary>
        /// The slot of the sword the mech shows a swing with: the one in its hand, otherwise the first it
        /// carries. None (-1) when it carries no sword.
        /// </summary>
        int StrikeSlot(MechLoadoutChoice choice)
        {
            WeaponSlot held = lobby.weapons.Selected;
            if (held != null && held.kind == WeaponKind.Sword) return lobby.weapons.SelectedIndex;
            for (int i = 0; i < choice.weapons.Length; i++)
            {
                WeaponSlot weapon = lobby.kit.FindWeapon(choice.weapons[i]);
                if (weapon != null && weapon.kind == WeaponKind.Sword) return i;
            }

            return -1;
        }

        /// <summary>The mech swings a sword where it stands, then takes up the weapon on show again.</summary>
        public void Strike()
        {
            int slot = StrikeSlot(lobby.Choice);
            if (slot < 0 || _strike != null) return;
            _strike = StartCoroutine(Striking(slot));
        }

        IEnumerator Striking(int slot)
        {
            var input = lobby.preview.GetComponent<MechInput>();
            lobby.weapons.Select(slot);
            if (input != null) input.QueueMelee();
            float until = Time.time + 2.5f;
            // Wait for the swing to begin, then for it to end.
            while (!lobby.weapons.IsSwinging && Time.time < until) yield return null;
            while (lobby.weapons.IsSwinging && Time.time < until) yield return null;
            yield return new WaitForSeconds(0.25f);
            lobby.weapons.Select(lobby.ShownSlot);
            _strike = null;
        }

        /// <summary>Shows the mech as a plain model, or in its paint again.</summary>
        public void SetPlain(bool plain)
        {
            if (plain == Plain) return;
            if (plain) PutOnPlain();
            else TakeOffPlain();
            Plain = plain;
            if (plainButton != null) plainButton.On = plain;
            _viewsDueAt = Time.frameCount + 1;
        }

        void PutOnPlain()
        {
            if (plainMaterial == null) return;
            var parts = new List<Renderer>();
            foreach (Renderer part in lobby.preview.GetComponentsInChildren<Renderer>(true))
                if (part is MeshRenderer || part is SkinnedMeshRenderer) parts.Add(part);
            _parts = parts.ToArray();
            _paint = new Material[_parts.Length][];
            for (int i = 0; i < _parts.Length; i++)
            {
                _paint[i] = _parts[i].sharedMaterials;
                var plain = new Material[_paint[i].Length];
                for (int k = 0; k < plain.Length; k++) plain[k] = plainMaterial;
                _parts[i].sharedMaterials = plain;
            }
        }

        void TakeOffPlain()
        {
            for (int i = 0; i < _parts.Length; i++)
                if (_parts[i] != null) _parts[i].sharedMaterials = _paint[i];
            _parts = Array.Empty<Renderer>();
            _paint = Array.Empty<Material[]>();
        }

        /// <summary>
        /// Puts the paint back for as long as the mech is changed, so a new skin is put on the paint and not on
        /// the plain model, then shows the plain model again. Call before changing the mech, and
        /// <see cref="AfterChange"/> after.
        /// </summary>
        public void BeforeChange()
        {
            if (Plain) TakeOffPlain();
        }

        public void AfterChange()
        {
            if (Plain) PutOnPlain();
        }

        // ---- Pictures ----

        void LateUpdate()
        {
            if (Mathf.Abs(_focus - (_centred ? 1f : 0f)) > 0.0001f)
                _focus = Mathf.MoveTowards(_focus, _centred ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, focusSeconds));
            PlaceCamera();

            if (_portraitsDueAt >= 0 && Time.frameCount >= _portraitsDueAt)
            {
                _portraitsDueAt = -1;
                TakePortraits();
            }

            if (_viewsDueAt >= 0 && Time.frameCount >= _viewsDueAt)
            {
                _viewsDueAt = -1;
                TakeViews();
            }
        }

        /// <summary>Takes the front, side and back of the mech as it stands, without its pedestal.</summary>
        public void TakeViews()
        {
            if (lobby == null) return;
            Bounds bounds = MechBounds();
            using (new PedestalHidden(this))
                for (int i = 0; i < _viewTargets.Length && i < ViewYaws.Length; i++)
                    Snap(_viewTargets[i], bounds, ViewYaws[i], ViewPitch, 1f);
            ViewRounds++;
        }

        /// <summary>
        /// Pictures every character in the paint picked, holding its own weapon, in its own light. The mech on
        /// show puts on each in turn within the frame, so nothing of it is seen, and is the picked one again
        /// before the frame is drawn.
        /// </summary>
        public void TakePortraits()
        {
            if (lobby == null) return;
            MechLoadoutChoice picked = lobby.Choice;
            MechBodyEntry[] bodies = lobby.body.bodies;
            BeforeChange();
            using (new PedestalHidden(this))
                for (int i = 0; i < bodies.Length && i < _portraitTargets.Length; i++)
                {
                    MechLoadoutChoice choice = picked.Clone();
                    choice.body = bodies[i].id;
                    MechCharacters.Fit(choice);
                    lobby.preview.Apply(choice);
                    AfterChange();
                    LightStage(LookOf(choice.body));
                    Snap(_portraitTargets[i], MechBounds(), PortraitYaw, PortraitPitch, 0.98f);
                    portraits[i].enabled = true;
                    BeforeChange();
                }

            lobby.preview.Apply(picked);
            lobby.weapons.Select(lobby.ShownSlot);
            AfterChange();
            LightStage(LookOf(picked.body));
            _picturedSkin = picked.skin;
            PortraitRounds++;
        }

        /// <summary>Hides the pedestal while a picture is taken.</summary>
        readonly struct PedestalHidden : IDisposable
        {
            readonly MechShowcase _showcase;

            public PedestalHidden(MechShowcase showcase)
            {
                _showcase = showcase;
                Set(showcase.pedestalTops, false);
                Set(showcase.pedestalRims, false);
            }

            public void Dispose()
            {
                Set(_showcase.pedestalTops, true);
                Set(_showcase.pedestalRims, true);
            }

            static void Set(Renderer[] parts, bool on)
            {
                foreach (Renderer part in parts)
                    if (part != null) part.enabled = on;
            }
        }

        /// <summary>The box around everything of the mech that is drawn, its weapons included.</summary>
        Bounds MechBounds()
        {
            bool any = false;
            var bounds = new Bounds(lobby.turntable.position + Vector3.up, Vector3.one);
            foreach (Renderer part in lobby.preview.GetComponentsInChildren<Renderer>())
            {
                if (!part.enabled || !(part is MeshRenderer || part is SkinnedMeshRenderer)) continue;
                if (!any) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
                any = true;
            }

            return bounds;
        }

        /// <summary>
        /// Takes the mech from an angle around it (0 is its front, -90 its left) and a little above, so that it
        /// fills the picture, on nothing.
        /// </summary>
        void Snap(RenderTexture target, Bounds bounds, float yaw, float pitch, float pad)
        {
            float tangent = Mathf.Tan(_snap.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float height = bounds.size.y;
            float halfUp = height * 0.57f;
            float halfAcross = Mathf.Max(bounds.size.x, bounds.size.z) * 0.5f + height * 0.05f;
            float distance = Mathf.Max(halfUp, halfAcross) / tangent * pad;
            Quaternion facing = Quaternion.Euler(0f, lobby.turntable.eulerAngles.y, 0f);
            Vector3 direction = facing * Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            _snap.transform.SetPositionAndRotation(bounds.center + direction * distance,
                Quaternion.LookRotation(-direction, Vector3.up));
            _snap.targetTexture = target;
            _snap.Render();
            _snap.targetTexture = null;
        }
    }
}
