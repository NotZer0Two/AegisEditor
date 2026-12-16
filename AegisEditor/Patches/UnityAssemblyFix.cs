using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Paths;
using MEC;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace AegisEditor;

/// <summary>
/// Works around Unity 6000.4+ failing to bind asset bundle scripts to runtime loaded assemblies.
/// </summary>
internal static class UnityAssemblyFix
{
    private const string AssemblyFile = "AegisEditor.API.dll";

    /// <summary>
    /// Installs the API into Managed, registers it in ScriptingAssemblies.json and restarts the server if anything changed.
    /// </summary>
    internal static void Apply()
    {
        bool installed = InstallToManaged();
        bool registered = RegisterScriptingAssembly();

        if (installed || registered)
            Timing.CallDelayed(2f, Server.Restart);
    }

    /// <summary>
    /// Copies the API from the dependencies folder into the game's Managed folder.
    /// </summary>
    /// <returns>True if the API was copied.</returns>
    private static bool InstallToManaged()
    {
        try
        {
            string? source = Directory
                .GetFiles(PathManager.Dependencies.FullName, AssemblyFile, SearchOption.AllDirectories)
                .FirstOrDefault();

            if (source == null)
                return false;

            string target = Path.Combine(Application.dataPath, "Managed", AssemblyFile);
            if (File.Exists(target))
                return false;

            File.Copy(source, target);
            Logger.Warn("AegisEditor.API was installed into Managed. Restarting the server. go boycot unity for this sorry for the issue (https://issuetracker.unity.com/issues/26619/assetbundle-monobehaviour-shows-as-missing-script-in-standalone-player-when-its-assembly-is-loaded-at-runtime-with-assemblyload)");
            return true;
        }
        catch (Exception e)
        {
            Logger.Error(e);
            return false;
        }
    }

    /// <summary>
    /// Adds the API to ScriptingAssemblies.json so Unity can bind asset bundle scripts to it.
    /// </summary>
    /// <returns>True if the entry was added.</returns>
    private static bool RegisterScriptingAssembly()
    {
        try
        {
            string file = Path.Combine(Application.dataPath, "ScriptingAssemblies.json");
            JsonNode? root = JsonNode.Parse(File.ReadAllText(file));
            if (root?["names"] is not JsonArray names || root["types"] is not JsonArray types)
                return false;

            List<string?> existing = names.Select(static n => n?.GetValue<string>()).ToList();
            if (existing.Contains(AssemblyFile))
                return false;

            int reference = existing.IndexOf("Assembly-CSharp.dll");
            int type = reference >= 0 && reference < types.Count ? types[reference]!.GetValue<int>() : 16;

            File.Copy(file, file + ".bak", true);
            names.Add(AssemblyFile);
            types.Add(type);
            File.WriteAllText(file, root.ToJsonString());

            Logger.Warn("AegisEditor.API was registered in ScriptingAssemblies.json. Restarting the server.");
            return true;
        }
        catch (Exception e)
        {
            Logger.Error(e);
            return false;
        }
    }
}