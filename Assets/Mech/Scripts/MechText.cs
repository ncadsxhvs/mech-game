using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace Mech
{
    /// <summary>
    /// The words on screen, in the language the pilot picked. The game is written in English: every piece of
    /// text is looked up by its English wording, and comes back unchanged if the language is English or has no
    /// wording of its own for it. The Chinese wordings are in MechTextChinese.cs.
    /// </summary>
    public static partial class MechText
    {
        public const string English = "en";
        public const string Chinese = "zh";

        /// <summary>The languages on offer, in the order the settings screen steps through them.</summary>
        public static readonly string[] Languages = { English, Chinese };

        /// <summary>
        /// Set to put one language in force whatever the pilot picked. The scene builders set it to English,
        /// so what they write into the scenes is always the English wording.
        /// </summary>
        public static string Forced;

        /// <summary>The language in force.</summary>
        public static string Language => Forced ?? MechSettings.Data.language;

        /// <summary>What a language calls itself, so it can be found by someone who cannot read the one in force.</summary>
        public static string OwnName(string language) => language == Chinese ? "中文" : "ENGLISH";

        /// <summary>The language after the one in force.</summary>
        public static string Next()
        {
            int at = Array.IndexOf(Languages, Language);
            return Languages[(at + 1) % Languages.Length];
        }

        /// <summary>A piece of text in the language in force. Capitals in the English do not matter.</summary>
        public static string T(string english) => In(Language, english);

        /// <summary>A piece of text with numbers or names put in, written as for string.Format.</summary>
        public static string F(string english, params object[] values) => string.Format(T(english), values);

        /// <summary>A piece of text in a given language.</summary>
        public static string In(string language, string english)
        {
            if (string.IsNullOrEmpty(english) || language != Chinese) return english;
            return ChineseWords.TryGetValue(english, out string words) ? words : english;
        }

        /// <summary>Whether a language has its own wording for a piece of text.</summary>
        public static bool Has(string language, string english) =>
            language == English || (language == Chinese && ChineseWords.ContainsKey(english));
    }

    /// <summary>
    /// The game's lettering has no Chinese characters, so a Chinese font stands behind it: any character the
    /// first font lacks is drawn from this one. Its atlas is filled as characters are first shown, and is
    /// made anew each run, so nothing in the project changes when the game is played in the editor.
    /// </summary>
    public static class MechFonts
    {
        public const string ChineseFontPath = "Fonts/NotoSansSC-Regular";
        const string AssetName = "NotoSansSC Runtime";

        /// <summary>The heavy serif face the character page writes its names in. It carries only the
        /// characters the game can show (see Art/Fonts/subset_display_font.py).</summary>
        public const string DisplayFontPath = "Fonts/NotoSerifSC-Black";
        const string DisplayAssetName = "NotoSerifSC Black Runtime";
        static TMP_FontAsset s_Display;

        /// <summary>
        /// The character page's face for names, made the first time it is asked for. A character it lacks is
        /// drawn from the Chinese font. Null if the font is missing.
        /// </summary>
        public static TMP_FontAsset Display
        {
            get
            {
                if (s_Display != null) return s_Display;
                var source = Resources.Load<Font>(DisplayFontPath);
                if (source == null)
                {
                    Debug.LogError($"The display font is missing from Resources/{DisplayFontPath}.");
                    return null;
                }

                s_Display = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                if (s_Display == null) return null;
                s_Display.name = DisplayAssetName;
                s_Display.hideFlags = HideFlags.DontSave;
                // The serif asks for a much taller line than the game's lettering. Given the game's line, a title
                // takes the same room whatever face it is set in.
                FitToLettering(s_Display);
                s_Display.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (ChineseFont != null) s_Display.fallbackFontAssetTable.Add(ChineseFont);
                return s_Display;
            }
        }

        /// <summary>Gives a face the line of the game's lettering, scaled to its own size.</summary>
        static void FitToLettering(TMP_FontAsset face)
        {
            TMP_FontAsset lettering = TMP_Settings.defaultFontAsset;
            if (face == null || lettering == null || lettering.faceInfo.pointSize <= 0f) return;
            FaceInfo own = face.faceInfo;
            FaceInfo theirs = lettering.faceInfo;
            float scale = own.pointSize / theirs.pointSize;
            own.ascentLine = theirs.ascentLine * scale;
            own.descentLine = theirs.descentLine * scale;
            own.lineHeight = theirs.lineHeight * scale;
            face.faceInfo = own;
        }

        /// <summary>The Chinese font standing behind the game's lettering, once it is in place.</summary>
        public static TMP_FontAsset ChineseFont { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null) return;
            // One left over from an earlier run in the editor is gone or stale.
            fallbacks.RemoveAll(font => font == null || font.name == AssetName);

            var source = Resources.Load<Font>(ChineseFontPath);
            if (source == null)
            {
                Debug.LogError($"The Chinese font is missing from Resources/{ChineseFontPath}.");
                return;
            }

            ChineseFont = TMP_FontAsset.CreateFontAsset(source, 70, 7, GlyphRenderMode.SDFAA, 2048, 2048);
            if (ChineseFont == null)
            {
                Debug.LogError("The Chinese font could not be read.");
                return;
            }

            // The Chinese font asks for a much taller line than the game's lettering. Its characters fit the
            // game's line, so it is given that line, and a label takes the same room in either language.
            FitToLettering(ChineseFont);

            ChineseFont.name = AssetName;
            ChineseFont.hideFlags = HideFlags.DontSave;
            fallbacks.Add(ChineseFont);
            Application.quitting -= Remove;
            Application.quitting += Remove;
        }

        /// <summary>Leaves the project's text settings as they were found.</summary>
        static void Remove()
        {
            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks != null) fallbacks.RemoveAll(font => font == null || font == ChineseFont);
            if (ChineseFont != null) UnityEngine.Object.Destroy(ChineseFont);
            ChineseFont = null;
            if (s_Display != null) UnityEngine.Object.Destroy(s_Display);
            s_Display = null;
        }
    }
}
