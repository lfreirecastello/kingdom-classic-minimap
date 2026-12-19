using System;
using System.IO;
using System.Linq;
using ClassicMinimap;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Tests
{
    private static int assertions;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }

    private static void Main(string[] args)
    {
        Exploration map = new Exploration(-1000f, 1000f);
        Check(map.Count == 0, "New world starts unexplored");
        map.Reveal(-10f, 10f);
        Check(map.IsRevealed(0f), "Starting area revealed");
        Check(!map.IsRevealed(-100f) && !map.IsRevealed(100f), "Distant landmarks hidden");
        int count = map.Count;
        map.Reveal(-10f, 10f);
        Check(map.Count == count, "Repeat exploration is idempotent");
        map.Reveal(95f, 120f);
        Check(map.IsRevealed(100f) && !map.IsRevealed(50f), "Separate revealed areas retain a gap");
        map.Reveal(-1500f, -990f);
        map.Reveal(990f, 1500f);
        Check(map.IsRevealed(-1000f) && map.IsRevealed(1000f), "Both map edges are revealable");
        Check(!map.IsRevealed(-1001f) && !map.IsRevealed(1001f), "Out-of-bounds markers are hidden");
        Check(map.Fraction(-1000f) == 0f && map.Fraction(1000f) == 1f && map.Fraction(0f) == .5f,
            "World coordinates normalize linearly");
        count = map.Count;
        map.Reveal(1100f, 1200f);
        map.Reveal(10f, -10f);
        Check(map.Count == count, "Invalid/fully outside intervals are ignored");
        Exploration decoded = Exploration.Decode(map.Left, map.Right, map.Encode());
        Check(decoded.Encode() == map.Encode(), "Encoded map round-trips exactly");

        var foundation = new MapMarker(0f, MarkerKind.Tower, MarkerState.Empty, 0, null);
        var queued = new MapMarker(0f, MarkerKind.Tower, MarkerState.Building, 3, null);
        var built = new MapMarker(0f, MarkerKind.Wall, MarkerState.Built, 4, null);
        Check(foundation.Level == 1 && foundation.StateAt(0) == MarkerState.Empty,
            "A level-zero site has one outline");
        Check(queued.StateAt(0) == MarkerState.Built && queued.StateAt(1) == MarkerState.Built &&
            queued.StateAt(2) == MarkerState.Building, "Queued upgrades show the target tier");
        Check(built.Height(14f) > queued.Height(14f), "Higher tiers increase stack height");
        var clustered = new MapMarker[] { foundation, queued, built,
            new MapMarker(0f, MarkerKind.Farm, MarkerState.Empty, 1, null),
            new MapMarker(0f, MarkerKind.Camp, MarkerState.Built, 1, "0"),
            new MapMarker(0f, MarkerKind.Shop, MarkerState.Built, 1, "A"),
            new MapMarker(1000f, MarkerKind.Portal, MarkerState.Built, 1, "P"),
            new MapMarker(-1000f, MarkerKind.Kingdom, MarkerState.Built, 1, "K") };
        var layout = new MarkerLayout(clustered, map, 320f, 14f);
        Check(layout.Items.Count == clustered.Length, "Crowded landmarks never disappear");
        Check(layout.Items.Where(item => item.Marker.X == 0f).Select(item => item.Lane).Distinct().Count() == 6,
            "Overlapping icons receive separate lanes");
        Check(layout.Items.All(item => Math.Abs(item.X - map.Fraction(item.Marker.X) * 320f) < .01f),
            "Collision handling preserves world position");
        Check(layout.Items.All(item => layout.LaneBottoms[item.Lane] + item.Marker.Height(14f) <= layout.Height),
            "Layout includes every stack's height");
        Check(layout.Items.Any(item => item.Marker.Kind == MarkerKind.Camp && item.Marker.Label == "0"),
            "An empty camp retains its zero count");
        Check(layout.Items.Any(item => item.Marker.Kind == MarkerKind.Shop && item.Marker.Label == "A"),
            "Shop role is retained");
        var emptyLayout = new MarkerLayout(new MapMarker[0], map, 320f, 14f);
        Check(emptyLayout.Items.Count == 0 && emptyLayout.Height >= 14f, "Empty map retains valid height");

        string gameSave = Path.Combine(args[0], "test-save.dat");
        string sidecar = gameSave + ".minimap";
        File.WriteAllText(gameSave, "campaign progress");
        string firstHash = MapStorage.Hash(gameSave);
        MapStorage.Write(sidecar, firstHash, map);
        Check(MapStorage.Read(sidecar, firstHash).Encode() == map.Encode(), "Sidecar reload restores exploration");
        map.Reveal(-50f, -30f);
        MapStorage.Write(sidecar, firstHash, map);
        Check(MapStorage.Read(sidecar, firstHash).Encode() == map.Encode(), "Existing sidecar can be replaced");
        File.WriteAllText(gameSave, "different campaign");
        Check(MapStorage.Read(sidecar, MapStorage.Hash(gameSave)) == null, "A different save cannot inherit old exploration");
        File.WriteAllText(sidecar, "broken");
        Check(MapStorage.Read(sidecar, firstHash) == null, "Invalid sidecar header is ignored");
        File.Delete(sidecar);
        Check(MapStorage.Read(sidecar, firstHash) == null, "Missing sidecar starts unexplored");

        using (var assembly = AssemblyDefinition.ReadAssembly(args[1]))
        {
            var module = assembly.MainModule;
            Check(module.RuntimeVersion == "v2.0.50727", "Patched assembly still targets legacy CLR");
            Check(module.AssemblyReferences.Count(r => r.Name == "ClassicMinimap") == 1, "Exactly one mod reference");
            Hook(module, "Loader", "Start", "NewLoader", false);
            Hook(module, "PersistentManager", "GetSave", "BeforeLoad", false);
            Hook(module, "PersistentManager", "Save", "AfterSave", true);
            Hook(module, "Managers", "OnLevelLoaded", "LevelReady", true);
            Hook(module, "Game", "Update", "Tick", false);
            Hook(module, "Game", "OnGUI", "Draw", false);
            var levelLoaded = module.GetType("Managers").Methods.Single(m => m.Name == "OnLevelLoaded");
            Check(levelLoaded.Body.Instructions.Where(i => i.OpCode == OpCodes.Leave || i.OpCode == OpCodes.Leave_S)
                .All(i => ((Instruction)i.Operand).OpCode == OpCodes.Call), "Manager exit branches still call the hook");
        }

        Console.WriteLine("PASS: " + assertions + " assertions");
    }

    private static void Hook(ModuleDefinition module, string type, string method, string hook, bool atExit)
    {
        var m = module.GetType(type).Methods.Single(candidate => candidate.Name == method);
        var calls = m.Body.Instructions.Where(i => i.OpCode == OpCodes.Call &&
            i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName == "ClassicMinimap.Minimap" &&
            ((MethodReference)i.Operand).Name == hook).ToList();
        Check(calls.Count == 1, type + "." + method + " has exactly one " + hook + " hook");
        if (atExit) Check(calls[0].Next.OpCode == OpCodes.Ret, "Postfix precedes return");
        else Check(m.Body.Instructions.IndexOf(calls[0]) <= 2,
            "Prefix executes before original method body");
    }
}
