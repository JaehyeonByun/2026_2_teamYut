using UnityEditor;
using UnityEngine;

// Tools > Yut Duel > Shop > 15 Use New Item Set (12/10)
// Replaces the items list of every YutMarketSettings asset with the 11-item set from
// YutMarketSettings.DefaultItems() (names, amounts, rare flags; no visual prefabs yet, so the
// shop and table show placeholders). Edit names/amounts afterwards in the asset's Inspector.
public static class YutNewItemsSetup
{
    [MenuItem("Tools/Yut Duel/Shop/15 Use New Item Set")]
    public static void Apply()
    {
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:YutMarketSettings"))
        {
            var settings = AssetDatabase.LoadAssetAtPath<YutMarketSettings>(AssetDatabase.GUIDToAssetPath(guid));
            if (!settings) continue;
            Undo.RecordObject(settings, "New item set");
            settings.items = YutMarketSettings.DefaultItems();
            EditorUtility.SetDirty(settings);
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"New 11-item set written to {n} market settings asset(s).");
    }
}
