using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

internal static class MoonRushCatalogValidation
{
    [InitializeOnLoadMethod]
    static void Register() => EditorApplication.playModeStateChanged+=CheckBeforePlay;

    static void CheckBeforePlay(PlayModeStateChange change)
    {
        if(change==PlayModeStateChange.ExitingEditMode) Validate(false);
    }

    [MenuItem("MOON RUSH/Validate Construction Catalog")]
    static void ValidateMenu() => Validate(true);

    static void Validate(bool reportSuccess)
    {
        var builder=UnityEngine.Object.FindFirstObjectByType<MoonRushConstruction>();
        if(builder==null)
        {
            if(reportSuccess) Debug.LogWarning("Откройте сцену Moon.unity для проверки каталога.");
            return;
        }

        var references=new SerializedObject(builder).FindProperty("buildings");
        var definitions=new BuildingDefinition[references.arraySize];
        for(int i=0;i<definitions.Length;i++)
            definitions[i]=references.GetArrayElementAtIndex(i).objectReferenceValue as BuildingDefinition;
        var method=typeof(MoonRushConstruction).GetMethod("CatalogDefinitions",BindingFlags.Static|BindingFlags.NonPublic);
        var catalog=(IDictionary)method.Invoke(null,new object[]{definitions});
        bool valid=true;
        foreach(BuildingKind kind in Enum.GetValues(typeof(BuildingKind)))
        {
            if(catalog[kind] is BuildingDefinition definition && definition.prefab!=null)
            {
                if(Array.Find(definitions,item=>item!=null && item.kind==kind && item.prefab!=null)==null)
                    Debug.LogWarning($"MOON RUSH: {kind} восстановлено из Resources. Проверьте ссылку сцены и Prefab.",builder);
                continue;
            }
            valid=false;
            Debug.LogError($"MOON RUSH: {kind} отсутствует. Проверьте определение, поле Prefab и импорт ресурсов.",builder);
        }
        if(valid && reportSuccess) Debug.Log($"MOON RUSH: проверены {catalog.Count} определений строительства.",builder);
    }
}
