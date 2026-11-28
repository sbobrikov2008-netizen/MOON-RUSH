using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ConstructionCatalogTests
{
    [TestCase(12, "ScienceLab")]
    [TestCase(13, "Refinery")]
    [TestCase(14, "FuelWorks")]
    [TestCase(15, "FuelStorage")]
    public void IndustryAssetRemainsBuildableWithoutSceneRegistration(int kind, string name)
    {
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public;
        var runtime = Assembly.Load("Assembly-CSharp");
        Type definition = runtime.GetType("BuildingDefinition", true);
        Type catalog = runtime.GetType("MoonRushConstruction", true);

        var serializedAsset = AssetDatabase.LoadAssetAtPath(
            $"Assets/Construction/Resources/{name}.asset", definition);
        Assert.That(serializedAsset, Is.Not.Null);
        var prefab = definition.GetField("prefab", instance).GetValue(serializedAsset) as GameObject;
        Assert.That(prefab != null, Is.True, $"{name} must import with a root GameObject reference");
        Assert.That(AssetDatabase.GetAssetPath(prefab), Is.EqualTo($"Assets/Construction/Resources/IndustryModels/{name}.prefab"));
        Assert.That(definition.GetField("thumbnail", instance).GetValue(serializedAsset), Is.Not.Null);

        MethodInfo register = catalog.GetMethod("CatalogDefinitions", BindingFlags.Static | BindingFlags.NonPublic);
        var emptySceneList = Array.CreateInstance(definition, 0);
        var registered = (IDictionary)register.Invoke(null, new object[] { emptySceneList });
        object key = Enum.ToObject(runtime.GetType("BuildingKind", true), kind);
        Assert.That(registered[key], Is.EqualTo(serializedAsset));
    }
}
