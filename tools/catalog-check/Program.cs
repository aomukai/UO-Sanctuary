// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Reflection;

// Validates every Sanctuary data catalog the way server startup does, without Classic Client data
// or a live world: BalanceCatalog.Configure only runs pure data loads (EquipmentBalance, crafting
// scopes and recipes, sockets, drop tables, gambling costs, ...), so a validator regression - a new
// base missing from gambling-costs, a recipe pointing at an unknown type, a bad drop pool - surfaces
// here with its own message instead of on first boot.
//
// Usage: ./dev catalog-check            (or: dotnet run --project tools/catalog-check [repoRoot])
// Requires the staged build: .local/server/Assemblies/Sanctuary.Content.dll (see ./dev build).
internal static class Program
{
    private static string _repo;

    private static int Main(string[] args)
    {
        string repo = FindRepoRoot(args);
        string assemblies = Path.Combine(repo, ".local", "server", "Assemblies");
        string content = Path.Combine(assemblies, "Sanctuary.Content.dll");
        if (!File.Exists(content))
        {
            Console.Error.WriteLine($"No staged content assembly at {content}. Run './dev build' first.");
            return 2;
        }
        _repo = repo;

        // Core.BaseDirectory falls back to "" when ApplicationAssembly is unset, so catalog paths
        // resolve against the working directory. Point it at a scratch dir whose Data entry mirrors
        // the repository tree: validates exactly what boot would stage.
        string scratch = Path.Combine(Path.GetTempPath(), "sanctuary-catalog-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        Directory.CreateSymbolicLink(Path.Combine(scratch, "Data"), Path.Combine(repo, "data"));
        string previous = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = scratch;
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            Assembly.LoadFrom(content).GetType("Sanctuary.BalanceCatalog")
                .GetMethod("Configure").Invoke(null, null);
        }
        catch (TargetInvocationException e)
        {
            for (Exception failure = e.InnerException ?? e; failure != null; failure = failure.InnerException)
            {
                Console.Error.WriteLine(failure.ToString());
            }
            return 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 2;
        }
        finally
        {
            Environment.CurrentDirectory = previous;
            Directory.Delete(Path.Combine(scratch, "Data"));   // unlink before removing the dir, never follow it
            Directory.Delete(scratch);
        }

        Console.WriteLine($"CATALOGS OK ({repo})");
        return 0;
    }

    private static Assembly Resolve(object sender, ResolveEventArgs e)
    {
        string name = new AssemblyName(e.Name).Name;
        foreach (string dir in ProbeDirectories)
        {
            string path = Path.Combine(dir, name + ".dll");
            if (File.Exists(path)) { return Assembly.LoadFrom(path); }
        }
        return null;
    }

    private static string[] ProbeDirectories =>
    [
        Path.Combine(_repo, ".local", "server", "Assemblies"),
        Path.Combine(_repo, "upstream", "ModernUO", "Distribution"),
        Path.Combine(_repo, "upstream", "ModernUO", "Distribution", "Assemblies"),
        AppContext.BaseDirectory,
    ];

    private static string FindRepoRoot(string[] args)
    {
        if (args.Length > 0 && Directory.Exists(Path.Combine(args[0], "data", "Sanctuary", "Balance")))
        {
            return Path.GetFullPath(args[0]);
        }
        for (DirectoryInfo dir = new(Environment.CurrentDirectory); dir != null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "data", "Sanctuary", "Balance"))) { return dir.FullName; }
        }
        throw new DirectoryNotFoundException("Not under a Sanctuary repository root; pass it as the first argument.");
    }
}