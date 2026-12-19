using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ClassicMinimap
{
    public static class Minimap
    {
        private static readonly List<MapMarker> markers = new List<MapMarker>();
        private static MarkerLayout layout;
        private static float layoutWidth;
        private static float layoutHeightLimit;
        private static Exploration map;
        private static Exploration pendingMap;
        private static Loader loader;
        private static float nextScan;
        private static float lastX;
        private static float lastSample;
        private static bool sampled;
        private static bool visible = true;
        private static bool ready;
        private static bool failed;
        private static bool configured;
        private static float width = 380f;
        private static float opacity = .88f;
        private static GUIStyle titleStyle;
        private static GUIStyle iconStyle;
        private static GUIStyle legendStyle;
        private static readonly Color gold = new Color(.99f, .79f, .36f);
        private static readonly Color sage = new Color(.60f, .78f, .56f);
        private static readonly Color stone = new Color(.74f, .80f, .84f);
        private static readonly Color purple = new Color(.83f, .59f, .96f);
        private static readonly Color towerColor = new Color(.98f, .35f, .35f);
        private static readonly Color wallColor = new Color(.38f, .86f, .48f);
        private static readonly Color farmColor = new Color(1f, .84f, .32f);
        private static readonly Color shopColor = new Color(.35f, .68f, 1f);
        private static readonly Color merchantColor = new Color(.37f, .87f, .9f);
        private static readonly Color panelInk = new Color(.055f, .075f, .095f);
        private static readonly Color campColor = new Color(.96f, .96f, .91f);
        private const float LegendHeight = 60f;
        // Five rows of three pixels, baked into the badge instead of relying
        // on the platform font's baseline and padding.
        private static readonly string[] campDigits = {
            "111101101101111", "010110010010111", "111001111100111",
            "111001111001111", "101101111001001", "111100111001111",
            "111100111101111", "111001010010010", "111101111101111",
            "111101111001111"
        };

        public static void NewLoader()
        {
            pendingMap = null;
            map = null;
            loader = null;
            ready = false;
            markers.Clear();
            layout = null;
        }

        public static void BeforeLoad(string path)
        {
            pendingMap = null;
            ready = false;
            try
            {
                if (File.Exists(path)) pendingMap = MapStorage.Read(path + ".minimap", MapStorage.Hash(path));
            }
            catch (Exception error) { Debug.LogWarning("[ClassicMinimap] Load: " + error.Message); }
        }

        public static void AfterSave(string path)
        {
            try
            {
                if (map == null || !ready) return;
                if (File.Exists(path)) MapStorage.Write(path + ".minimap", MapStorage.Hash(path), map);
            }
            catch (Exception error) { Debug.LogWarning("[ClassicMinimap] Save: " + error.Message); }
        }

        public static void LevelReady()
        {
            try
            {
                // The main scene can be ready while the loader is still fading out.
                loader = Object.FindObjectOfType<Loader>();
                ready = true;
                failed = false;
                map = null;
                nextScan = 0f;
                sampled = false;
                markers.Clear();
                layout = null;
                ReadConfig();
                Debug.Log("[ClassicMinimap] Level ready");
            }
            catch (Exception error) { Fail(error); }
        }

        private static void ReadConfig()
        {
            if (configured) return;
            configured = true;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "classic-minimap.cfg");
                if (!File.Exists(path))
                    File.WriteAllText(path, "# Minimap width at 1080p (340-760) and opacity (0.3-1)\nwidth=380\nopacity=0.88\n");
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] parts = line.Split('=');
                    float value;
                    if (parts.Length != 2 || !float.TryParse(parts[1], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out value) || float.IsNaN(value) || float.IsInfinity(value))
                        continue;
                    if (parts[0].Trim() == "width") width = Mathf.Clamp(value, 340f, 760f);
                    if (parts[0].Trim() == "opacity") opacity = Mathf.Clamp(value, .3f, 1f);
                }
            }
            catch (Exception error) { Debug.LogWarning("[ClassicMinimap] Config: " + error.Message); }
        }

        private static bool InGame()
        {
            return ready && !failed && loader == null && Managers.game != null && Managers.kingdom != null &&
                Managers.kingdom.player != null && Managers.world != null &&
                Managers.game.gameState == Game.GameState.Game && Managers.game.menuState == Game.MenuState.None &&
                (Managers.saves == null || !Managers.saves.isLoading);
        }

        private static void Fail(Exception error)
        {
            if (!failed) Debug.LogWarning("[ClassicMinimap] Disabled for this level: " + error);
            failed = true;
        }

        public static void Tick()
        {
            try
            {
                if (!InGame()) { sampled = false; return; }
                if (Input.GetKeyDown(KeyCode.F8)) visible = !visible;
                float now = Time.realtimeSinceStartup;
                var bounds = Managers.world.worldBounds;
                if (bounds == null || bounds.right <= bounds.left) return;
                if (map == null)
                {
                    map = pendingMap != null && Math.Abs(pendingMap.Left - bounds.left) < .01f &&
                        Math.Abs(pendingMap.Right - bounds.right) < .01f
                        ? pendingMap : new Exploration(bounds.left, bounds.right);
                    pendingMap = null;
                }
                float x = Managers.kingdom.player.transform.position.x;
                Camera camera = Camera.main;
                float radius = camera != null && camera.orthographic
                    ? Mathf.Clamp(camera.orthographicSize * camera.aspect, 5f, 30f) : 10f;
                map.Reveal(x - radius, x + radius);
                if (sampled && now - lastSample < .5f && Mathf.Abs(x - lastX) <= radius * 2f)
                    map.Reveal(Mathf.Min(x, lastX) - radius, Mathf.Max(x, lastX) + radius);
                lastX = x;
                lastSample = now;
                sampled = true;

#if MINIMAP_LIVE_TEST
                LiveMarkerTest.Tick(map);
#endif
                if (now >= nextScan)
                {
                    nextScan = now + 1f;
                    RefreshMarkers();
                }
            }
            catch (Exception error) { Fail(error); }
        }

        private static void RefreshMarkers()
        {
            new SceneMarkers(map, markers).Collect();
            layout = null;
        }

        private static Color MarkerColor(MarkerKind kind)
        {
            switch (kind)
            {
                case MarkerKind.Tower: return towerColor;
                case MarkerKind.Wall: return wallColor;
                case MarkerKind.Farm: return farmColor;
                case MarkerKind.Shop: return shopColor;
                case MarkerKind.Camp: return campColor;
                case MarkerKind.Portal: return purple;
                case MarkerKind.Merchant: return merchantColor;
                default: return gold;
            }
        }

        private static MarkerLayout GetLayout(float trackWidth, float heightLimit)
        {
            if (layout != null && Mathf.Abs(layoutWidth - trackWidth) < .01f &&
                Mathf.Abs(layoutHeightLimit - heightLimit) < .01f) return layout;
            layoutWidth = trackWidth;
            layoutHeightLimit = heightLimit;
            float size = 14f;
            layout = new MarkerLayout(markers, map, trackWidth, size);
            // Keep the panel compact when the kingdom becomes crowded. No
            // markers are removed, even on narrow displays.
            while (size > 10f && layout.Height > heightLimit)
            {
                size -= 1f;
                layout = new MarkerLayout(markers, map, trackWidth, size);
            }
            return layout;
        }

        private static void Square(Rect rect, Color color, MarkerState state)
        {
            Fill(rect, color);
            if (state == MarkerState.Built) return;
            Rect inside = new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width - 3f, rect.height - 3f);
            Fill(inside, panelInk);
            if (state == MarkerState.Building)
            {
                Fill(new Rect(inside.x, inside.y, inside.width / 2f, inside.height), color);
                for (float y = inside.y + 1f; y < inside.y + inside.height - .5f; y += 3f)
                    Fill(new Rect(inside.x + inside.width * .72f, y, 1f, 1f), color);
            }
        }

        private static void DrawMarker(MapMarker marker, float centerX, float bottom, float size)
        {
            Color color = MarkerColor(marker.Kind);
            if (marker.IsStructure)
            {
                float block = MapMarker.BlockSize(size);
                for (int tier = 0; tier < marker.Level; tier++)
                {
                    float top = bottom - block - tier * MapMarker.StackStep(size);
                    Square(new Rect(centerX - block / 2f, top, block, block), color, marker.StateAt(tier));
                }
                return;
            }

            Rect rect = new Rect(centerX - size / 2f, bottom - size, size, size);
            if (marker.Kind == MarkerKind.Camp)
            {
                // Draw the count directly into the white square, including
                // when dense layouts reduce the badge size.
                Fill(rect, color);
                DrawCampCount(rect, marker.Label);
            }
            else if (marker.Kind == MarkerKind.Shop)
            {
                Square(rect, color, marker.State);
                iconStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * .72f));
                Text(rect, marker.Label, iconStyle, marker.State == MarkerState.Built ? panelInk : Color.white);
            }
            else if (marker.Kind == MarkerKind.Merchant)
            {
                for (int line = -2; line <= 2; line++)
                {
                    float width = (3 - Math.Abs(line)) * size / 3f;
                    Fill(new Rect(centerX - width / 2f, bottom - size / 2f + line * size / 5f,
                        width, size / 5f), color);
                }
            }
            else if (marker.Kind == MarkerKind.Chest)
            {
                Fill(new Rect(centerX - size * .29f, rect.y + size * .1f, size * .58f, size * .8f), color);
                Fill(new Rect(centerX - size * .40f, rect.y + size * .28f, size * .8f, size * .44f), color);
                Fill(new Rect(centerX - size * .17f, rect.y + size * .24f, size * .13f, size * .52f),
                    new Color(.59f, .39f, .12f));
            }
            else
            {
                iconStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * .9f));
                Text(rect, marker.Label, iconStyle, color);
            }
        }

        private static void DrawCampCount(Rect badge, string count)
        {
            if (String.IsNullOrEmpty(count)) return;
            int columns = count.Length * 4 - 1;
            float pixel = Mathf.Min((badge.height - 3f) / 5f, (badge.width - 3f) / columns);
            if (pixel >= 1f) pixel = Mathf.Floor(pixel);
            float left = badge.x + (badge.width - columns * pixel) / 2f;
            float top = badge.y + (badge.height - 5f * pixel) / 2f;
            for (int digit = 0; digit < count.Length; digit++)
            {
                int value = count[digit] - '0';
                if (value < 0 || value >= campDigits.Length) continue;
                string glyph = campDigits[value];
                for (int row = 0; row < 5; row++)
                    for (int column = 0; column < 3; column++)
                        if (glyph[row * 3 + column] == '1')
                            Fill(new Rect(left + (digit * 4 + column) * pixel, top + row * pixel,
                                pixel, pixel), panelInk);
            }
        }

        private static void LegendItem(float x, float y, float slotWidth, MarkerKind kind,
            string iconLabel, string caption)
        {
            DrawMarker(new MapMarker(0f, kind, MarkerState.Built, 1, iconLabel), x + 7f, y + 13f, 12f);
            Text(new Rect(x + 15f, y, slotWidth - 15f, 14f), caption, legendStyle, stone);
        }

        private static void StateLegend(float x, float y, float width, MarkerState state, string caption)
        {
            Square(new Rect(x, y + 2f, 10f, 10f), campColor, state);
            Text(new Rect(x + 13f, y, width - 13f, 14f), caption, legendStyle, stone);
        }

        private static void DrawLegend(float left, float y, float width)
        {
            float quarter = width / 4f;
            LegendItem(left, y, quarter, MarkerKind.Tower, null, "Tower");
            LegendItem(left + quarter, y, quarter, MarkerKind.Wall, null, "Wall");
            LegendItem(left + quarter * 2f, y, quarter, MarkerKind.Farm, null, "Farm");
            LegendItem(left + quarter * 3f, y, quarter, MarkerKind.Shop, "A", "Shop");
            float fifth = width / 5f;
            LegendItem(left, y + 15f, fifth, MarkerKind.Kingdom, "K", "Castle");
            LegendItem(left + fifth, y + 15f, fifth, MarkerKind.Camp, "2", "Camp");
            LegendItem(left + fifth * 2f, y + 15f, fifth, MarkerKind.Portal, "P", "Portal");
            LegendItem(left + fifth * 3f, y + 15f, fifth, MarkerKind.Merchant, null, "Merchant");
            LegendItem(left + fifth * 4f, y + 15f, fifth, MarkerKind.Chest, null, "Chest");
            StateLegend(left, y + 30f, quarter, MarkerState.Empty, "Site / wreck");
            StateLegend(left + quarter, y + 30f, quarter, MarkerState.Building, "Queued");
            StateLegend(left + quarter * 2f, y + 30f, quarter, MarkerState.Built, "Built");
            Text(new Rect(left + quarter * 3f, y + 30f, quarter, 14f), "F8 Hide", legendStyle, stone);
            Text(new Rect(left, y + 45f, width, 14f),
                "A Archer  B Builder  F Farmer  S Shield  C Catapult", legendStyle, stone);
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        private static void Text(Rect rect, string value, GUIStyle style, Color color)
        {
            GUI.color = color;
            GUI.Label(rect, value, style);
        }

        private static GUIStyle Style(int size, TextAnchor alignment)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = size;
            style.padding = new RectOffset(0, 0, 0, 0);
            style.margin = new RectOffset(0, 0, 0, 0);
            style.alignment = alignment;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = Color.white;
            return style;
        }

        public static void Draw()
        {
            try
            {
                if (!visible || !InGame() || map == null || Event.current.type != EventType.Repaint) return;
                Color previousColor = GUI.color;
                Matrix4x4 previousMatrix = GUI.matrix;
                int previousDepth = GUI.depth;
                try
                {
                    float scale = Mathf.Clamp(Screen.height / 1080f, .90f, 1.6f);
                    float w = Mathf.Min(width, Screen.width / scale - 24f);
                    GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
                    GUI.depth = -1000;
                    if (titleStyle == null)
                    {
                        titleStyle = Style(14, TextAnchor.MiddleLeft);
                        iconStyle = Style(12, TextAnchor.MiddleCenter);
                        legendStyle = Style(10, TextAnchor.MiddleLeft);
                    }
                    float x = 12f, y = 12f;
                    float left = x + 10f, trackWidth = w - 20f;
                    MarkerLayout current = GetLayout(trackWidth, Screen.height / scale * .38f);
                    float trackY = y + 29f + current.Height + 4f;
                    Rect track = new Rect(left, trackY, trackWidth, 8f);
                    float legendY = track.y + track.height + 9f;
                    float panelHeight = legendY - y + LegendHeight + 5f;
                    Fill(new Rect(x, y, w, panelHeight), new Color(panelInk.r, panelInk.g, panelInk.b, opacity));
                    Fill(new Rect(x, y, w, 1f), new Color(.82f, .66f, .36f, opacity));
                    Text(new Rect(left, y + 4f, w - 20f, 19f), "KINGDOM  •  " +
                        (map.Count * 100 / Exploration.CellCount) + "% explored", titleStyle, gold);
                    Fill(track, new Color(.24f, .25f, .29f, opacity));
                    int start = -1;
                    for (int i = 0; i <= Exploration.CellCount; i++)
                    {
                        bool revealed = i < Exploration.CellCount && map.IsCellRevealed(i);
                        if (revealed && start < 0) start = i;
                        if (!revealed && start >= 0)
                        {
                            Fill(new Rect(left + trackWidth * start / Exploration.CellCount, track.y,
                                trackWidth * (i - start) / Exploration.CellCount, track.height), sage);
                            start = -1;
                        }
                    }
                    // Draw stems first so they cannot obscure higher or lower icons.
                    foreach (PlacedMarker placed in current.Items)
                    {
                        float markerX = left + placed.X;
                        float bottom = track.y - 4f - current.LaneBottoms[placed.Lane];
                        Color color = MarkerColor(placed.Marker.Kind);
                        color.a = .40f;
                        Fill(new Rect(markerX - .5f, bottom, 1f, track.y - bottom), color);
                    }
                    foreach (PlacedMarker placed in current.Items)
                    {
                        float bottom = track.y - 4f - current.LaneBottoms[placed.Lane];
                        DrawMarker(placed.Marker, left + placed.X, bottom, current.IconSize);
                    }
                    float playerX = left + map.Fraction(lastX) * trackWidth;
                    Fill(new Rect(playerX - 1f, track.y - 3f, 3f, track.height + 9f), gold);
                    Fill(new Rect(playerX - 3f, track.y + track.height + 3f, 7f, 3f), gold);
                    DrawLegend(left, legendY, trackWidth);
                }
                finally
                {
                    GUI.color = previousColor;
                    GUI.matrix = previousMatrix;
                    GUI.depth = previousDepth;
                }
            }
            catch (Exception error) { Fail(error); }
        }
    }
}
