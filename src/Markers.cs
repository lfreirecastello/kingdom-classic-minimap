using System;
using System.Collections.Generic;

namespace ClassicMinimap
{
    public enum MarkerKind { Kingdom, Tower, Wall, Farm, Shop, Camp, Portal, Merchant, Chest }
    public enum MarkerState { Empty, Building, Built }

    public struct MapMarker
    {
        public readonly float X;
        public readonly MarkerKind Kind;
        public readonly MarkerState State;
        public readonly int Level;
        public readonly string Label;

        public MapMarker(float x, MarkerKind kind, MarkerState state, int level, string label)
        {
            X = x;
            Kind = kind;
            State = state;
            Level = Math.Max(1, level);
            Label = label;
        }

        public bool IsStructure
        {
            get { return Kind == MarkerKind.Tower || Kind == MarkerKind.Wall || Kind == MarkerKind.Farm; }
        }

        public MarkerState StateAt(int tier)
        {
            if (State == MarkerState.Building && tier < Level - 1) return MarkerState.Built;
            return State;
        }

        public float Height(float iconSize)
        {
            return IsStructure ? Level * StackStep(iconSize) - 1f : iconSize;
        }

        public static float BlockSize(float iconSize) { return iconSize * .67f; }
        public static float StackStep(float iconSize) { return BlockSize(iconSize) + 1f; }
    }

    public struct PlacedMarker
    {
        public readonly MapMarker Marker;
        public readonly float X;
        public readonly int Lane;

        public PlacedMarker(MapMarker marker, float x, int lane)
        {
            Marker = marker;
            X = x;
            Lane = lane;
        }
    }

    // Interval packing keeps the exact world X coordinate and creates lanes
    // instead of discarding icons when their horizontal extents overlap.
    public sealed class MarkerLayout
    {
        public readonly List<PlacedMarker> Items = new List<PlacedMarker>();
        public readonly List<float> LaneBottoms = new List<float>();
        public readonly float IconSize;
        public readonly float Height;

        public MarkerLayout(IEnumerable<MapMarker> markers, Exploration map, float trackWidth, float iconSize)
        {
            IconSize = iconSize;
            var ordered = new List<MapMarker>(markers);
            ordered.Sort(delegate(MapMarker a, MapMarker b)
            {
                int position = a.X.CompareTo(b.X);
                if (position != 0) return position;
                int kind = a.Kind.CompareTo(b.Kind);
                if (kind != 0) return kind;
                return String.CompareOrdinal(a.Label, b.Label);
            });
            var laneEnds = new List<float>();
            var laneHeights = new List<float>();
            foreach (MapMarker marker in ordered)
            {
                float pixel = map.Fraction(marker.X) * trackWidth;
                float markerWidth = marker.IsStructure ? MapMarker.BlockSize(iconSize) : iconSize;
                float left = pixel - markerWidth / 2f;
                float right = pixel + markerWidth / 2f;
                int lane = 0;
                while (lane < laneEnds.Count && left < laneEnds[lane] + 2f) lane++;
                if (lane == laneEnds.Count)
                {
                    laneEnds.Add(right);
                    laneHeights.Add(marker.Height(iconSize));
                }
                else
                {
                    laneEnds[lane] = right;
                    laneHeights[lane] = Math.Max(laneHeights[lane], marker.Height(iconSize));
                }
                Items.Add(new PlacedMarker(marker, pixel, lane));
            }

            float bottom = 0f;
            foreach (float height in laneHeights)
            {
                LaneBottoms.Add(bottom);
                bottom += height + 3f;
            }
            Height = Math.Max(iconSize, bottom);
        }
    }
}
