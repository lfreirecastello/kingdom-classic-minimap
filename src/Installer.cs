using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Installer
{
    private const string PluginName = "ClassicMinimap.dll";
    private const string StateName = "ClassicMinimap.install-state";

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length != 2 || (args[0] != "install" && args[0] != "uninstall" && args[0] != "verify"))
                throw new ArgumentException("Usage: ClassicMinimapInstaller install|uninstall|verify <Kingdom game directory>");
            string managed = Path.Combine(Path.GetFullPath(args[1]), "Kingdom_Data", "Managed");
            string game = Path.Combine(managed, "Assembly-CSharp.dll");
            if (!File.Exists(game) || !File.Exists(Path.Combine(managed, "UnityEngine.dll")))
                throw new IOException("Expected Kingdom Classic game files at " + managed);
            if (args[0] != "verify")
                foreach (Process process in Process.GetProcesses())
                    using (process)
                        if (process.ProcessName.Equals("Kingdom", StringComparison.OrdinalIgnoreCase) ||
                            process.ProcessName.Equals("Kingdom.x86", StringComparison.OrdinalIgnoreCase) ||
                            process.ProcessName.Equals("Kingdom.exe", StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Close Kingdom Classic before changing its files.");
            using (FileStream mutex = new FileStream(Path.Combine(managed, StateName + ".lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                if (args[0] == "install") Install(managed, game);
                else if (args[0] == "uninstall") Uninstall(managed, game);
                else Verify(managed, game);
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Classic Minimap: " + error.Message);
            return 1;
        }
    }

    private static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return Convert.ToBase64String(sha.ComputeHash(stream));
    }

    private static bool Matches(string path, string hash)
    {
        return File.Exists(path) && Hash(path) == hash;
    }

    private static void ReplaceWith(string source, string target)
    {
        string temporary = target + ".classic-minimap.next";
        File.Copy(source, temporary, true);
        if (File.Exists(target)) File.Replace(temporary, target, null);
        else File.Move(temporary, target);
    }

    private static string[] ReadState(string state, string backup)
    {
        string[] lines = File.ReadAllLines(state);
        if (lines.Length != 4 || lines[0] != "ClassicMinimap 1" || !Matches(backup, lines[1]))
            throw new IOException("The install state or original assembly backup is invalid.");
        return lines;
    }

    private static void Install(string managed, string game)
    {
        string plugin = Path.Combine(managed, PluginName);
        string source = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PluginName);
        if (!File.Exists(source)) throw new IOException("Installer package is missing " + PluginName);
        string state = Path.Combine(managed, StateName);
        string backup = game + ".classic-minimap.original";
        string staged = game + ".classic-minimap.patched";
        if (File.Exists(state))
        {
            string[] hashes = ReadState(state, backup);
            if (!Matches(game, hashes[1]) && !Matches(game, hashes[2]))
                throw new IOException("Game assembly changed after installation. Restore the original game using Steam verification.");
            if (File.Exists(plugin) && !Matches(plugin, hashes[3]))
                throw new IOException("The minimap DLL was modified.");
            if (Matches(game, hashes[2]) && Matches(plugin, hashes[3]) && Matches(source, hashes[3]))
            {
                Console.WriteLine("Classic Minimap is already installed.");
                return;
            }
            // Recover an interrupted install by restoring the verified baseline first.
            ReplaceWith(backup, game);
            if (File.Exists(plugin)) File.Delete(plugin);
            File.Delete(state);
            File.Delete(backup);
        }
        if (File.Exists(plugin)) throw new IOException("A minimap DLL exists without a verified install state.");
        if (File.Exists(backup) && !Matches(backup, Hash(game)))
            throw new IOException("An existing original backup differs from the current game.");

        Patch(game, source, staged);
        if (!File.Exists(backup)) File.Copy(game, backup);
        string[] record = { "ClassicMinimap 1", Hash(backup), Hash(staged), Hash(source) };
        string stateTemporary = state + ".tmp";
        File.WriteAllLines(stateTemporary, record);
        File.Move(stateTemporary, state);
        // The state and original are already durable, so a failed install can be retried or removed.
        ReplaceWith(source, plugin);
        ReplaceWith(staged, game);
        File.Delete(staged);
        Verify(managed, game);
        Console.WriteLine("Installed Classic Minimap. Launch Kingdom from Steam.");
    }

    private static void Uninstall(string managed, string game)
    {
        string state = Path.Combine(managed, StateName);
        string backup = game + ".classic-minimap.original";
        string plugin = Path.Combine(managed, PluginName);
        if (!File.Exists(state))
        {
            if (File.Exists(plugin)) throw new IOException("Minimap DLL exists without a verified install state.");
            Console.WriteLine("Classic Minimap is not installed.");
            return;
        }
        string[] hashes = ReadState(state, backup);
        if (!Matches(game, hashes[1]) && !Matches(game, hashes[2]))
            throw new IOException("The game assembly has changed. Refusing to overwrite it.");
        if (File.Exists(plugin) && !Matches(plugin, hashes[3]))
            throw new IOException("The minimap DLL has changed. Refusing to delete it.");
        ReplaceWith(backup, game);
        if (!Matches(game, hashes[1])) throw new IOException("Original assembly restoration failed.");
        if (File.Exists(plugin)) File.Delete(plugin);
        File.Delete(state);
        File.Delete(backup);
        string staged = game + ".classic-minimap.patched";
        if (File.Exists(staged)) File.Delete(staged);
        Console.WriteLine("Original game restored. Minimap saves have been retained.");
    }

    private static void Verify(string managed, string game)
    {
        string[] hashes = ReadState(Path.Combine(managed, StateName), game + ".classic-minimap.original");
        if (!Matches(game, hashes[2]) || !Matches(Path.Combine(managed, PluginName), hashes[3]))
            throw new IOException("Installed game or plugin failed verification.");
        Console.WriteLine("Installed files and original backup verified.");
    }

    private static MethodDefinition Method(ModuleDefinition module, string type, string name, string parameter = null)
    {
        TypeDefinition owner = module.GetType(type);
        if (owner == null) throw new IOException("Unsupported Kingdom build: missing type " + type);
        var methods = owner.Methods.Where(m => m.Name == name &&
            (parameter == null ? m.Parameters.Count == 0 :
                m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == parameter)).ToArray();
        if (methods.Length != 1 || !methods[0].HasBody)
            throw new IOException("Unsupported Kingdom build: missing unique method " + type + "." + name);
        return methods[0];
    }

    private static void Prefix(MethodDefinition method, MethodReference hook, MethodReference savePath)
    {
        ILProcessor il = method.Body.GetILProcessor();
        Instruction original = method.Body.Instructions[0];
        if (savePath != null)
        {
            il.InsertBefore(original, il.Create(OpCodes.Ldarg, method.Parameters[0]));
            il.InsertBefore(original, il.Create(OpCodes.Call, savePath));
        }
        il.InsertBefore(original, il.Create(OpCodes.Call, hook));
    }

    private static void Postfix(MethodDefinition method, MethodReference hook, MethodReference savePath)
    {
        ILProcessor il = method.Body.GetILProcessor();
        foreach (Instruction ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray())
        {
            // Keep the original instruction identity so branches to a return also execute the hook.
            ret.OpCode = savePath != null ? OpCodes.Ldarg : OpCodes.Call;
            ret.Operand = savePath != null ? (object)method.Parameters[0] : hook;
            Instruction end = ret;
            if (savePath != null)
            {
                Instruction path = il.Create(OpCodes.Call, savePath);
                il.InsertAfter(ret, path);
                end = il.Create(OpCodes.Call, hook);
                il.InsertAfter(path, end);
            }
            il.InsertAfter(end, il.Create(OpCodes.Ret));
        }
    }

    private static void Patch(string gamePath, string pluginPath, string result)
    {
        using (AssemblyDefinition game = AssemblyDefinition.ReadAssembly(gamePath, new ReaderParameters { InMemory = true }))
        using (AssemblyDefinition plugin = AssemblyDefinition.ReadAssembly(pluginPath))
        {
            ModuleDefinition module = game.MainModule;
            if (module.AssemblyReferences.Any(r => r.Name == "ClassicMinimap"))
                throw new IOException("The game is already patched without a recognized backup.");
            if (module.RuntimeVersion != "v2.0.50727")
                throw new IOException("Unsupported game runtime. Expected Kingdom Classic.");
            TypeDefinition hooks = plugin.MainModule.GetType("ClassicMinimap.Minimap");
            if (hooks == null) throw new IOException("Invalid mod DLL.");
            Func<string, MethodReference> hook = name =>
                module.ImportReference(hooks.Methods.Single(m => m.Name == name && m.IsPublic && m.IsStatic));

            MethodDefinition savePath = Method(module, "PersistentManager", "GetSavePath", "System.String");
            if (!savePath.IsStatic || savePath.ReturnType.FullName != "System.String")
                throw new IOException("Unsupported Kingdom save path method.");
            Prefix(Method(module, "Loader", "Start"), hook("NewLoader"), null);
            Prefix(Method(module, "PersistentManager", "GetSave", "System.String"), hook("BeforeLoad"), savePath);
            Postfix(Method(module, "PersistentManager", "Save", "System.String"), hook("AfterSave"), savePath);
            Postfix(Method(module, "Managers", "OnLevelLoaded"), hook("LevelReady"), null);
            Prefix(Method(module, "Game", "Update"), hook("Tick"), null);
            TypeDefinition gameType = module.GetType("Game");
            MethodDefinition existing = gameType.Methods.SingleOrDefault(m => m.Name == "OnGUI" && m.Parameters.Count == 0);
            if (existing != null) Prefix(existing, hook("Draw"), null);
            else
            {
                MethodDefinition draw = new MethodDefinition("OnGUI", Mono.Cecil.MethodAttributes.Private |
                    Mono.Cecil.MethodAttributes.HideBySig, module.TypeSystem.Void);
                gameType.Methods.Add(draw);
                ILProcessor il = draw.Body.GetILProcessor();
                il.Append(il.Create(OpCodes.Call, hook("Draw")));
                il.Append(il.Create(OpCodes.Ret));
            }
            game.Write(result);
        }
    }
}
