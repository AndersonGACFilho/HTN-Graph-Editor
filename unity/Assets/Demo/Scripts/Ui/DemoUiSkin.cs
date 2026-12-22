namespace HtnGraph.Demo.Ui
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// IMGUI look of the demo: translucent navy panels with a cyan rim and cut corners, upper-case header strips,
    /// yellow highlights and key caps. Textures are generated, so the demo ships no UI art.
    /// </summary>
    public sealed class DemoUiSkin : IDisposable
    {
        /// <summary>Highlight for current items and key words.</summary>
        public const string Yellow = "#ffd24a";

        /// <summary>Warnings and unmet conditions.</summary>
        public const string Orange = "#ff9b3d";

        /// <summary>Dimmed text.</summary>
        public const string Dim = "#7f9bb0";

        /// <summary>Done or satisfied items.</summary>
        public const string Green = "#7dffb0";

        private static readonly Color Rim = new Color(0.3f, 0.92f, 1f, 1f);
        private static readonly Color Fill = new Color(0.03f, 0.09f, 0.17f, 0.86f);
        private static readonly Color HeaderFill = new Color(0.07f, 0.45f, 0.62f, 0.95f);
        private static readonly Color TagFill = new Color(0.03f, 0.09f, 0.17f, 0.78f);
        private static readonly Color KeyFill = new Color(0.05f, 0.16f, 0.27f, 0.95f);
        private static readonly Color Text = new Color(0.85f, 0.96f, 1f, 1f);

        private readonly List<Texture2D> _textures = new List<Texture2D>();

        /// <summary>Creates the styles; call from OnGUI.</summary>
        public DemoUiSkin()
        {
            Panel = new GUIStyle(GUI.skin.box)
            {
                normal = { background = Make(Fill, Rim, 2, 9), textColor = Text },
                border = new RectOffset(12, 12, 12, 12),
                padding = new RectOffset(14, 14, 12, 12),
            };
            Header = new GUIStyle(GUI.skin.label)
            {
                normal = { background = Make(HeaderFill, Rim, 1, 6), textColor = Color.white },
                border = new RectOffset(8, 8, 8, 8),
                padding = new RectOffset(10, 10, 3, 3),
                margin = new RectOffset(0, 0, 8, 4),
                fontSize = 12,
                fontStyle = FontStyle.Bold,
            };
            Title = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, richText = true, normal = { textColor = Color.white } };
            Body = new GUIStyle(GUI.skin.label) { fontSize = 12, richText = true, wordWrap = true, normal = { textColor = Text } };
            Tag = new GUIStyle(GUI.skin.box)
            {
                normal = { background = Make(TagFill, Rim, 1, 5), textColor = Text },
                border = new RectOffset(7, 7, 7, 7),
                padding = new RectOffset(7, 7, 2, 2),
                fontSize = 11,
                richText = true,
                alignment = TextAnchor.MiddleCenter,
            };
            Key = new GUIStyle(GUI.skin.box)
            {
                normal = { background = Make(KeyFill, Rim, 1, 4), textColor = new Color(1f, 0.82f, 0.29f) },
                border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(6, 6, 2, 2),
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
        }

        /// <summary>Background of a panel or card.</summary>
        public GUIStyle Panel { get; }

        /// <summary>Upper-case section strip.</summary>
        public GUIStyle Header { get; }

        /// <summary>Large title text.</summary>
        public GUIStyle Title { get; }

        /// <summary>Rich body text.</summary>
        public GUIStyle Body { get; }

        /// <summary>Small floating tag above a robot.</summary>
        public GUIStyle Tag { get; }

        /// <summary>Key cap of a control prompt.</summary>
        public GUIStyle Key { get; }

        /// <summary>Wraps text in a rich-text color.</summary>
        /// <param name="color">Hex color, such as <see cref="Yellow"/>.</param>
        /// <param name="text">The text.</param>
        /// <returns>Rich text.</returns>
        public static string Paint(string color, string text)
        {
            return "<color=" + color + ">" + text + "</color>";
        }

        /// <summary>Draws a section strip inside a layout area.</summary>
        /// <param name="title">Section title, written in upper case.</param>
        public void Section(string title)
        {
            GUILayout.Label(title.ToUpperInvariant(), Header);
        }

        /// <summary>Draws a key cap followed by what it does, inside a layout area.</summary>
        /// <param name="key">Key name.</param>
        /// <param name="action">What the key does.</param>
        public void Prompt(string key, string action)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(key, Key, GUILayout.MinWidth(46f));
            GUILayout.Label(action, Body);
            GUILayout.EndHorizontal();
        }

        /// <summary>Destroys the generated textures.</summary>
        public void Dispose()
        {
            foreach (var texture in _textures)
            {
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }

            _textures.Clear();
        }

        private Texture2D Make(Color fill, Color rim, int rimWidth, int cut)
        {
            const int Size = 32;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    // Cut the top-left and bottom-right corners; texture rows start at the bottom.
                    var topLeft = x + (Size - 1 - y);
                    var bottomRight = (Size - 1 - x) + y;
                    var corner = Mathf.Min(topLeft, bottomRight);
                    var edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(Size - 1 - x, Size - 1 - y));
                    if (corner < cut)
                    {
                        pixels[(y * Size) + x] = Color.clear;
                    }
                    else if (edge < rimWidth || corner < cut + rimWidth + 1)
                    {
                        pixels[(y * Size) + x] = rim;
                    }
                    else
                    {
                        pixels[(y * Size) + x] = fill;
                    }
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            _textures.Add(texture);
            return texture;
        }
    }
}
