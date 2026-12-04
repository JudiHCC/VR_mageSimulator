using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MagicTraining.EditorTools
{
    // Builds:
    //  - copies of the dragon AnimatorControllers without the demo's auto-cycling transitions
    //  - Assets/Resources/DragonSpawner.prefab with every dragon prefab assigned
    [InitializeOnLoad]
    static class DragonSetup
    {
        const string SrcAnimators = "Assets/FourEvilDragonsHP/Animators";
        const string SrcPrefabs = "Assets/FourEvilDragonsHP/Prefab";
        const string GenDir = "Assets/Scripts/Enemies/Generated";
        const string PrefabPath = "Assets/Resources/DragonSpawner.prefab";

        static DragonSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(PrefabPath) && AssetDatabase.IsValidFolder(SrcPrefabs)) Build();
            };
        }

        [MenuItem("Tools/Dragons/Rebuild spawner prefab")]
        static void Build()
        {
            EnsureFolder("Assets/Scripts/Enemies", "Generated");
            EnsureFolder("Assets", "Resources");

            // 1. transition-free controllers
            var map = new Dictionary<string, RuntimeAnimatorController>();
            foreach (var guid in AssetDatabase.FindAssets("t:AnimatorController", new[] { SrcAnimators }))
            {
                string src = AssetDatabase.GUIDToAssetPath(guid);
                string dst = $"{GenDir}/{Path.GetFileNameWithoutExtension(src)}_AI.controller";
                AssetDatabase.DeleteAsset(dst);
                AssetDatabase.CopyAsset(src, dst);
                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(dst);
                foreach (var layer in ctrl.layers) Strip(layer.stateMachine);
                EditorUtility.SetDirty(ctrl);
                map[Path.GetFileNameWithoutExtension(src)] = ctrl;
            }
            AssetDatabase.SaveAssets();

            // 2. spawner prefab
            var entries = new List<DragonSpawner.Entry>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { SrcPrefabs }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var a = prefab.GetComponentInChildren<Animator>();
                RuntimeAnimatorController ai = null;
                if (a != null && a.runtimeAnimatorController != null)
                    map.TryGetValue(a.runtimeAnimatorController.name, out ai);
                entries.Add(new DragonSpawner.Entry { prefab = prefab, aiController = ai });
            }

            var go = new GameObject("DragonSpawner");
            go.AddComponent<DragonSpawner>().dragons = entries.ToArray();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Dragon] Spawner creat amb {entries.Count} dracs a {PrefabPath}");
        }

        [MenuItem("Tools/Dragons/Add spawner to open scene")]
        static void AddToScene()
        {
            if (!File.Exists(PrefabPath)) Build();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(inst, "Add DragonSpawner");
            Selection.activeGameObject = inst;
            EditorSceneManager.MarkSceneDirty(inst.scene);
        }

        static void Strip(AnimatorStateMachine sm)
        {
            foreach (var cs in sm.states)
                foreach (var t in cs.state.transitions)
                    cs.state.RemoveTransition(t);
            foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
            foreach (var sub in sm.stateMachines) Strip(sub.stateMachine);
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
