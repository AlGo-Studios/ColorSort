using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Unity AI Assistant paketi, oyun kodunun hic kullanmadigi iki assembly'yi
/// (Unity.AI.MCP.Runtime, Unity.AI.Tracing) player build'ine ekliyor.
/// Bu filtre onlari yalnizca player build'inden cikarir; Editor ve MCP etkilenmez.
/// </summary>
internal sealed class StripEditorOnlyAssemblies : IFilterBuildAssemblies
{
    private static readonly string[] Excluded =
    {
        "Unity.AI.MCP.Runtime.dll",
        "Unity.AI.Tracing.dll",
    };

    public int callbackOrder => 0;

    public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies)
    {
        var kept = assemblies
            .Where(a => !Excluded.Any(x => a.EndsWith(x, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        int removed = assemblies.Length - kept.Length;
        if (removed > 0)
            Debug.Log($"[StripEditorOnlyAssemblies] {removed} assembly player build'inden cikarildi.");
        return kept;
    }
}
