using UnityEditor;
using UnityEngine;

// The free Workplace Tools pack uses URP/Lit materials. This project uses the
// built-in renderer, so imported materials need a build-safe Standard shader.
[InitializeOnLoad]
internal static class WorkplaceToolsMaterialSetup
{
    static WorkplaceToolsMaterialSetup()
    {
        EditorApplication.delayCall += ConvertMaterials;
    }

    internal static void ConvertMaterials()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += ConvertMaterials;
            return;
        }
        Shader standard = Shader.Find("Standard");
        if (standard == null) return;
        int converted = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Workplace Tools/Materials" }))
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material == null || material.shader == standard) continue;
            Color color = material.HasProperty("_Color") ? material.GetColor("_Color") : FallbackColor(material.name);
            material.shader = standard;
            material.color = color;
            EditorUtility.SetDirty(material);
            converted++;
        }
        if (converted == 0) return;
        AssetDatabase.SaveAssets();
        Debug.Log("Zombie Rush converted " + converted + " Workplace Tools materials to built-in Standard for player builds.");
    }

    private static Color FallbackColor(string name)
    {
        string lower = name.ToLowerInvariant();
        if (lower.Contains("wood")) return new Color(.54f, .34f, .18f);
        if (lower.Contains("red")) return new Color(.65f, .15f, .12f);
        if (lower.Contains("yellow")) return new Color(.72f, .56f, .12f);
        if (lower.Contains("black")) return new Color(.12f, .13f, .14f);
        return new Color(.49f, .5f, .5f);
    }
}
