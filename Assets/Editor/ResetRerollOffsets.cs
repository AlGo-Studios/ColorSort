using UnityEditor;
using UnityEngine;

/// <summary>Tek seferlik: Assets/Levels altındaki bütün Level asset'lerinin RerollOffset'ini sıfırlar (renk v2, Docs §11).</summary>
public static class ResetRerollOffsets
{
    [MenuItem("Tools/ColorSort/Reset Reroll Offsets")]
    public static void Run()
    {
        string[] guids = AssetDatabase.FindAssets("t:Level", new[] { "Assets/Levels" });
        if (!EditorUtility.DisplayDialog("Reset Reroll Offsets",
                $"Assets/Levels altındaki {guids.Length} Level asset'inin RerollOffset değeri 0 yapılacak.", "Sıfırla", "İptal"))
            return;

        int changed = 0;
        foreach (string guid in guids)
        {
            var level = AssetDatabase.LoadAssetAtPath<Level>(AssetDatabase.GUIDToAssetPath(guid));
            if (level == null || level.RerollOffset == 0) continue;
            Debug.Log($"[ResetRerollOffsets] {level.name}: {level.RerollOffset} → 0");
            level.RerollOffset = 0;
            EditorUtility.SetDirty(level);
            changed++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ResetRerollOffsets] {changed} level sıfırlandı ({guids.Length} asset tarandı).");
    }
}
