using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 把場景和 Assets/Prefab 裡還在用 URP Lit 的模型換成地城卡通材質。
/// 原本的材質和模型不會被改，新材質放在 Assets/Resource/Toon/Materials。
/// 加了新模型後再執行一次即可。
/// </summary>
public static class ToonMaterialConverter
{
    private const string ShaderName = "Game/DungeonToon";
    private const string Folder = "Assets/Resource/Toon/Materials";
    private const string StonePath = "Assets/Resource/Toon/StoneDetail.png";

    [MenuItem("Tools/套用地城卡通材質（開啟中的場景＋Prefab）")]
    public static void Convert()
    {
        Shader shader = Shader.Find(ShaderName);
        Directory.CreateDirectory(Folder);
        var made = new Dictionary<Material, Material>();
        int count = 0;

        var scene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            int changed = Apply(root, shader, made);
            if (changed > 0) EditorSceneManager.MarkSceneDirty(scene);
            count += changed;
        }

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int changed = Apply(root, shader, made);
            if (changed > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            count += changed;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("卡通材質：換了 " + count + " 個材質欄位，新建 " + made.Count + " 個材質。場景請記得存檔。");
    }

    private static int Apply(GameObject root, Shader shader, Dictionary<Material, Material> made)
    {
        int count = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;

            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = materials[i];
                if (source == null || source.shader.name != "Universal Render Pipeline/Lit") continue;

                if (!made.TryGetValue(source, out Material toon))
                    made[source] = toon = Create(source, shader, renderer);
                materials[i] = toon;
                changed = true;
                count++;
            }

            if (!changed) continue;
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        return count;
    }

    private static Material Create(Material source, Shader shader, Renderer renderer)
    {
        string sourcePath = AssetDatabase.GetAssetPath(source);
        // 加上來源 GUID 前 8 碼：不同資料夾的同名材質（例如兩個 New Material）才不會撞名
        string name = Path.GetFileNameWithoutExtension(sourcePath) + "_" + source.name
                      + "_" + AssetDatabase.AssetPathToGUID(sourcePath).Substring(0, 8);
        string path = Folder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        bool character = renderer is SkinnedMeshRenderer || sourcePath.Contains("/character/");
        bool stone = !character && !sourcePath.Contains("/休息物件/");

        var toon = new Material(shader);
        toon.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
        toon.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
        toon.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
        toon.SetColor("_BaseColor", source.GetColor("_BaseColor"));
        toon.SetColor("_EmissionColor", source.IsKeywordEnabled("_EMISSION") ? source.GetColor("_EmissionColor") : Color.black);

        // 邊緣光預設是關的（布、皮、木、石都不反光）；果凍、水、金屬要的話再手動開
        if (!character)
        {
            toon.SetShaderPassEnabled("SRPDefaultUnlit", false);
        }

        if (stone)
        {
            // 很淡的底紋＋地板裂痕
            toon.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(StonePath));
            toon.SetFloat("_DetailStrength", 0.35f);
            toon.SetFloat("_CrackStrength", 0.35f);
            toon.SetFloat("_Tiling", 0.08f);
        }

        AssetDatabase.CreateAsset(toon, path);
        return toon;
    }
}
