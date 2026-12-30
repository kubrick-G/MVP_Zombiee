using UnityEngine;

[CreateAssetMenu(menuName = "Zombie Rush/Home Visual Config")]
public sealed class HomeVisualConfig : ScriptableObject
{
    public GameObject sofa;
    public GameObject bed;
    public GameObject fridge;
    public GameObject coffeeTable;
    public GameObject garageDrill;
    public GameObject garageHammer;
    public GameObject garageWrench;
    public GameObject garagePliers;
    public GameObject garageSaw;
}

#if UNITY_EDITOR
[UnityEditor.InitializeOnLoad]
internal static class HomeVisualConfigSetup
{
    private const string ConfigPath = "Assets/Resources/HomeVisualConfig.asset";
    private const string PackPath = "Assets/nappin/HouseInteriorPack/Prefabs/";

    static HomeVisualConfigSetup()
    {
        UnityEditor.EditorApplication.delayCall += EnsureConfig;
    }

    private static void EnsureConfig()
    {
        if (UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) return;
        HomeVisualConfig config = UnityEditor.AssetDatabase.LoadAssetAtPath<HomeVisualConfig>(ConfigPath);
        if (config == null)
        {
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Resources"))
                UnityEditor.AssetDatabase.CreateFolder("Assets", "Resources");
            config = ScriptableObject.CreateInstance<HomeVisualConfig>();
            UnityEditor.AssetDatabase.CreateAsset(config, ConfigPath);
        }
        bool changed = false;
        changed |= SetIfAvailable(ref config.sofa, "(Prb)Sofa.prefab");
        changed |= SetIfAvailable(ref config.bed, "(Prb)DoubleBed.prefab");
        changed |= SetIfAvailable(ref config.fridge, "(Prb)Fridge.prefab");
        changed |= SetIfAvailable(ref config.coffeeTable, "(Prb)CoffeTable.prefab");
        const string tools = "Assets/Workplace Tools/Prefabs/";
        changed |= SetIfAvailable(ref config.garageDrill, tools, "Drill.prefab");
        changed |= SetIfAvailable(ref config.garageHammer, tools, "Hammer_01.prefab");
        changed |= SetIfAvailable(ref config.garageWrench, tools, "Wrench_Open.prefab");
        changed |= SetIfAvailable(ref config.garagePliers, tools, "Pliers.prefab");
        changed |= SetIfAvailable(ref config.garageSaw, tools, "Saw.prefab");
        if (changed)
        {
            UnityEditor.EditorUtility.SetDirty(config);
            UnityEditor.AssetDatabase.SaveAssets();
            Debug.Log("Zombie Rush home visual references saved for player builds.");
        }
    }

    private static bool SetIfAvailable(ref GameObject field, string filename)
    {
        return SetIfAvailable(ref field, PackPath, filename);
    }

    private static bool SetIfAvailable(ref GameObject field, string folder, string filename)
    {
        if (field != null) return false;
        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(folder + filename);
        if (prefab == null) return false;
        field = prefab;
        return true;
    }
}
#endif
