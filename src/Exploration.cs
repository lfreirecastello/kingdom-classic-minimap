using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace ClassicMinimap
{
    public sealed class Exploration
    {
        public const int CellCount = 1024;
        private readonly bool[] cells = new bool[CellCount];
        public readonly float Left;
        public readonly float Right;

        public Exploration(float left, float right)
        {
            if (float.IsNaN(left) || float.IsNaN(right) || float.IsInfinity(left) ||
                float.IsInfinity(right) || right <= left)
                throw new ArgumentException("Invalid world bounds.");
            Left = left;
            Right = right;
        }

        public float Fraction(float x)
        {
            return Math.Max(0f, Math.Min(1f, (x - Left) / (Right - Left)));
        }

        private int Cell(float x)
        {
            return Math.Min(CellCount - 1, (int)(Fraction(x) * CellCount));
        }

        public void Reveal(float from, float to)
        {
            if (float.IsNaN(from) || float.IsNaN(to) || to < Left || from > Right || from > to)
                return;
            int end = Cell(to);
            for (int i = Cell(from); i <= end; i++) cells[i] = true;
        }

        public bool IsRevealed(float x)
        {
            return !float.IsNaN(x) && x >= Left && x <= Right && cells[Cell(x)];
        }

        public bool IsCellRevealed(int index)
        {
            return cells[index];
        }

        public int Count
        {
            get
            {
                int count = 0;
                foreach (bool cell in cells) if (cell) count++;
                return count;
            }
        }

        public string Encode()
        {
            char[] result = new char[CellCount];
            for (int i = 0; i < cells.Length; i++) result[i] = cells[i] ? '1' : '0';
            return new string(result);
        }

        public static Exploration Decode(float left, float right, string encoded)
        {
            if (encoded == null || encoded.Length != CellCount) throw new FormatException("Invalid exploration data.");
            Exploration result = new Exploration(left, right);
            for (int i = 0; i < encoded.Length; i++)
            {
                if (encoded[i] != '0' && encoded[i] != '1') throw new FormatException("Invalid exploration cell.");
                result.cells[i] = encoded[i] == '1';
            }
            return result;
        }
    }

    public static class MapStorage
    {
        public static string Hash(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(stream));
        }

        public static void Write(string sidecar, string saveHash, Exploration map)
        {
            string temporary = sidecar + ".tmp";
            string[] lines = {
                "ClassicMinimap 1", saveHash,
                map.Left.ToString("R", CultureInfo.InvariantCulture),
                map.Right.ToString("R", CultureInfo.InvariantCulture),
                map.Encode()
            };
            File.WriteAllLines(temporary, lines);
            if (File.Exists(sidecar)) File.Replace(temporary, sidecar, null);
            else File.Move(temporary, sidecar);
        }

        public static Exploration Read(string sidecar, string saveHash)
        {
            if (!File.Exists(sidecar)) return null;
            string[] lines = File.ReadAllLines(sidecar);
            if (lines.Length != 5 || lines[0] != "ClassicMinimap 1" || lines[1] != saveHash)
                return null;
            return Exploration.Decode(
                float.Parse(lines[2], CultureInfo.InvariantCulture),
                float.Parse(lines[3], CultureInfo.InvariantCulture), lines[4]);
        }
    }
}
